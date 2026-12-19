using System;
using System.Collections.Generic;
using AdiveryUnity;
using AdiverySdk = AdiveryUnity.Adivery;
using UnityEngine;

namespace Ghomash.GameKit.Integrations.Adivery
{
    /// <summary>
    /// Adivery adapter isolated behind IAdProvider. Uses the verified local wrapper API and is
    /// Android-only. This assembly compiles without the native Adivery SDK, but device builds need
    /// the native com.adivery:sdk dependency and a real device test (not performed by Editor checks).
    /// </summary>
    public sealed class AdiveryAdProvider : IAdProvider
    {
        private AdiveryListener listener;
        private readonly HashSet<string> rewardedLoaded = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> interstitialLoaded = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Action<AdProviderOutcome>> pendingRewarded = new Dictionary<string, Action<AdProviderOutcome>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Action<AdProviderOutcome>> pendingInterstitial = new Dictionary<string, Action<AdProviderOutcome>>(StringComparer.Ordinal);
        private bool initialized;
        private BannerAd banner;
        private Action<AdProviderOutcome> pendingBanner;
        private bool bannerDestroyed;

        public string ProviderName { get { return "Adivery"; } }
        public bool IsSupported { get { return Application.platform == RuntimePlatform.Android; } }
        public bool IsInitialized { get { return initialized; } }
        public string LastError { get; private set; }
        public bool LoggingEnabled { get; set; }

        public void Initialize(string appId, Action<AdInitResult> completed = null)
        {
            if (!IsSupported)
            {
                Fail(completed, "Adivery Unity wrapper supports Android only.");
                return;
            }
            if (initialized)
            {
                if (completed != null) completed(new AdInitResult { Success = true });
                return;
            }
            if (string.IsNullOrWhiteSpace(appId))
            {
                Fail(completed, "Adivery appId is missing. Configure it in the Test/Production AdProviderConfig asset.");
                return;
            }
            try
            {
                listener = new AdiveryListener();
                listener.OnError += HandleError;
                listener.OnRewardedAdLoaded += HandleRewardedLoaded;
                listener.OnInterstitialAdLoaded += HandleInterstitialLoaded;
                listener.OnRewardedAdClosed += HandleRewardedClosed;
                listener.OnInterstitialAdClosed += HandleInterstitialClosed;
                AdiverySdk.AddListener(listener);
                if (LoggingEnabled) AdiverySdk.SetLoggingEnabled(true);
                AdiverySdk.Configure(appId);
                initialized = true;
                if (completed != null) completed(new AdInitResult { Success = true });
            }
            catch (Exception exception)
            {
                initialized = false;
                LastError = "Adivery initialization failed: " + exception.Message;
                Debug.LogWarning("[GameKit] " + LastError);
                if (completed != null) completed(new AdInitResult { Success = false, Error = LastError });
            }
        }

        public void Dispose()
        {
            if (listener != null)
            {
                listener.OnError -= HandleError;
                listener.OnRewardedAdLoaded -= HandleRewardedLoaded;
                listener.OnInterstitialAdLoaded -= HandleInterstitialLoaded;
                listener.OnRewardedAdClosed -= HandleRewardedClosed;
                listener.OnInterstitialAdClosed -= HandleInterstitialClosed;
                if (IsSupported)
                {
                    try { AdiverySdk.RemoveListener(listener); } catch (Exception) { }
                }
                listener = null;
            }
            DestroyBanner();
            pendingRewarded.Clear();
            pendingInterstitial.Clear();
            rewardedLoaded.Clear();
            interstitialLoaded.Clear();
            initialized = false;
        }

