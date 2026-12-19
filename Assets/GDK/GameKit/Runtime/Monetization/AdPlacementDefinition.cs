using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Ad Placement Definition")]
    public sealed class AdPlacementDefinition : ScriptableObject
    {
        public string id;
        public string placementId;
        public bool rewarded;
        public bool requireConsent = true;
        [SerializeReference] public Reward reward;
        public AdFormat format = AdFormat.Rewarded;
        public bool formatConfigured;
        public float minIntervalSeconds;
        public int maxPerSession;
        public int maxPerMinute;
        public bool allowDuringLoading;
        public int bannerType;
        public int bannerPosition = 1;

        public AdFormat EffectiveFormat
        {
            get
            {
                if (formatConfigured) return format;
                return rewarded ? AdFormat.Rewarded : AdFormat.Interstitial;
            }
        }
    }
}
