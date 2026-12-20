using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/IAP Product Definition")]
    public sealed class IapProductDefinition : ScriptableObject
    {
        public string productId;
        public string titleKey;
        public string priceLabel;
        public bool nonConsumable;
        public List<Reward> rewards = new List<Reward>();
    }

    public sealed class IapStoreService : GameKitServiceBehaviour
    {
        public event System.Action<IapProductDefinition, bool> PurchaseCompleted;
        public void InitializeStore(System.Action<bool> completed = null)
        {
            PlatformServices platform = GetService<PlatformServices>();
            if (platform == null || platform.Purchases == null) { if (completed != null) completed(false); return; }
            platform.Purchases.Initialize(completed);
        }

        public void Purchase(IapProductDefinition product)
        {
            PlatformServices platform = GetService<PlatformServices>();
            if (product == null || platform == null || platform.Purchases == null)
            {
                if (PurchaseCompleted != null) PurchaseCompleted(product, false);
                return;
            }
            string transactionId = "iap:" + product.productId + ":" + System.Guid.NewGuid().ToString("N");
            platform.Purchases.Purchase(product.productId, delegate(bool success)
            {
                if (success) Grant(transactionId, product.rewards);
                if (PurchaseCompleted != null) PurchaseCompleted(product, success);
            });
        }

        public bool IsOwned(IapProductDefinition product)
        {
            PlatformServices platform = GetService<PlatformServices>();
            return product != null && platform != null && platform.Purchases != null && platform.Purchases.IsOwned(product.productId);
        }

        public void RestorePurchases(System.Action<bool> completed = null)
        {
            PlatformServices platform = GetService<PlatformServices>();
            IIapRestoreService restore = platform == null ? null : platform.Purchases as IIapRestoreService;
            if (restore == null) { if (completed != null) completed(false); return; }
            restore.RestorePurchases(completed);
        }

        private void Grant(string transactionId, List<Reward> rewards)
        {
            if (rewards == null) return;
            RewardGrantService grantService = GetService<RewardGrantService>();
            if (grantService != null) { grantService.Grant(transactionId, rewards); return; }
            for (int i = 0; i < rewards.Count; i++) Grant(rewards[i]);
        }

        private void Grant(Reward reward)
        {
            if (reward == null) return;
            if (reward.type == RewardType.Currency) { CurrencySystem c = GetService<CurrencySystem>(); if (c != null) c.Add(reward.id, reward.amount); }
            else if (reward.type == RewardType.Item) { InventorySystem inventory = GetService<InventorySystem>(); if (inventory != null) inventory.Add(reward.id, (int)reward.amount); }
            else if (reward.type == RewardType.Xp) { XpSystem xp = GetService<XpSystem>(); if (xp != null) xp.AddXp((int)reward.amount); }
            else { EnergySystem energy = GetService<EnergySystem>(); if (energy != null) energy.Add((int)reward.amount); }
        }
    }

    /// <summary>Adapts the legacy IAdsService to IAdProvider so old mocks keep working without a second ad manager.</summary>
    public sealed class LegacyAdsProviderAdapter : IAdProvider
    {
        private readonly IAdsService legacy;
        public LegacyAdsProviderAdapter(IAdsService value) { legacy = value; }
        public string ProviderName { get { return "LegacyIAdsService"; } }
        public bool IsSupported { get { return legacy != null; } }
        public bool IsInitialized { get { return legacy != null; } }
        public void Initialize(string appId, Action<AdInitResult> completed = null)
        {
            if (completed != null) completed(new AdInitResult { Success = legacy != null, Error = legacy == null ? "Legacy ads service is null." : string.Empty });
        }
        public void Dispose() { }
        public bool IsReady(AdFormat format, string placementId) { return legacy != null && format == AdFormat.Rewarded && legacy.IsRewardedReady(placementId); }
        public void Preload(AdFormat format, string placementId) { }
        public void ShowRewarded(string placementId, Action<AdProviderOutcome> completed)
        {
            if (legacy == null) { Fail(completed, placementId, "Legacy ads service is null."); return; }
            legacy.ShowRewarded(placementId, delegate(bool success)
            {
                if (completed != null) completed(new AdProviderOutcome { Kind = success ? AdOutcomeKind.Rewarded : AdOutcomeKind.Closed, PlacementId = placementId });
            });
        }
        public void ShowInterstitial(string placementId, Action<AdProviderOutcome> completed)
        {
            if (legacy == null) { Fail(completed, placementId, "Legacy ads service is null."); return; }
            legacy.ShowInterstitial(placementId, delegate { if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Completed, PlacementId = placementId }); });
        }
        public bool ShowBanner(string placementId, Action<AdProviderOutcome> completed = null, int bannerType = 0, int bannerPosition = 1)
        {
            if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Unavailable, PlacementId = placementId, Error = "Legacy ads service does not support banners." });
            return false;
        }
        public void HideBanner() { }
        public void DestroyBanner() { }
        private static void Fail(Action<AdProviderOutcome> completed, string placementId, string error)
        {
            if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Unavailable, PlacementId = placementId, Error = error });
        }
    }

    /// <summary>
    /// Single ad flow layer: provider-independent, consent fail-closed, verified reward callback only,
    /// idempotent reward grant, injectable-clock interstitial caps, banner lifecycle and scene cleanup.
    /// </summary>
    public sealed class AdsFlowService : GameKitServiceBehaviour
    {
        [SerializeField] private AdProviderConfig config;
        [SerializeField] private float showTimeoutSeconds = 30f;

        private sealed class PendingAd
        {
            public string requestId;
            public string transactionId;
            public AdFormat format;
            public AdPlacementDefinition placement;
            public Reward reward;
            public Action<AdShowResult> completed;
            public bool rewardFlow;
            public bool completedFlag;
            public bool showInvoked;
            public long deadlineUtcTicks;
            public string offerKey;
            public bool syntheticPlacement;
            public bool timedOut;
        }

        private sealed class AdHistory
        {
            public readonly List<long> showTicks = new List<long>();
            public long lastShownUtcTicks;
            public int sessionShows;
        }

        private readonly Dictionary<string, PendingAd> pendingByPlacement = new Dictionary<string, PendingAd>(StringComparer.Ordinal);
        private readonly Dictionary<string, AdHistory> histories = new Dictionary<string, AdHistory>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> offerLastShown = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly List<PendingAd> pending = new List<PendingAd>();
        private readonly Dictionary<string, Action<AdInitResult>> initWaiters = new Dictionary<string, Action<AdInitResult>>(StringComparer.Ordinal);
        private IGameClock clock = new SystemGameClock();
        private IAdProvider explicitProvider;
        private IAdProvider createdProvider;
        private bool initializedProvider;
        private bool initInProgress;
        private bool initFailed;
        private string lastInitError = string.Empty;
        private long initDeadlineUtcTicks;
        private bool initTimedOut;
        private int initAttempt;
        private bool sceneHooked;
        private string activeBannerPlacementId;

        public AdProviderConfig Config { get { return config; } }
        public IGameClock Clock { get { return clock; } }
        public string LastDiagnostic { get; private set; }
        public string LastInitError { get { return lastInitError; } }
        public int DuplicateCallbackIgnored { get; private set; }
        public int LateCallbackIgnored { get; private set; }
        public int ActiveRequestCount { get { return pending.Count; } }
        public string ActiveBannerPlacementId { get { return activeBannerPlacementId; } }
        public int TotalRewardsGranted { get; private set; }
        public float ShowTimeoutSeconds { get { return showTimeoutSeconds; } set { showTimeoutSeconds = Mathf.Max(0f, value); } }
        public event Action<AdShowResult> ResultReported;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            HookScene();
            Configure(config);
        }

        private void HookScene()
        {
            if (sceneHooked) return;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            sceneHooked = true;
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            if (!string.IsNullOrEmpty(activeBannerPlacementId))
            {
                IAdProvider provider = ResolveProvider();
                if (provider != null) { try { provider.DestroyBanner(); } catch (Exception exception) { Debug.LogWarning("[GameKit] Banner destroy on scene unload failed: " + exception.Message); } }
                activeBannerPlacementId = null;
            }
        }

        private void OnDestroy()
        {
            if (sceneHooked) { SceneManager.sceneUnloaded -= HandleSceneUnloaded; sceneHooked = false; }
            IAdProvider provider = ResolveProvider();
            if (!string.IsNullOrEmpty(activeBannerPlacementId) && provider != null)
            {
                try { provider.DestroyBanner(); } catch (Exception) { }
                activeBannerPlacementId = null;
            }
            pending.Clear();
            pendingByPlacement.Clear();
            if (createdProvider != null && ReferenceEquals(createdProvider, ResolveProvider()))
            {
                try { createdProvider.Dispose(); } catch (Exception) { }
            }
            createdProvider = null;
        }

        public void Configure(AdProviderConfig value)
        {
            config = value;
            createdProvider = null;
            initializedProvider = false;
            initFailed = false;
            initTimedOut = false;
            initDeadlineUtcTicks = 0L;
            initAttempt++;
            lastInitError = string.Empty;
            initInProgress = false;
            initWaiters.Clear();
            IAdProvider provider = ResolveProvider();
            if (provider != null && provider.IsSupported && !provider.IsInitialized)
            {
                InitializeProvider(provider, delegate { });
            }
        }

        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }

        public void SetProvider(IAdProvider value)
        {
            explicitProvider = value;
            PlatformServices platform = GetService<PlatformServices>();
            if (platform != null) platform.AdProvider = value;
            initializedProvider = value != null && value.IsInitialized;
            initFailed = false;
            initTimedOut = false;
            initInProgress = false;
            initDeadlineUtcTicks = 0L;
            initAttempt++;
            lastInitError = string.Empty;
            initWaiters.Clear();
        }

        public IAdProvider ResolveProvider()
        {
            PlatformServices platform = GetService<PlatformServices>();
            if (platform != null && platform.AdProvider != null) return platform.AdProvider;
            if (explicitProvider != null) return explicitProvider;
            if (createdProvider != null) return createdProvider;
            if (config != null)
            {
                AdProviderKind kind = config.providerKind;
                if (kind == AdProviderKind.Mock)
                {
                    createdProvider = new MockAdProvider();
                    return createdProvider;
                }
                if (kind == AdProviderKind.Adivery)
                {
                    // The Adivery adapter lives in a separate integration assembly and must be installed by its bootstrap.
                    createdProvider = new UnavailableAdProvider("Adivery provider adapter is not installed. Add AdiveryAdBootstrap with AdProviderConfig in the scene.");
                    return createdProvider;
                }
            }
            if (platform != null && platform.Ads != null) return new LegacyAdsProviderAdapter(platform.Ads);
            return new UnavailableAdProvider(config == null ? "Ad provider config is missing." : "No ad provider is configured.");
        }

        private void InitializeProvider(IAdProvider provider, Action<bool> done)
        {
            if (provider == null) { if (done != null) done(false); return; }
            if (!provider.IsSupported)
            {
                lastInitError = provider.ProviderName + " is not supported on this platform.";
                if (done != null) done(false);
                return;
            }
            if (provider.IsInitialized)
            {
                initializedProvider = true;
                initFailed = false;
                initTimedOut = false;
                initDeadlineUtcTicks = 0L;
                if (done != null) done(true);
                return;
            }
            if (initFailed && !initInProgress) { if (done != null) done(false); return; }
            string appId = config == null ? string.Empty : config.appId;
            if (!string.IsNullOrEmpty(lastInitError) && done != null && initFailed) { done(false); return; }
            if (initInProgress)
            {
                if (done != null) initWaiters[Guid.NewGuid().ToString("N")] = delegate(AdInitResult result) { done(result != null && result.Success); };
                return;
            }
            initInProgress = true;
            initTimedOut = false;
            initDeadlineUtcTicks = clock.UtcNowTicks + (long)(Mathf.Max(0f, showTimeoutSeconds) * TimeSpan.TicksPerSecond);
            int attempt = ++initAttempt;
            if (done != null) initWaiters[Guid.NewGuid().ToString("N")] = delegate(AdInitResult result) { done(result != null && result.Success); };
            try
            {
                provider.Initialize(appId, delegate(AdInitResult result)
                {
                    if (attempt != initAttempt || !initInProgress) return;
                    initInProgress = false;
                    initDeadlineUtcTicks = 0L;
                    initTimedOut = false;
                    bool success = result != null && result.Success;
                    initializedProvider = success;
                    initFailed = !success;
                    lastInitError = success ? string.Empty : (result == null ? "Provider initialization returned no result." : result.Error);
                    if (!success) Debug.LogWarning("[GameKit] Ad provider initialization failed: " + lastInitError);
                    Action<AdInitResult>[] waiters = new Action<AdInitResult>[initWaiters.Count];
                    initWaiters.Values.CopyTo(waiters, 0);
                    initWaiters.Clear();
                    for (int i = 0; i < waiters.Length; i++)
                    {
                        try { waiters[i](result ?? new AdInitResult { Success = false, Error = lastInitError }); }
                        catch (Exception exception) { Debug.LogWarning("[GameKit] Ad init waiter failed: " + exception.Message); }
                    }
                });
            }
            catch (Exception exception)
            {
                initInProgress = false;
                initDeadlineUtcTicks = 0L;
                initAttempt++;
                initFailed = true;
                initializedProvider = false;
                lastInitError = "Provider initialization threw: " + exception.Message;
                Debug.LogWarning("[GameKit] " + lastInitError);
                Action<AdInitResult>[] waiters = new Action<AdInitResult>[initWaiters.Count];
                initWaiters.Values.CopyTo(waiters, 0);
                initWaiters.Clear();
                for (int i = 0; i < waiters.Length; i++) waiters[i](new AdInitResult { Success = false, Error = lastInitError });
            }
        }

        private void TimeoutInitialization()
        {
            initInProgress = false;
            initDeadlineUtcTicks = 0L;
            initTimedOut = true;
            initFailed = true;
            initializedProvider = false;
            initAttempt++;
            lastInitError = "Ad provider initialization timed out.";
            Debug.LogWarning("[GameKit] " + lastInitError);
            Action<AdInitResult>[] waiters = new Action<AdInitResult>[initWaiters.Count];
            initWaiters.Values.CopyTo(waiters, 0);
            initWaiters.Clear();
            AdInitResult timeout = new AdInitResult { Success = false, Error = lastInitError };
            for (int i = 0; i < waiters.Length; i++)
            {
                try { waiters[i](timeout); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] Ad init waiter failed: " + exception.Message); }
            }
        }

        // ---- Public placement API -------------------------------------------------------------

        public AdPlacementDefinition FindPlacement(string id) { return config == null ? null : config.FindPlacement(id); }

        public void Show(AdPlacementDefinition placement, Action<bool> completed = null)
        {
            ShowPlacement(placement, delegate(AdShowResult result)
            {
                if (completed == null) return;
                if (placement != null && placement.EffectiveFormat == AdFormat.Rewarded) completed(result.Code == AdResultCode.CompletedWithReward && result.RewardGranted);
                else completed(result.IsSuccess);
            });
        }

        public void Show(string placementId, Action<AdShowResult> completed = null)
        {
            AdPlacementDefinition placement = FindPlacement(placementId);
            if (placement == null) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Ad placement '" + placementId + "' is not in the config."); return; }
            ShowPlacement(placement, completed);
        }

        public void ShowPlacement(AdPlacementDefinition placement, Action<AdShowResult> completed = null)
        {
            if (placement == null) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Ad placement is null."); return; }
            switch (placement.EffectiveFormat)
            {
                case AdFormat.Rewarded: ShowRewardedInternal(placement, placement.reward, placement.id, 0, false, completed); break;
                case AdFormat.Interstitial: ShowInterstitialInternal(placement, completed); break;
                case AdFormat.Banner: ShowBannerInternal(placement, completed); break;
            }
        }

        public void ShowRewarded(AdPlacementDefinition placement, Action<AdShowResult> completed = null)
        {
            if (placement == null) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Ad placement is null."); return; }
            if (placement.EffectiveFormat != AdFormat.Rewarded) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Placement '" + placement.id + "' is not rewarded."); return; }
            ShowRewardedInternal(placement, placement.reward, placement.id, 0, false, completed);
        }

        public void ShowInterstitial(AdPlacementDefinition placement, Action<AdShowResult> completed = null)
        {
            if (placement == null) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Ad placement is null."); return; }
            if (placement.EffectiveFormat != AdFormat.Interstitial) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Placement '" + placement.id + "' is not interstitial."); return; }
            ShowInterstitialInternal(placement, completed);
        }

        public void ShowBanner(AdPlacementDefinition placement, Action<AdShowResult> completed = null)
        {
            if (placement == null) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Ad placement is null."); return; }
            if (placement.EffectiveFormat != AdFormat.Banner) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Placement '" + placement.id + "' is not a banner."); return; }
            ShowBannerInternal(placement, completed);
        }

        private void ShowRewardedInternal(AdPlacementDefinition placement, Reward reward, string offerKey, int cooldownSeconds, bool synthetic, Action<AdShowResult> completed)
        {
            string error;
            if (!ValidatePlacement(placement, AdFormat.Rewarded, out error)) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, error); return; }
            if (reward == null || reward.amount <= 0L) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Rewarded placement needs a positive reward."); return; }
            if (!HasConsent(placement)) { CompleteImmediate(completed, AdResultCode.ConsentRequired, "Ads consent is required and was not granted (fail-closed)."); return; }
            if (!IsPresentationAllowed(placement)) { CompleteImmediate(completed, AdResultCode.NotAllowedNow, "Ads cannot be presented during loading or pause."); return; }
            if (pending.Count > 0) { CompleteImmediate(completed, AdResultCode.Busy, "Another ad request is already active."); return; }
            if (!string.IsNullOrEmpty(offerKey) && cooldownSeconds > 0 && IsOfferOnCooldown(offerKey, cooldownSeconds)) { CompleteImmediate(completed, AdResultCode.Cooldown, "Rewarded offer is on cooldown."); return; }

            string requestId = Guid.NewGuid().ToString("N");
            PendingAd request = new PendingAd
            {
                requestId = requestId,
                transactionId = "ad:reward:" + placement.id + ":" + requestId,
                format = AdFormat.Rewarded,
                placement = placement,
                reward = reward,
                completed = completed,
                rewardFlow = true,
                offerKey = offerKey,
                syntheticPlacement = synthetic,
                deadlineUtcTicks = clock.UtcNowTicks + (long)(Mathf.Max(0f, showTimeoutSeconds) * TimeSpan.TicksPerSecond)
            };
            RegisterPending(request);
            BeginShow(request, true, cooldownSeconds);
        }

        private void ShowInterstitialInternal(AdPlacementDefinition placement, Action<AdShowResult> completed)
        {
            string error;
            if (!ValidatePlacement(placement, AdFormat.Interstitial, out error)) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, error); return; }
            if (!HasConsent(placement)) { CompleteImmediate(completed, AdResultCode.ConsentRequired, "Ads consent is required and was not granted (fail-closed)."); return; }
            if (!IsPresentationAllowed(placement)) { CompleteImmediate(completed, AdResultCode.NotAllowedNow, "Ads cannot be presented during loading or pause."); return; }
            if (pending.Count > 0) { CompleteImmediate(completed, AdResultCode.Busy, "Another ad request is already active."); return; }
            AdResultCode cap = CheckFrequencyCaps(placement);
            if (cap != AdResultCode.Completed) { CompleteImmediate(completed, cap, "Interstitial frequency policy blocked the request: " + cap + "."); return; }

            string requestId = Guid.NewGuid().ToString("N");
            PendingAd request = new PendingAd
            {
                requestId = requestId,
                transactionId = "ad:interstitial:" + placement.id + ":" + requestId,
                format = AdFormat.Interstitial,
                placement = placement,
                completed = completed,
                rewardFlow = false,
                deadlineUtcTicks = clock.UtcNowTicks + (long)(Mathf.Max(0f, showTimeoutSeconds) * TimeSpan.TicksPerSecond)
            };
            RegisterPending(request);
            BeginShow(request, false, 0);
        }

        private void ShowBannerInternal(AdPlacementDefinition placement, Action<AdShowResult> completed)
        {
            string error;
            if (!ValidatePlacement(placement, AdFormat.Banner, out error)) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, error); return; }
            if (!HasConsent(placement)) { CompleteImmediate(completed, AdResultCode.ConsentRequired, "Ads consent is required and was not granted (fail-closed)."); return; }
            IAdProvider provider = ResolveProvider();
            if (provider == null || !provider.IsSupported) { CompleteImmediate(completed, AdResultCode.Unavailable, "Ad provider is unavailable."); return; }
            Action afterInit = delegate
            {
                AdShowResult result = new AdShowResult { Format = AdFormat.Banner, PlacementId = placement.id };
                bool shown = false;
                try { shown = provider.ShowBanner(placement.placementId, null, placement.bannerType, placement.bannerPosition); }
                catch (Exception exception) { result.Code = AdResultCode.Failed; result.Error = exception.Message; }
                if (shown) { result.Code = AdResultCode.Completed; activeBannerPlacementId = placement.placementId; }
                else if (result.Code != AdResultCode.Failed) { result.Code = AdResultCode.Unavailable; result.Error = "Banner could not be shown."; }
                Publish(result);
                if (completed != null) completed(result);
            };
            if (!provider.IsInitialized) InitializeProvider(provider, delegate(bool ok) { if (ok) afterInit(); else CompleteImmediate(completed, initTimedOut ? AdResultCode.Timeout : AdResultCode.Failed, lastInitError); });
            else afterInit();
        }

        private void RegisterPending(PendingAd request)
        {
            pending.Add(request);
            pendingByPlacement[request.placement.placementId] = request;
        }

        private void BeginShow(PendingAd request, bool rewarded, int cooldownSeconds)
        {
            IAdProvider provider = ResolveProvider();
            if (provider == null || !provider.IsSupported)
            {
                Complete(request, AdResultCode.Unavailable, "Ad provider is unavailable on this platform.", false);
                return;
            }
            if (!provider.IsInitialized)
            {
                InitializeProvider(provider, delegate(bool ok)
                {
                    if (request.completedFlag) return;
                    if (!ok)
                    {
                        Complete(request, initTimedOut ? AdResultCode.Timeout : AdResultCode.Failed, string.IsNullOrEmpty(lastInitError) ? "Ad provider initialization failed." : lastInitError, false);
                        return;
                    }
                    ContinueShow(request, provider, rewarded, cooldownSeconds);
                });
                return;
            }
            ContinueShow(request, provider, rewarded, cooldownSeconds);
        }

        private void ContinueShow(PendingAd request, IAdProvider provider, bool rewarded, int cooldownSeconds)
        {
            if (request.completedFlag) return;
            AdFormat format = request.format;
            string placementId = request.placement.placementId;
            bool ready;
            try { ready = provider.IsReady(format, placementId); }
            catch (Exception exception) { Complete(request, AdResultCode.Failed, exception.Message, false); return; }
            if (!ready)
            {
                try { provider.Preload(format, placementId); } catch (Exception exception) { Debug.LogWarning("[GameKit] Ad preload failed: " + exception.Message); }
                try { ready = provider.IsReady(format, placementId); } catch (Exception) { ready = false; }
                if (!ready) { Complete(request, AdResultCode.NotReady, "Ad is not ready for placement '" + request.placement.id + "' after preload.", false); return; }
            }
            if (!request.rewardFlow && CheckFrequencyCaps(request.placement) != AdResultCode.Completed)
            {
                Complete(request, CheckFrequencyCaps(request.placement), "Interstitial frequency policy changed before show.", false);
                return;
            }
            request.showInvoked = true;
            request.deadlineUtcTicks = clock.UtcNowTicks + (long)(Mathf.Max(0f, showTimeoutSeconds) * TimeSpan.TicksPerSecond);
            if (!request.rewardFlow)
            {
                AdHistory history = GetHistory(request.placement.id);
                long now = clock.UtcNowTicks;
                history.lastShownUtcTicks = now;
                history.sessionShows++;
                history.showTicks.Add(now);
                PruneHistory(history, now);
            }
            else if (!string.IsNullOrEmpty(request.offerKey) && cooldownSeconds > 0)
            {
                offerLastShown[request.offerKey] = clock.UtcNowTicks;
            }
            string expectedPlacement = request.placement.placementId;
            if (rewarded)
            {
                Action<AdProviderOutcome> callback = delegate(AdProviderOutcome outcome) { HandleRewardedOutcome(request, outcome); };
                try { provider.ShowRewarded(request.placement.placementId, callback); }
                catch (Exception exception) { Complete(request, AdResultCode.Failed, exception.Message, false); }
            }
            else
            {
                Action<AdProviderOutcome> callback = delegate(AdProviderOutcome outcome) { HandleInterstitialOutcome(request, outcome); };
                try { provider.ShowInterstitial(expectedPlacement, callback); }
                catch (Exception exception) { Complete(request, AdResultCode.Failed, exception.Message, false); }
            }
        }

        public void ShowRewardedOffer(RewardedAdOffer offer, Action<AdShowResult> completed = null)
        {
            if (offer == null || string.IsNullOrWhiteSpace(offer.placementId)) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Rewarded offer needs a placementId."); return; }
            if (offer.reward == null || offer.reward.amount <= 0L) { CompleteImmediate(completed, AdResultCode.InvalidPlacement, "Rewarded offer needs a positive reward."); return; }
            AdPlacementDefinition placement = FindPlacement(string.IsNullOrWhiteSpace(offer.id) ? offer.placementId : offer.id);
            if (placement == null && config != null) placement = config.FindPlacement(offer.placementId);
            bool synthetic = placement == null;
            if (synthetic)
            {
                placement = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                placement.id = string.IsNullOrWhiteSpace(offer.id) ? offer.placementId : offer.id;
                placement.placementId = offer.placementId;
                placement.rewarded = true;
                placement.format = AdFormat.Rewarded;
                placement.formatConfigured = true;
                placement.requireConsent = true;
                placement.reward = offer.reward;
            }
            string offerKey = placement.id + "|" + placement.placementId;
            ShowRewardedInternal(placement, offer.reward, offerKey, offer.cooldownSeconds, synthetic, completed);
        }

        private void HandleRewardedOutcome(PendingAd request, AdProviderOutcome outcome)
        {
            if (request.completedFlag)
            {
                DuplicateCallbackIgnored++;
                LateCallbackIgnored++;
                return;
            }
            AdOutcomeKind kind = outcome == null ? AdOutcomeKind.Failed : outcome.Kind;
            if (kind == AdOutcomeKind.Rewarded)
            {
                RewardGrantService grants = GetService<RewardGrantService>();
                if (grants == null) { Complete(request, AdResultCode.RewardGrantFailed, "RewardGrantService is missing; verified reward could not be granted.", false); return; }
                bool already = grants.IsGranted(request.transactionId);
                bool granted = false;
                if (already) granted = true;
                else
                {
                    try { granted = grants.Grant(request.transactionId, request.reward); }
                    catch (Exception exception) { Complete(request, AdResultCode.RewardGrantFailed, "Reward grant threw: " + exception.Message, false); return; }
                }
                if (!granted) { Complete(request, AdResultCode.RewardGrantFailed, "Reward grant failed.", false); return; }
                TotalRewardsGranted++;
                Complete(request, AdResultCode.CompletedWithReward, string.Empty, true);
                return;
            }
            if (kind == AdOutcomeKind.Closed) { Complete(request, AdResultCode.ClosedWithoutReward, "Rewarded ad closed without a verified reward.", false); return; }
            if (kind == AdOutcomeKind.Unavailable) { Complete(request, AdResultCode.Unavailable, outcome == null ? "Ad unavailable." : outcome.Error, false); return; }
            if (kind == AdOutcomeKind.Timeout) { Complete(request, AdResultCode.Timeout, "Ad timed out.", false); return; }
            Complete(request, AdResultCode.Failed, outcome == null || string.IsNullOrEmpty(outcome.Error) ? "Rewarded ad failed." : outcome.Error, false);
        }

        private void HandleInterstitialOutcome(PendingAd request, AdProviderOutcome outcome)
        {
            if (request.completedFlag) { DuplicateCallbackIgnored++; return; }
            AdOutcomeKind kind = outcome == null ? AdOutcomeKind.Failed : outcome.Kind;
            if (kind == AdOutcomeKind.Completed || kind == AdOutcomeKind.Closed || kind == AdOutcomeKind.Rewarded)
            {
                Complete(request, AdResultCode.Completed, string.Empty, false);
                return;
            }
            if (kind == AdOutcomeKind.Unavailable) { Complete(request, AdResultCode.Unavailable, outcome == null ? "Interstitial unavailable." : outcome.Error, false); return; }
            if (kind == AdOutcomeKind.Timeout) { Complete(request, AdResultCode.Timeout, "Interstitial timed out.", false); return; }
            Complete(request, AdResultCode.Failed, outcome == null || string.IsNullOrEmpty(outcome.Error) ? "Interstitial failed." : outcome.Error, false);
        }

        private void Complete(PendingAd request, AdResultCode code, string error, bool rewardGranted)
        {
            if (request == null || request.completedFlag) { if (request != null) DuplicateCallbackIgnored++; return; }
            request.completedFlag = true;
            pending.Remove(request);
            PendingAd mapped;
            if (pendingByPlacement.TryGetValue(request.placement.placementId, out mapped) && ReferenceEquals(mapped, request)) pendingByPlacement.Remove(request.placement.placementId);
            AdShowResult result = new AdShowResult
            {
                Code = code,
                RewardGranted = rewardGranted,
                Format = request.format,
                PlacementId = request.placement.id,
                RequestId = request.requestId,
                Error = error
            };
            AnalyticsService analytics = GetService<AnalyticsService>();
            if (analytics != null)
            {
                if (request.rewardFlow) analytics.TrackAdRewarded(request.placement.id, code == AdResultCode.CompletedWithReward && rewardGranted);
                else if (code == AdResultCode.Completed) analytics.TrackAdInterstitial(request.placement.id);
            }
            Publish(result);
            if (request.completed != null)
            {
                try { request.completed(result); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] Ad completion callback failed: " + exception.Message); }
            }
            if (request.syntheticPlacement && request.placement != null)
            {
                if (Application.isPlaying) Destroy(request.placement); else DestroyImmediate(request.placement);
            }
        }

        private void CompleteImmediate(Action<AdShowResult> completed, AdResultCode code, string error)
        {
            AdShowResult result = new AdShowResult { Code = code, Error = error, RewardGranted = false };
            Publish(result);
            if (completed != null) completed(result);
        }

        private void Publish(AdShowResult result)
        {
            if (ResultReported != null) ResultReported(result);
        }

        public void HideBanner()
        {
            if (string.IsNullOrEmpty(activeBannerPlacementId)) return;
            IAdProvider provider = ResolveProvider();
            if (provider != null) { try { provider.HideBanner(); } catch (Exception exception) { Debug.LogWarning("[GameKit] Banner hide failed: " + exception.Message); } }
        }

        public void DestroyBanner()
        {
            IAdProvider provider = ResolveProvider();
            if (provider != null) { try { provider.DestroyBanner(); } catch (Exception exception) { Debug.LogWarning("[GameKit] Banner destroy failed: " + exception.Message); } }
            activeBannerPlacementId = null;
        }

        // ---- Policy helpers -------------------------------------------------------------------

        private bool ValidatePlacement(AdPlacementDefinition placement, AdFormat expected, out string error)
        {
            error = string.Empty;
            if (placement == null) { error = "Ad placement is null."; return false; }
            if (string.IsNullOrWhiteSpace(placement.id)) { error = "Ad placement needs a stable id."; return false; }
            if (string.IsNullOrWhiteSpace(placement.placementId)) { error = "Ad placement '" + placement.id + "' needs a network placementId."; return false; }
            if (placement.EffectiveFormat != expected) { error = "Ad placement '" + placement.id + "' has format " + placement.EffectiveFormat + ", expected " + expected + "."; return false; }
            if (expected != AdFormat.Rewarded && placement.reward != null) { error = "Non-rewarded placement '" + placement.id + "' should not define a reward."; return false; }
            if (placement.minIntervalSeconds < 0f || placement.maxPerSession < 0 || placement.maxPerMinute < 0) { error = "Ad placement '" + placement.id + "' has invalid frequency settings."; return false; }
            return true;
        }

        private bool HasConsent(AdPlacementDefinition placement)
        {
            if (placement == null || !placement.requireConsent) return true;
            ConsentSystem consent = GetService<ConsentSystem>();
            return consent != null && consent.HasConsent(ConsentPurpose.Ads);
        }

        private bool IsPresentationAllowed(AdPlacementDefinition placement)
        {
            GameStateManager state = GetService<GameStateManager>();
            if (state == null) return true;
            if (state.Current == GameState.Paused || state.IsPaused) return false;
            if (state.Current == GameState.Loading && (placement == null || !placement.allowDuringLoading)) return false;
            return true;
        }

        private AdHistory GetHistory(string placementId)
        {
            AdHistory history;
            if (!histories.TryGetValue(placementId, out history)) { history = new AdHistory(); histories[placementId] = history; }
            return history;
        }

        private void PruneHistory(AdHistory history, long nowTicks)
        {
            long cutoff = nowTicks - TimeSpan.TicksPerMinute;
            while (history.showTicks.Count > 0 && history.showTicks[0] <= cutoff) history.showTicks.RemoveAt(0);
        }

        private AdResultCode CheckFrequencyCaps(AdPlacementDefinition placement)
        {
            AdHistory history = GetHistory(placement.id);
            long now = clock.UtcNowTicks;
            PruneHistory(history, now);
            if (placement.minIntervalSeconds > 0f && history.lastShownUtcTicks > 0L &&
                now - history.lastShownUtcTicks < (long)(placement.minIntervalSeconds * TimeSpan.TicksPerSecond))
                return AdResultCode.Cooldown;
            if (placement.maxPerMinute > 0 && history.showTicks.Count >= placement.maxPerMinute)
                return AdResultCode.FrequencyCapped;
            if (placement.maxPerSession > 0 && history.sessionShows >= placement.maxPerSession)
                return AdResultCode.FrequencyCapped;
            return AdResultCode.Completed;
        }

        private bool IsOfferOnCooldown(string offerKey, int cooldownSeconds)
        {
            long last;
            if (!offerLastShown.TryGetValue(offerKey, out last)) return false;
            return clock.UtcNowTicks - last < cooldownSeconds * TimeSpan.TicksPerSecond;
        }

        /// <summary>Checks pending timeouts and initialization timeout using the injected clock. Called every frame and directly by tests.</summary>
        public void Tick()
        {
            long now = clock.UtcNowTicks;
            if (initInProgress && initDeadlineUtcTicks > 0L && now >= initDeadlineUtcTicks) TimeoutInitialization();
            if (pending.Count == 0) return;
            PendingAd[] copy = pending.ToArray();
            for (int i = 0; i < copy.Length; i++)
            {
                PendingAd request = copy[i];
                if (request == null || request.completedFlag) continue;
                if (showTimeoutSeconds > 0f && now >= request.deadlineUtcTicks)
                {
                    request.timedOut = true;
                    Complete(request, AdResultCode.Timeout, "Ad timed out waiting for the provider callback.", false);
                }
                else if (initFailed && !initInProgress)
                {
                    Complete(request, initTimedOut ? AdResultCode.Timeout : AdResultCode.Failed, string.IsNullOrEmpty(lastInitError) ? "Ad provider initialization failed." : lastInitError, false);
                }
            }
        }

        private void Update() { if (pending.Count > 0 || initInProgress) Tick(); }

        public AdStatus GetStatus(AdFormat format, string placementId)
        {
            IAdProvider provider = ResolveProvider();
            if (provider == null) return AdStatus.Unavailable;
            if (!string.IsNullOrEmpty(placementId))
            {
                PendingAd request;
                if (pendingByPlacement.TryGetValue(placementId, out request) && request != null && !request.completedFlag)
                    return request.showInvoked ? AdStatus.Showing : AdStatus.Loading;
            }
            if (!provider.IsSupported) return AdStatus.Unavailable;
            if (!provider.IsInitialized) return initFailed ? AdStatus.Failed : AdStatus.Initializing;
            try { return provider.IsReady(format, placementId) ? AdStatus.Loaded : AdStatus.Loading; }
            catch (Exception) { return AdStatus.Failed; }
        }
    }
}
