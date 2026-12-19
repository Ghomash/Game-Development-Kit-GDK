using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public sealed class ProgressionLevelDefinition
    {
        public int level = 1;
        public long totalXpRequired;
    }

    public enum UnlockType { Level, Milestone, Mission, Purchase, Condition }

    [Serializable]
    public sealed class UnlockDefinition
    {
        public string id;
        public UnlockType type;
        public string displayNameKey;
        public int requiredLevel = 1;
        public long requiredTotalXp;
        public int requiredStars;
        public string milestoneId;
        public string missionId;
        public string productId;
        public List<string> prerequisites = new List<string>();
        [SerializeReference] public Reward reward;
    }

    /// <summary>
    /// Authored progression balance: cumulative XP thresholds, star completion XP and unlock definitions.
    /// Runtime code never contains level thresholds or XP rewards of its own.
    /// </summary>
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Progression Config")]
    public sealed class ProgressionConfig : ScriptableObject
    {
        public List<ProgressionLevelDefinition> levels = new List<ProgressionLevelDefinition>();
        public List<UnlockDefinition> unlocks = new List<UnlockDefinition>();
        public List<long> starCompletionXp = new List<long>();

        /// <summary>
        /// Returns the authored XP for a star result. An empty list awards none; results above the
        /// authored range use the last authored entry.
        /// </summary>
        public long GetStarCompletionXp(int stars)
        {
            if (starCompletionXp == null || starCompletionXp.Count == 0) return 0L;
            int index = stars < 0 ? 0 : Math.Min(stars, starCompletionXp.Count - 1);
            return Math.Max(0L, starCompletionXp[index]);
        }
    }

    /// <summary>Pure runtime validation shared by the Editor validator, runtime init and checks.</summary>
    public static class ProgressionConfigValidator
    {
        public static List<string> Validate(ProgressionConfig config)
        {
            var errors = new List<string>();
            if (config == null)
            {
                errors.Add("Progression config is missing.");
                return errors;
            }

            int maxLevel = 0;
            bool levelsValid = true;
            if (config.levels == null || config.levels.Count == 0)
            {
                errors.Add("Progression config needs at least one level threshold.");
                levelsValid = false;
            }
            else
            {
                long previousThreshold = 0;
                for (int i = 0; i < config.levels.Count; i++)
                {
                    ProgressionLevelDefinition entry = config.levels[i];
                    if (entry == null)
                    {
                        errors.Add("Level threshold entry " + i + " is null.");
                        levelsValid = false;
                        continue;
                    }
                    if (entry.level != i + 1)
                    {
                        errors.Add("Level thresholds must be contiguous starting at level 1; entry " + i + " has level " + entry.level + ".");
                        levelsValid = false;
                    }
                    if (i == 0 && entry.totalXpRequired != 0L)
                    {
                        errors.Add("The first level threshold must require 0 total XP.");
                        levelsValid = false;
                    }
                    if (i == 0 && entry.totalXpRequired < 0L)
                    {
                        errors.Add("Level 1 total XP cannot be negative.");
                        levelsValid = false;
                    }
                    if (i > 0 && entry.totalXpRequired <= previousThreshold)
                    {
                        errors.Add("Level " + (i + 1) + " total XP must be greater than the previous threshold.");
                        levelsValid = false;
                    }
                    previousThreshold = entry.totalXpRequired;
                    if (entry.level > maxLevel) maxLevel = entry.level;
                }
            }

            if (config.starCompletionXp != null)
            {
                for (int i = 0; i < config.starCompletionXp.Count; i++)
                {
                    if (config.starCompletionXp[i] < 0L)
                        errors.Add("Star completion XP entry " + i + " cannot be negative.");
                }
            }

            var ids = new Dictionary<string, UnlockDefinition>(StringComparer.Ordinal);
            if (config.unlocks != null)
            {
                for (int i = 0; i < config.unlocks.Count; i++)
                {
                    UnlockDefinition unlock = config.unlocks[i];
                    if (unlock == null)
                    {
                        errors.Add("Unlock definition " + i + " is null.");
                        continue;
                    }
                    string id = unlock.id ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, id.Trim(), StringComparison.Ordinal))
                    {
                        errors.Add("Unlock definition " + i + " needs a non-empty stable id without surrounding whitespace.");
                        continue;
                    }
                    if (ids.ContainsKey(id))
                    {
                        errors.Add("Duplicate unlock id: " + id + ".");
                        continue;
                    }
                    ids.Add(id, unlock);
                }

                for (int i = 0; i < config.unlocks.Count; i++)
                {
                    UnlockDefinition unlock = config.unlocks[i];
                    if (unlock == null || string.IsNullOrEmpty(unlock.id)) continue;
                    ValidateUnlockFields(unlock, errors, maxLevel, levelsValid);
                }

                ValidatePrerequisites(config.unlocks, ids, errors);
                ValidateCycles(config.unlocks, ids, errors);
            }
            return errors;
        }

        private static void ValidateUnlockFields(UnlockDefinition unlock, List<string> errors, int maxLevel, bool levelsValid)
        {
            string prefix = "Unlock '" + unlock.id + "': ";
            if (!Enum.IsDefined(typeof(UnlockType), unlock.type))
            {
                errors.Add(prefix + "unknown unlock type.");
                return;
            }

            if (unlock.type == UnlockType.Level || unlock.type == UnlockType.Condition)
            {
                if (unlock.requiredLevel < 1)
                    errors.Add(prefix + "requiredLevel must be at least 1.");
                if (levelsValid && unlock.requiredLevel > maxLevel)
                    errors.Add(prefix + "requiredLevel " + unlock.requiredLevel + " is above max level " + maxLevel + ".");
            }
            if (unlock.type == UnlockType.Condition)
            {
                if (unlock.requiredTotalXp < 0L)
                    errors.Add(prefix + "requiredTotalXp cannot be negative.");
                if (unlock.requiredStars < 0)
                    errors.Add(prefix + "requiredStars cannot be negative.");
            }
            if (unlock.type == UnlockType.Milestone && string.IsNullOrWhiteSpace(unlock.milestoneId))
                errors.Add(prefix + "milestoneId is required.");
            if (unlock.type == UnlockType.Mission && string.IsNullOrWhiteSpace(unlock.missionId))
                errors.Add(prefix + "missionId is required.");
            if (unlock.type == UnlockType.Purchase && string.IsNullOrWhiteSpace(unlock.productId))
                errors.Add(prefix + "productId is required.");

            if (unlock.prerequisites != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < unlock.prerequisites.Count; i++)
                {
                    string prerequisite = unlock.prerequisites[i];
                    if (string.IsNullOrWhiteSpace(prerequisite))
                    {
                        errors.Add(prefix + "contains an empty prerequisite.");
                        continue;
                    }
                    if (string.Equals(prerequisite, unlock.id, StringComparison.Ordinal))
                    {
                        errors.Add(prefix + "cannot depend on itself.");
                        continue;
                    }
                    if (!seen.Add(prerequisite))
                        errors.Add(prefix + "lists prerequisite '" + prerequisite + "' more than once.");
                }
            }

            if (unlock.reward != null)
            {
                if (!Enum.IsDefined(typeof(RewardType), unlock.reward.type))
                    errors.Add(prefix + "reward type is unknown.");
                if (unlock.reward.amount <= 0L)
                    errors.Add(prefix + "reward amount must be positive.");
                if (unlock.reward.type == RewardType.Currency && string.IsNullOrWhiteSpace(unlock.reward.id))
                    errors.Add(prefix + "currency reward needs an id.");
                if (unlock.reward.type == RewardType.Item && string.IsNullOrWhiteSpace(unlock.reward.id))
                    errors.Add(prefix + "item reward needs an id.");
                if (unlock.reward.type == RewardType.Item && unlock.reward.amount > int.MaxValue)
                    errors.Add(prefix + "item reward amount exceeds the inventory limit.");
            }
        }

        private static void ValidatePrerequisites(List<UnlockDefinition> unlocks, Dictionary<string, UnlockDefinition> ids, List<string> errors)
        {
            for (int i = 0; i < unlocks.Count; i++)
            {
                UnlockDefinition unlock = unlocks[i];
                if (unlock == null || string.IsNullOrEmpty(unlock.id) || unlock.prerequisites == null) continue;
                for (int j = 0; j < unlock.prerequisites.Count; j++)
                {
                    string prerequisite = unlock.prerequisites[j];
                    if (string.IsNullOrWhiteSpace(prerequisite) || string.Equals(prerequisite, unlock.id, StringComparison.Ordinal)) continue;
                    if (!ids.ContainsKey(prerequisite))
                        errors.Add("Unlock '" + unlock.id + "' references an unknown prerequisite '" + prerequisite + "'.");
                }
            }
        }

        private static void ValidateCycles(List<UnlockDefinition> unlocks, Dictionary<string, UnlockDefinition> ids, List<string> errors)
        {
            // 0 = unvisited, 1 = visiting, 2 = done
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids.Keys) Visit(id, ids, state, reported, errors);
        }

        private static void Visit(string id, Dictionary<string, UnlockDefinition> ids, Dictionary<string, int> state, HashSet<string> reported, List<string> errors)
        {
            int current;
            if (state.TryGetValue(id, out current) && current != 0) return;
            state[id] = 1;
            UnlockDefinition unlock;
            if (ids.TryGetValue(id, out unlock) && unlock != null && unlock.prerequisites != null)
            {
                for (int i = 0; i < unlock.prerequisites.Count; i++)
                {
                    string prerequisite = unlock.prerequisites[i];
                    if (string.IsNullOrWhiteSpace(prerequisite) || !ids.ContainsKey(prerequisite)) continue;
                    int prerequisiteState;
                    state.TryGetValue(prerequisite, out prerequisiteState);
                    if (prerequisiteState == 1)
                    {
                        if (reported.Add(id + "->" + prerequisite))
                            errors.Add("Unlock dependency cycle involves '" + id + "' and '" + prerequisite + "'.");
                    }
                    else if (prerequisiteState == 0)
                    {
                        Visit(prerequisite, ids, state, reported, errors);
                    }
                }
            }
            state[id] = 2;
        }
    }
}