        public bool IsReady(AdFormat format, string placementId)
        {
            if (!IsSupported || !initialized || string.IsNullOrWhiteSpace(placementId)) return false;
            try
            {
                if (format == AdFormat.Rewarded) return rewardedLoaded.Contains(placementId) || AdiverySdk.IsLoaded(placementId);
                if (format == AdFormat.Interstitial) return interstitialLoaded.Contains(placementId) || AdiverySdk.IsLoaded(placementId);
                return true;
            }
            catch (Exception exception)
            {
                LastError = "Adivery readiness check failed: " + exception.Message;
                return false;
            }
        }

        public void Preload(AdFormat format, string placementId)
        {
            if (!IsSupported || !initialized || string.IsNullOrWhiteSpace(placementId)) return;
            try
            {
                if (format == AdFormat.Rewarded) AdiverySdk.PrepareRewardedAd(placementId);
                else if (format == AdFormat.Interstitial) AdiverySdk.PrepareInterstitialAd(placementId);
            }
            catch (Exception exception) { LastError = "Adivery preload failed: " + exception.Message; }
        }

        public void ShowRewarded(string placementId, Action<AdProviderOutcome> completed)
        {
            if (!IsSupported || !initialized) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Adivery is not initialized on Android."); return; }
            if (!IsReady(AdFormat.Rewarded, placementId)) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Adivery rewarded ad is not loaded."); return; }
            pendingRewarded[placementId] = completed;
            try { AdiverySdk.Show(placementId); }
            catch (Exception exception)
            {
                pendingRewarded.Remove(placementId);
                Complete(completed, AdOutcomeKind.Failed, placementId, exception.Message);
            }
        }

        public void ShowInterstitial(string placementId, Action<AdProviderOutcome> completed)
        {
            if (!IsSupported || !initialized) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Adivery is not initialized on Android."); return; }
            if (!IsReady(AdFormat.Interstitial, placementId)) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Adivery interstitial ad is not loaded."); return; }
            pendingInterstitial[placementId] = completed;
            try { AdiverySdk.Show(placementId); }
            catch (Exception exception)
            {
                pendingInterstitial.Remove(placementId);
                Complete(completed, AdOutcomeKind.Failed, placementId, exception.Message);
            }
        }

        public bool ShowBanner(string placementId, Action<AdProviderOutcome> completed = null, int bannerType = 0, int bannerPosition = 1)
        {
            if (!IsSupported || !initialized || string.IsNullOrWhiteSpace(placementId))
            {
                Complete(completed, AdOutcomeKind.Unavailable, placementId, "Adivery banner is unavailable.");
                return false;
            }
            try
            {
                if (banner != null) { banner.Destroy(); banner = null; }
                bannerDestroyed = false;
                banner = new BannerAd(placementId, bannerType, bannerPosition);
                pendingBanner = completed;
                banner.OnAdLoaded += HandleBannerLoaded;
                banner.OnError += HandleBannerError;
                banner.LoadAd();
                if (banner.IsLoaded()) HandleBannerLoaded(banner, EventArgs.Empty);
                return true;
            }
            catch (Exception exception)
            {
                LastError = "Adivery banner failed: " + exception.Message;
                Complete(completed, AdOutcomeKind.Failed, placementId, LastError);
                return false;
            }
        }

        public void HideBanner() { if (banner != null && IsSupported) { try { banner.Hide(); } catch (Exception exception) { LastError = exception.Message; } } }

        public void DestroyBanner()
        {
            if (banner != null)
            {
                banner.OnAdLoaded -= HandleBannerLoaded;
                banner.OnError -= HandleBannerError;
                if (IsSupported) { try { banner.Destroy(); } catch (Exception exception) { LastError = exception.Message; } }
                banner = null;
            }
            bannerDestroyed = true;
            pendingBanner = null;
        }

        private void HandleRewardedLoaded(object sender, string placementId)
        {
            if (!string.IsNullOrEmpty(placementId)) rewardedLoaded.Add(placementId);
        }

        private void HandleInterstitialLoaded(object sender, string placementId)
        {
            if (!string.IsNullOrEmpty(placementId)) interstitialLoaded.Add(placementId);
        }

