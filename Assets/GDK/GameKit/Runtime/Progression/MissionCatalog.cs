using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Mission Catalog")]
    public sealed class MissionCatalog : ScriptableObject
    {
        public List<MissionDefinition> missions = new List<MissionDefinition>();
        public List<AchievementDefinition> achievements = new List<AchievementDefinition>();
    }
}
