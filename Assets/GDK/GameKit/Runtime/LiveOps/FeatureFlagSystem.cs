using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class FeatureFlag
    {
        public string id;
        public bool enabled;
        public int rolloutPercent = 100;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feature Flag Set")]
    public sealed class FeatureFlagSet : ScriptableObject
    {
        public List<FeatureFlag> flags = new List<FeatureFlag>();
    }

    /// <summary>Deterministic feature flag evaluation with stable bucket assignment.</summary>
    public sealed class FeatureFlagSystem : GameKitServiceBehaviour
    {
        [SerializeField] private FeatureFlagSet definition;
        [SerializeField] private int rolloutSeed;
        private readonly Dictionary<string, bool> values = new Dictionary<string, bool>(StringComparer.Ordinal);

        public int RolloutSeed { get { return rolloutSeed; } }

        public void SetDefinition(FeatureFlagSet value)
        {
            definition = value;
            Recalculate();
        }

        public void SetRolloutSeed(int seed)
        {
            rolloutSeed = seed;
            Recalculate();
        }

        public void Recalculate()
        {
            values.Clear();
            if (definition == null || definition.flags == null) return;
            for (int i = 0; i < definition.flags.Count; i++)
            {
                FeatureFlag flag = definition.flags[i];
                if (flag == null || string.IsNullOrEmpty(flag.id)) continue;
                values[flag.id] = IsRolloutEnabled(flag, rolloutSeed);
            }
        }

        public static bool IsRolloutEnabled(FeatureFlag flag, int seed)
        {
            if (flag == null || !flag.enabled) return false;
            int percent = Mathf.Clamp(flag.rolloutPercent, 0, 100);
            if (percent >= 100) return true;
            if (percent <= 0) return false;
            return StableBucket(flag.id, seed) < percent;
        }

        public static int StableBucket(string id, int seed)
        {
            unchecked
            {
                uint hash = 2166136261u;
                string input = (id ?? string.Empty) + "|" + seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i < input.Length; i++)
                {
                    hash ^= input[i];
                    hash *= 16777619u;
                }
                return (int)(hash % 100u);
            }
        }

        public bool IsEnabled(string id, bool fallback = false)
        {
            bool value;
            return !string.IsNullOrEmpty(id) && values.TryGetValue(id, out value) ? value : fallback;
        }

        public IReadOnlyDictionary<string, bool> Snapshot() { return values; }
    }

    public static class FeatureFlagValidator
    {
        public static List<ValidationIssue> Validate(FeatureFlagSet set)
        {
            var issues = new List<ValidationIssue>();
            if (set == null) { issues.Add(new ValidationIssue { code = "missing_flags", message = "Feature flag set is missing." }); return issues; }
            if (set.flags == null) return issues;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < set.flags.Count; i++)
            {
                FeatureFlag flag = set.flags[i];
                if (flag == null) { issues.Add(new ValidationIssue { code = "null_flag", message = "Feature flag " + i + " is null.", assetId = set.name }); continue; }
                if (string.IsNullOrWhiteSpace(flag.id)) issues.Add(new ValidationIssue { code = "invalid_flag_id", message = "Feature flag " + i + " needs an id.", assetId = set.name });
                else if (!ids.Add(flag.id)) issues.Add(new ValidationIssue { code = "duplicate_flag_id", message = "Duplicate feature flag id '" + flag.id + "'.", assetId = flag.id });
                if (flag.rolloutPercent < 0 || flag.rolloutPercent > 100)
                    issues.Add(new ValidationIssue { code = "invalid_rollout", message = "Feature flag '" + flag.id + "' rolloutPercent must be between 0 and 100.", assetId = flag.id });
            }
            return issues;
        }
    }
}
