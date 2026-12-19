using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum AdFormat { Rewarded, Interstitial, Banner }
    public enum AdStatus { Unavailable, Initializing, Ready, Loading, Loaded, Showing, Completed, Closed, Failed, Rewarded }
    public enum AdOutcomeKind { Rewarded, Completed, Closed, Failed, Unavailable, Timeout }
    public enum AdResultCode
    {
        CompletedWithReward,
        ClosedWithoutReward,
        Completed,
        Unavailable,
        Failed,
        Timeout,
        Cooldown,
        FrequencyCapped,
        ConsentRequired,
        Busy,
        NotReady,
        NotAllowedNow,
        InvalidPlacement,
        RewardGrantFailed,
        Cancelled
    }

    public sealed class AdInitResult
    {
        public bool Success;
        public string Error;
    }

    public sealed class AdProviderOutcome
    {
        public AdOutcomeKind Kind;
        public string PlacementId;
        public string Error;
    }

    public sealed class AdShowResult
    {
        public AdResultCode Code;
        public bool RewardGranted;
        public AdFormat Format;
        public string PlacementId;
        public string RequestId;
        public string Error;
        public bool IsSuccess
        {
            get
            {
                return Code == AdResultCode.CompletedWithReward || Code == AdResultCode.ClosedWithoutReward || Code == AdResultCode.Completed;
            }
        }
        public bool HasReward { get { return Code == AdResultCode.CompletedWithReward && RewardGranted; } }
    }

    /// <summary>Provider-independent ad contract. Gameplay only calls the flow layer, never a provider or SDK directly.</summary>
    public interface IAdProvider
    {
        string ProviderName { get; }
        bool IsSupported { get; }
        bool IsInitialized { get; }
        void Initialize(string appId, Action<AdInitResult> completed = null);
        void Dispose();
        bool IsReady(AdFormat format, string placementId);
        void Preload(AdFormat format, string placementId);
        void ShowRewarded(string placementId, Action<AdProviderOutcome> completed);
        void ShowInterstitial(string placementId, Action<AdProviderOutcome> completed);
        bool ShowBanner(string placementId, Action<AdProviderOutcome> completed = null, int bannerType = 0, int bannerPosition = 1);
        void HideBanner();
        void DestroyBanner();
    }

    public sealed class UnavailableAdProvider : IAdProvider
    {
        public string ProviderName { get { return "Unavailable"; } }
        public bool IsSupported { get { return false; } }
        public bool IsInitialized { get; private set; }
        public string Reason { get; set; }

        public UnavailableAdProvider(string reason = null) { Reason = reason ?? "No ad provider is configured."; }
        public void Initialize(string appId, Action<AdInitResult> completed = null)
        {
            IsInitialized = false;
            if (completed != null) completed(new AdInitResult { Success = false, Error = Reason });
        }
        public void Dispose() { IsInitialized = false; }
        public bool IsReady(AdFormat format, string placementId) { return false; }
        public void Preload(AdFormat format, string placementId) { }
        public void ShowRewarded(string placementId, Action<AdProviderOutcome> completed) { Complete(completed, placementId); }
        public void ShowInterstitial(string placementId, Action<AdProviderOutcome> completed) { Complete(completed, placementId); }
        public bool ShowBanner(string placementId, Action<AdProviderOutcome> completed = null, int bannerType = 0, int bannerPosition = 1) { Complete(completed, placementId); return false; }
        public void HideBanner() { }
        public void DestroyBanner() { }
        private void Complete(Action<AdProviderOutcome> completed, string placementId)
        {
            if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Unavailable, PlacementId = placementId, Error = Reason });
        }
    }

    /// <summary>
    /// Deterministic provider for Editor/tests. Can auto-complete or hold callbacks for manual
    /// late/duplicate/time-out simulation.
    /// </summary>
    public sealed class MockAdProvider : IAdProvider
    {
        public string ProviderName { get { return "Mock"; } }
        public bool IsSupported { get; set; }
        public bool IsInitialized { get; private set; }
        public bool InitSucceeds { get; set; }
        public bool Ready { get; set; }
        public bool AutoComplete { get; set; }
        public bool DuplicateNextCallback { get; set; }
        public AdOutcomeKind DefaultRewardedOutcome { get; set; }
        public AdOutcomeKind DefaultInterstitialOutcome { get; set; }
        public int InitializeCalls { get; private set; }
        public int ShowRewardedCalls { get; private set; }
        public int ShowInterstitialCalls { get; private set; }
        public int ShowBannerCalls { get; private set; }
        public bool BannerVisible { get; private set; }
        public bool BannerDestroyed { get; private set; }
        public string BannerPlacementId { get; private set; }
        public string LastAppId { get; private set; }
        public Action<AdProviderOutcome> PendingRewarded { get; private set; }
        public Action<AdProviderOutcome> PendingInterstitial { get; private set; }
        public string PendingRewardedPlacement { get; private set; }
        public string PendingInterstitialPlacement { get; private set; }
        private string lastRewardedPlacement;
        private string lastInterstitialPlacement;

        public MockAdProvider()
        {
            IsSupported = true;
            InitSucceeds = true;
            Ready = true;
            AutoComplete = true;
            DefaultRewardedOutcome = AdOutcomeKind.Rewarded;
            DefaultInterstitialOutcome = AdOutcomeKind.Completed;
        }

        public void Initialize(string appId, Action<AdInitResult> completed = null)
        {
            InitializeCalls++;
            LastAppId = appId;
            IsInitialized = InitSucceeds;
            if (completed != null) completed(new AdInitResult { Success = InitSucceeds, Error = InitSucceeds ? string.Empty : "Mock initialization failed." });
        }

        public void Dispose()
        {
            IsInitialized = false;
            PendingRewarded = null;
            PendingInterstitial = null;
            BannerVisible = false;
            BannerDestroyed = true;
        }

        public bool IsReady(AdFormat format, string placementId) { return IsSupported && IsInitialized && Ready; }
        public void Preload(AdFormat format, string placementId) { }

        public void ShowRewarded(string placementId, Action<AdProviderOutcome> completed)
        {
            ShowRewardedCalls++;
            lastRewardedPlacement = placementId;
            if (!IsSupported || !IsInitialized) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Mock provider is not initialized."); return; }
            if (!Ready) { Complete(completed, AdOutcomeKind.Failed, placementId, "Mock ad is not ready."); return; }
            PendingRewarded = completed;
            PendingRewardedPlacement = placementId;
            if (AutoComplete) EmitPendingRewarded(new AdProviderOutcome { Kind = DefaultRewardedOutcome, PlacementId = placementId }, DuplicateNextCallback);
            DuplicateNextCallback = false;
        }

        public void ShowInterstitial(string placementId, Action<AdProviderOutcome> completed)
        {
            ShowInterstitialCalls++;
            lastInterstitialPlacement = placementId;
            if (!IsSupported || !IsInitialized) { Complete(completed, AdOutcomeKind.Unavailable, placementId, "Mock provider is not initialized."); return; }
            if (!Ready) { Complete(completed, AdOutcomeKind.Failed, placementId, "Mock ad is not ready."); return; }
            PendingInterstitial = completed;
            PendingInterstitialPlacement = placementId;
            if (AutoComplete) EmitPendingInterstitial(new AdProviderOutcome { Kind = DefaultInterstitialOutcome, PlacementId = placementId }, DuplicateNextCallback);
            DuplicateNextCallback = false;
        }

        public void EmitPendingRewarded(AdProviderOutcome outcome, bool invokeTwice = false)
        {
            Action<AdProviderOutcome> callback = PendingRewarded;
            if (callback == null) return;
            if (string.IsNullOrEmpty(outcome.PlacementId)) outcome.PlacementId = lastRewardedPlacement;
            callback(outcome);
            if (invokeTwice) callback(outcome);
        }

        public void EmitPendingInterstitial(AdProviderOutcome outcome, bool invokeTwice = false)
        {
            Action<AdProviderOutcome> callback = PendingInterstitial;
            if (callback == null) return;
            if (string.IsNullOrEmpty(outcome.PlacementId)) outcome.PlacementId = lastInterstitialPlacement;
            callback(outcome);
            if (invokeTwice) callback(outcome);
        }

        public void ClearPendingRewardedForTest() { PendingRewarded = null; }
        public void ClearPendingInterstitialForTest() { PendingInterstitial = null; }

        public bool ShowBanner(string placementId, Action<AdProviderOutcome> completed = null, int bannerType = 0, int bannerPosition = 1)
        {
            ShowBannerCalls++;
            if (!IsSupported || !IsInitialized || !Ready)
            {
                if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Unavailable, PlacementId = placementId });
                return false;
            }
            BannerVisible = true;
            BannerDestroyed = false;
            BannerPlacementId = placementId;
            if (completed != null) completed(new AdProviderOutcome { Kind = AdOutcomeKind.Completed, PlacementId = placementId });
            return true;
        }

        public void HideBanner() { BannerVisible = false; }
        public void DestroyBanner() { BannerVisible = false; BannerDestroyed = true; BannerPlacementId = null; }

        private static void Complete(Action<AdProviderOutcome> completed, AdOutcomeKind kind, string placementId, string error = null)
        {
            if (completed != null) completed(new AdProviderOutcome { Kind = kind, PlacementId = placementId, Error = error });
        }
    }

    public enum AdProviderKind { None, Mock, Adivery }
    public enum AdEnvironment { Test, Production }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Ad Provider Config")]
    public sealed class AdProviderConfig : ScriptableObject
    {
        public AdProviderKind providerKind = AdProviderKind.None;
        public AdEnvironment environment = AdEnvironment.Test;
        public string appId;
        public bool enableLogging;
        public List<AdPlacementDefinition> placements = new List<AdPlacementDefinition>();

        public AdPlacementDefinition FindPlacement(string idOrPlacementId)
        {
            if (string.IsNullOrWhiteSpace(idOrPlacementId) || placements == null) return null;
            for (int i = 0; i < placements.Count; i++)
            {
                AdPlacementDefinition placement = placements[i];
                if (placement == null) continue;
                if (string.Equals(placement.id, idOrPlacementId, StringComparison.Ordinal) ||
                    string.Equals(placement.placementId, idOrPlacementId, StringComparison.Ordinal)) return placement;
            }
            return null;
        }
    }

    public static class AdConfigValidator
    {
        public static List<ValidationIssue> Validate(AdProviderConfig config, IEnumerable<AdPlacementDefinition> additionalPlacements = null)
        {
            var issues = new List<ValidationIssue>();
            if (config == null)
            {
                issues.Add(new ValidationIssue { code = "missing_config", message = "Ad provider config is missing." });
                return issues;
            }
            if (config.providerKind == AdProviderKind.Adivery && string.IsNullOrWhiteSpace(config.appId))
                issues.Add(new ValidationIssue { code = "missing_app_id", message = "Adivery provider config needs an appId (configure it in the environment asset, never in source).", assetId = config.name });
            if (config.providerKind == AdProviderKind.Adivery && string.IsNullOrWhiteSpace(config.appId))
            {
                // Already reported above; keep the specific check for test/production secret-free config.
            }
            if (config.environment == AdEnvironment.Test && config.providerKind == AdProviderKind.None)
                issues.Add(new ValidationIssue { code = "test_provider_missing", message = "Test config has no provider. Set Mock so test flows can be simulated.", assetId = config.name });
            if (config.environment == AdEnvironment.Production && config.providerKind == AdProviderKind.Mock)
                issues.Add(new ValidationIssue { code = "mock_in_production", message = "Production config cannot use the Mock ad provider.", assetId = config.name });
            if (config.environment == AdEnvironment.Production && config.providerKind == AdProviderKind.Adivery && string.IsNullOrWhiteSpace(config.appId))
                issues.Add(new ValidationIssue { code = "production_not_configured", message = "Production Adivery config needs a real appId and placement ids.", assetId = config.name });

            var idSet = new HashSet<string>(StringComparer.Ordinal);
            var platformSet = new HashSet<string>(StringComparer.Ordinal);
            var all = new List<AdPlacementDefinition>();
            if (config.placements != null) all.AddRange(config.placements);
            if (additionalPlacements != null)
                foreach (AdPlacementDefinition extra in additionalPlacements) if (extra != null) all.Add(extra);
            for (int i = 0; i < all.Count; i++)
            {
                AdPlacementDefinition p = all[i];
                if (p == null) { issues.Add(new ValidationIssue { code = "null_placement", message = "Ad placement list contains a null entry.", assetId = config.name }); continue; }
                string label = string.IsNullOrWhiteSpace(p.id) ? "<missing>" : p.id;
                if (string.IsNullOrWhiteSpace(p.id) || !string.Equals(p.id, p.id.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_placement_id", message = "Ad placement " + i + " needs a stable id without whitespace.", assetId = config.name });
                else if (!idSet.Add(p.id)) issues.Add(new ValidationIssue { code = "duplicate_placement_id", message = "Duplicate ad placement id '" + p.id + "'.", assetId = p.id });
                if (string.IsNullOrWhiteSpace(p.placementId))
                    issues.Add(new ValidationIssue { code = "missing_placement_network_id", message = "Ad placement '" + label + "' needs a network placementId.", assetId = p.id });
                else if (!platformSet.Add(p.placementId))
                    issues.Add(new ValidationIssue { code = "duplicate_placement_network_id", message = "Network placementId '" + p.placementId + "' is used more than once.", assetId = p.id });
                if (p.minIntervalSeconds < 0f) issues.Add(new ValidationIssue { code = "invalid_interval", message = "Ad placement '" + label + "' minIntervalSeconds cannot be negative.", assetId = p.id });
                if (p.maxPerMinute < 0 || p.maxPerSession < 0) issues.Add(new ValidationIssue { code = "invalid_cap", message = "Ad placement '" + label + "' frequency caps cannot be negative.", assetId = p.id });
                AdFormat format = p.EffectiveFormat;
                if (p.formatConfigured && p.rewarded && format != AdFormat.Rewarded)
                    issues.Add(new ValidationIssue { code = "format_mismatch", message = "Ad placement '" + label + "' has rewarded=true but format=" + format + ".", assetId = p.id });
                if (p.formatConfigured && !p.rewarded && format == AdFormat.Rewarded)
                    issues.Add(new ValidationIssue { code = "format_mismatch", message = "Ad placement '" + label + "' has rewarded=false but format=Rewarded.", assetId = p.id });
                if (format == AdFormat.Rewarded && p.reward == null)
                    issues.Add(new ValidationIssue { code = "missing_reward", message = "Rewarded placement '" + label + "' needs a reward.", assetId = p.id });
                if (format != AdFormat.Rewarded && p.reward != null)
                    issues.Add(new ValidationIssue { code = "unexpected_reward", message = "Non-rewarded placement '" + label + "' should not define a reward.", assetId = p.id });
                if (p.reward != null)
                {
                    if (p.reward.amount <= 0L) issues.Add(new ValidationIssue { code = "invalid_reward", message = "Ad placement '" + label + "' reward amount must be positive.", assetId = p.id });
                    if ((p.reward.type == RewardType.Currency || p.reward.type == RewardType.Item) && string.IsNullOrWhiteSpace(p.reward.id))
                        issues.Add(new ValidationIssue { code = "invalid_reward", message = "Ad placement '" + label + "' reward needs an id.", assetId = p.id });
                }
                if (p.requireConsent == false)
                    issues.Add(new ValidationIssue { code = "consent_disabled", message = "Ad placement '" + label + "' disables consent. Keep requireConsent=true unless product/legal rules explicitly allow it.", assetId = p.id });
            }
            return issues;
        }
    }
}
