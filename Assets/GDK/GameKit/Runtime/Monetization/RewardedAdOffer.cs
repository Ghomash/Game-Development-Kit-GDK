using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Rewarded Ad Offer")]
    public sealed class RewardedAdOffer : ScriptableObject
    {
        public string id;
        public string placementId;
        public Reward reward;
        public int cooldownSeconds;
        public bool requireConsent = true;
    }

    /// <summary>
    /// Convenience flow for rewarded offers. Delegates to AdsFlowService so reward verification,
    /// consent, cooldown and idempotent grant rules live in one place.
    /// </summary>
    public sealed class MonetizationFlow : GameKitServiceBehaviour
    {
        public void ShowRewarded(RewardedAdOffer offer, Action<bool> completed = null)
        {
            ShowRewarded(offer, delegate(AdShowResult result)
            {
                if (completed != null) completed(result.Code == AdResultCode.CompletedWithReward && result.RewardGranted);
            });
        }

        public void ShowRewarded(RewardedAdOffer offer, Action<AdShowResult> completed)
        {
            if (offer == null) { if (completed != null) completed(new AdShowResult { Code = AdResultCode.InvalidPlacement, Error = "Rewarded offer is null." }); return; }
            AdsFlowService flow = GetService<AdsFlowService>();
            if (flow == null) { if (completed != null) completed(new AdShowResult { Code = AdResultCode.Unavailable, Error = "AdsFlowService is missing." }); return; }
            if (offer.requireConsent)
            {
                ConsentSystem consent = GetService<ConsentSystem>();
                if (consent == null || !consent.HasConsent(ConsentPurpose.Ads))
                {
                    AdShowResult blocked = new AdShowResult { Code = AdResultCode.ConsentRequired, Error = "Ads consent is required and was not granted (fail-closed).", PlacementId = offer.id };
                    if (completed != null) completed(blocked);
                    return;
                }
            }
            flow.ShowRewardedOffer(offer, completed);
        }
    }
}
