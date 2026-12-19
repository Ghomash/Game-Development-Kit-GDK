using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum RewardType { Currency, Item, Xp, Energy }

    [Serializable]
    public class Reward
    {
        public RewardType type;
        public string id;
        public long amount = 1;
    }

    [Serializable]
    public class WeightedReward
    {
        public Reward reward;
        [Min(0.01f)] public float weight = 1f;
    }
}
