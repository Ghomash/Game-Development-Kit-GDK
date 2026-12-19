using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Chest Definition")]
    public class ChestDefinition : ScriptableObject
    {
        public string id;
        public List<WeightedReward> rewards = new List<WeightedReward>();
        public int rolls = 1;
    }
}
