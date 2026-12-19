using System;

namespace Ghomash.GameKit
{
    public sealed class WheelSystem : RewardServiceBase
    {
        public event Action<Reward> Spun;

        public Reward Spin(WheelDefinition definition)
        {
            return Spin(definition, Guid.NewGuid().ToString("N"));
        }

        public Reward Spin(WheelDefinition definition, string claimId)
        {
            if (definition == null || string.IsNullOrEmpty(claimId)) return null;
            string baseId = "wheel:" + (string.IsNullOrEmpty(definition.id) ? "default" : definition.id) + ":" + claimId;
            RewardGrantService grants = GetService<RewardGrantService>();
            if (grants != null && grants.IsGranted(baseId)) return null;
            WeightedReward selected = Pick(definition.rewards);
            if (selected == null) return null;
            Reward reward = GrantReward(baseId, selected.reward);
            if (reward != null && Spun != null) Spun(reward);
            return reward;
        }
    }
}
