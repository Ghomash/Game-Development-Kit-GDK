using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feature Flag Set")]
    public sealed class FeatureFlagSet : ScriptableObject
    {
        public List<FeatureFlag> flags = new List<FeatureFlag>();
    }
}