        private void HandleRewardedClosed(object sender, AdiveryReward reward)
        {
            if (reward == null || string.IsNullOrEmpty(reward.PlacementId)) return;
            Action<AdProviderOutcome> callback;
            if (!pendingRewarded.TryGetValue(reward.PlacementId, out callback)) return;
            pendingRewarded.Remove(reward.PlacementId);
            rewardedLoaded.Remove(reward.PlacementId);
            // Only Adivery's verified isRewarded flag counts; closing early never grants a reward.
            if (callback != null) callback(new AdProviderOutcome { Kind = reward.IsRewarded ? AdOutcomeKind.Rewarded : AdOutcomeKind.Closed, PlacementId = reward.PlacementId });
        }

        private void HandleInterstitialClosed(object sender, string placementId)
        {
            Action<AdProviderOutcome> callback;
            if (string.IsNullOrEmpty(placementId) || !pendingInterstitial.TryGetValue(placementId, out callback)) return;
            pendingInterstitial.Remove(placementId);
            interstitialLoaded.Remove(placementId);
            if (callback != null) callback(new AdProviderOutcome { Kind = AdOutcomeKind.Completed, PlacementId = placementId });
        }

        private void HandleBannerLoaded(object sender, EventArgs args)
        {
            if (banner == null || bannerDestroyed || !IsSupported) return;
            try
            {
                if (banner.IsLoaded()) banner.Show();
                if (pendingBanner != null)
                {
                    Action<AdProviderOutcome> callback = pendingBanner;
                    pendingBanner = null;
                    callback(new AdProviderOutcome { Kind = AdOutcomeKind.Completed, PlacementId = "banner" });
                }
            }
            catch (Exception exception)
            {
                LastError = "Adivery banner show failed: " + exception.Message;
                Action<AdProviderOutcome> callback = pendingBanner;
                pendingBanner = null;
                Complete(callback, AdOutcomeKind.Failed, "banner", LastError);
            }
        }

        private void HandleBannerError(object sender, string reason)
        {
            LastError = "Adivery banner error: " + reason;
            Action<AdProviderOutcome> callback = pendingBanner;
            pendingBanner = null;
            Complete(callback, AdOutcomeKind.Failed, "banner", LastError);
        }

        private void HandleError(object sender, AdiveryError error)
        {
            // Official Adivery docs note onError can fire while an ad still becomes available.
            // Record the error, but let the flow timeout/readiness check decide the request result.
            LastError = error == null ? "Adivery reported an error." : ("Adivery error [" + error.PlacementId + "]: " + error.Reason);
            Debug.LogWarning("[GameKit] " + LastError);
        }

        private static void Complete(Action<AdProviderOutcome> completed, AdOutcomeKind kind, string placementId, string error)
        {
            if (completed != null) completed(new AdProviderOutcome { Kind = kind, PlacementId = placementId, Error = error });
        }

        private void Fail(Action<AdInitResult> completed, string error)
        {
            LastError = error;
            if (completed != null) completed(new AdInitResult { Success = false, Error = error });
        }
    }

    /// <summary>
    /// Scene bootstrap that installs the Adivery provider into PlatformServices and hands the
    /// environment config to AdsFlowService. Keep test and production configs in separate assets.
    /// </summary>
    public sealed class AdiveryAdBootstrap : MonoBehaviour
    {
        [SerializeField] private AdProviderConfig config;

        private void Awake()
        {
            GameKitRuntime runtime = GameKitRuntime.Ensure();
            PlatformServices platform = runtime.Get<PlatformServices>();
            if (platform == null) platform = gameObject.AddComponent<PlatformServices>();
            AdiveryAdProvider provider = new AdiveryAdProvider();
            if (config != null) provider.LoggingEnabled = config.enableLogging;
            platform.AdProvider = provider;
            AdsFlowService flow = runtime.Get<AdsFlowService>();
            if (flow != null && config != null) flow.Configure(config);
        }
    }
}
