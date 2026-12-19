using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/LiveOps Schedule")]
    public sealed class LiveOpsScheduleDefinition : ScriptableObject
    {
        public List<LiveOpsEventDefinition> events = new List<LiveOpsEventDefinition>();
    }
}
