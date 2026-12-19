using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Wheel Definition")]
    public class WheelDefinition : ScriptableObject
    {
        public string id;
        public List<WeightedReward> rewards = new List<WeightedReward>();
        public int freeSpinsPerDay = 1;
    }
}
