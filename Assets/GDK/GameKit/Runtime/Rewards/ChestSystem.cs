using System;

namespace Ghomash.GameKit
{
    public sealed class ChestSystem : RewardServiceBase
    {
        public event Action<Reward> Opened;

        public Reward[] Open(ChestDefinition definition)
        {
            return Open(definition, Guid.NewGuid().ToString("N"));
        }

        public Reward[] Open(ChestDefinition definition, string claimId)
        {
            if (definition == null || definition.rolls <= 0 || string.IsNullOrEmpty(claimId)) return new Reward[0];
            string baseId = "chest:" + (string.IsNullOrEmpty(definition.id) ? "default" : definition.id) + ":" + claimId;
            RewardGrantService grants = GetService<RewardGrantService>();

            Reward[] rewards = new Reward[definition.rolls];
            bool[] already = new bool[definition.rolls];
            bool anyPending = false;
            for (int i = 0; i < rewards.Length; i++)
            {
                WeightedReward selected = Pick(definition.rewards);
                rewards[i] = selected == null ? null : selected.reward;
                if (rewards[i] == null) continue;
                already[i] = grants != null && grants.IsGranted(baseId + ":" + i);
                if (!already[i]) anyPending = true;
            }
            if (grants != null && !anyPending) return new Reward[0];

            bool[] granted = new bool[rewards.Length];
            if (grants != null)
            {
                int count = grants.Grant(baseId, rewards);
                if (count == 0) return new Reward[0];
                for (int i = 0; i < rewards.Length; i++)
                {
                    if (rewards[i] == null || already[i]) continue;
                    granted[i] = true;
                }
                if (Opened != null)
                {
                    for (int i = 0; i < rewards.Length; i++)
                        if (granted[i]) Opened(rewards[i]);
                }
                return rewards;
            }

            for (int i = 0; i < rewards.Length; i++)
            {
                if (rewards[i] == null) continue;
                rewards[i] = GrantReward(baseId + ":" + i, rewards[i]);
                if (rewards[i] != null && Opened != null) Opened(rewards[i]);
            }
            return rewards;
        }
    }
}
