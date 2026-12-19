using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum MissionRepeatPolicy { None, RepeatAfterClaim }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Mission Definition")]
    public class MissionDefinition : ScriptableObject
    {
        public string id;
        public string titleKey;
        public string descriptionKey;
        public float target = 1f;
        public Reward reward;
        public List<Reward> rewards = new List<Reward>();
        public MissionType missionType = MissionType.Permanent;
        public MissionRepeatPolicy repeatPolicy = MissionRepeatPolicy.None;
        public int repeatCooldownSeconds;
        public string startUtc;
        public string endUtc;
        public List<ObjectiveDefinition> objectives = new List<ObjectiveDefinition>();
        public List<string> prerequisites = new List<string>();
        public bool autoActivate = true;
        public int sortOrder;

        public bool HasObjectives { get { return objectives != null && objectives.Count > 0; } }
        public bool IsRepeatable { get { return repeatPolicy == MissionRepeatPolicy.RepeatAfterClaim; } }
    }
}
