using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Achievement Definition")]
    public class AchievementDefinition : ScriptableObject
    {
        public string id;
        public string titleKey;
        public string descriptionKey;
        public Reward reward;
        public List<Reward> rewards = new List<Reward>();
        public List<ObjectiveDefinition> objectives = new List<ObjectiveDefinition>();
        public List<AchievementTier> tiers = new List<AchievementTier>();
        public bool grantRewardOnUnlock;
        /// <summary>Legacy definitions without objectives can still be unlocked directly by gameplay scripts.</summary>
        public bool hasLegacyUnlock = true;

        public bool HasObjectives { get { return objectives != null && objectives.Count > 0; } }
    }
}
