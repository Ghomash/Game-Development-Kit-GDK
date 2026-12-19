using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public abstract class RewardServiceBase : GameKitServiceBehaviour
    {
        protected Reward GrantReward(string transactionId, Reward reward)
        {
            if (reward == null) return null;
            RewardGrantService grantService = GetService<RewardGrantService>();
            if (grantService != null)
            {
                return grantService.Grant(transactionId, reward) ? reward : null;
            }
            CurrencySystem currency = GetService<CurrencySystem>();
            InventorySystem inventory = GetService<InventorySystem>();
            switch (reward.type)
            {
                case RewardType.Currency:
                    if (currency == null) return null;
                    currency.Add(reward.id, reward.amount);
                    break;
                case RewardType.Item:
                    if (inventory == null || reward.amount > int.MaxValue || !inventory.TryAdd(reward.id, (int)reward.amount)) return null;
                    break;
                case RewardType.Xp: XpSystem xp = GetService<XpSystem>(); if (xp == null) return null; xp.AddXp((int)reward.amount); break;
                case RewardType.Energy: EnergySystem energy = GetService<EnergySystem>(); if (energy == null) return null; energy.Add((int)reward.amount); break;
            }
            return reward;
        }

        protected WeightedReward Pick(List<WeightedReward> rewards)
        {
            if (rewards == null || rewards.Count == 0) return null;
            float total = 0f;
            for (int i = 0; i < rewards.Count; i++) total += Mathf.Max(0.01f, rewards[i].weight);
            float value = UnityEngine.Random.value * total;
            for (int i = 0; i < rewards.Count; i++)
            {
                value -= Mathf.Max(0.01f, rewards[i].weight);
                if (value <= 0f) return rewards[i];
            }
            return rewards[rewards.Count - 1];
        }
    }
}
