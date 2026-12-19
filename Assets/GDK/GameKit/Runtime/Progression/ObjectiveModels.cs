using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum ObjectiveType { Event, ReachLevel, UnlockContent, OwnItem, CompleteMission }
    public enum ObjectiveAggregation { Sum, Max, SetLatest }

    [Serializable]
    public class ObjectiveDefinition
    {
        public string id;
        public ObjectiveType type = ObjectiveType.Event;
        public string eventId;
        public long target = 1;
        public ObjectiveAggregation aggregation = ObjectiveAggregation.Sum;
        public string itemId;
        public string unlockId;
        public string missionId;
        public int requiredLevel = 1;
    }

    [Serializable]
    public class ObjectiveProgress
    {
        public string id;
        public long value;
        public bool completed;
    }

    /// <summary>Controlled gameplay event consumed by objectives. Publish through GameplayEvents or MissionSystem.ReportEvent.</summary>
    public struct GameplayEvent
    {
        public string eventId;
        public long amount;
        public string uniqueId;
        public string itemId;
        public string unlockId;
        public string missionId;
        public int level;

        public GameplayEvent(string eventId, long amount = 1L, string uniqueId = null)
        {
            this.eventId = eventId;
            this.amount = amount;
            this.uniqueId = uniqueId;
            itemId = null;
            unlockId = null;
            missionId = null;
            level = 0;
        }
    }

    public static class GameplayEvents
    {
        public const string XpGained = "xp.gained";
        public const string CurrencyChanged = "currency.changed";
        public const string ItemChanged = "item.changed";
        public const string LevelReached = "progression.level";
        public const string ContentUnlocked = "progression.unlocked";
        public const string MissionCompleted = "mission.completed";
        public const string AchievementUnlocked = "achievement.unlocked";

        public static void Publish(string eventId, long amount = 1L, string uniqueId = null)
        {
            Publish(new GameplayEvent(eventId, amount, uniqueId));
        }

        public static void Publish(GameplayEvent payload)
        {
            if (string.IsNullOrEmpty(payload.eventId)) return;
            if (!GameKitRuntime.HasInstance) return;
            GameKitRuntime.Instance.Events.Publish(payload);
        }
    }

    public enum MissionType { Permanent, Daily, Weekly, LimitedTime }
    public enum MissionStateKind { Locked, Active, InProgress, Completed, Claimed, Expired }

    [Serializable]
    public class MissionProgress
    {
        public string id;
        public float value;
        public bool claimed;
        public MissionStateKind state = MissionStateKind.Active;
        public List<ObjectiveProgress> objectives = new List<ObjectiveProgress>();
        public int cycle;
        public bool completed;
        public string periodKey;
        public long completedUtcTicks;
        public long claimedUtcTicks;
    }

    [Serializable]
    public class MissionState
    {
        public int schemaVersion = MissionSystem.CurrentSchemaVersion;
        public List<MissionProgress> missions = new List<MissionProgress>();
        public List<string> processedEventIds = new List<string>();
        public long lastSeenUtcTicks;
    }

    [Serializable]
    public class AchievementProgress
    {
        public string id;
        public List<ObjectiveProgress> objectives = new List<ObjectiveProgress>();
        public bool unlocked;
        public long unlockedUtcTicks;
        public bool claimed;
        public long claimedUtcTicks;
        public int tierIndex;
    }

    [Serializable]
    public class AchievementState
    {
        public int schemaVersion = AchievementSystem.CurrentSchemaVersion;
        public List<AchievementProgress> achievements = new List<AchievementProgress>();
        public List<string> unlocked = new List<string>();
        public List<string> processedEventIds = new List<string>();
    }

    [Serializable]
    public class AchievementTier
    {
        public long threshold = 1;
        public Reward reward;
    }

    public sealed class ValidationIssue
    {
        public string code;
        public string message;
        public string assetId;
        public override string ToString() { return code + ": " + message; }
    }

    /// <summary>Shared pure validation for mission and achievement definitions. Used by Editor validation and checks.</summary>
    public static class ProgressionDefinitionValidator
    {
        public static List<ValidationIssue> Validate(IEnumerable<MissionDefinition> missions, IEnumerable<AchievementDefinition> achievements)
        {
            var issues = new List<ValidationIssue>();
            var missionIds = new HashSet<string>(StringComparer.Ordinal);
            var missionMap = new Dictionary<string, MissionDefinition>(StringComparer.Ordinal);
            if (missions != null)
            {
                foreach (MissionDefinition definition in missions)
                {
                    if (definition == null) { Add(issues, "null_definition", "Mission list contains a null entry.", null); continue; }
                    string prefix = "Mission '" + (definition.id ?? "<missing>") + "': ";
                    if (!ValidId(definition.id, prefix, issues, definition.id)) continue;
                    if (!missionIds.Add(definition.id)) { Add(issues, "duplicate_id", prefix + "duplicate mission id.", definition.id); continue; }
                    missionMap[definition.id] = definition;
                    ValidateSchedule(definition, prefix, issues);
                    ValidateObjectives(definition.objectives, prefix, issues, true);
                    ValidateRewardSet(definition.reward, definition.rewards, prefix, issues);
                    if (definition.target <= 0f) Add(issues, "invalid_target", prefix + "target must be positive.", definition.id);
                    if (definition.missionType == MissionType.LimitedTime && string.IsNullOrWhiteSpace(definition.startUtc)) Add(issues, "missing_start", prefix + "limited-time mission needs startUtc.", definition.id);
                    if (definition.missionType == MissionType.LimitedTime && string.IsNullOrWhiteSpace(definition.endUtc)) Add(issues, "missing_end", prefix + "limited-time mission needs endUtc.", definition.id);
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    if (definition.prerequisites != null)
                    {
                        for (int i = 0; i < definition.prerequisites.Count; i++)
                        {
                            string pre = definition.prerequisites[i];
                            if (string.IsNullOrWhiteSpace(pre)) { Add(issues, "empty_prerequisite", prefix + "contains an empty prerequisite.", definition.id); continue; }
                            if (pre == definition.id) { Add(issues, "self_prerequisite", prefix + "cannot depend on itself.", definition.id); continue; }
                            if (!seen.Add(pre)) { Add(issues, "duplicate_prerequisite", prefix + "lists prerequisite '" + pre + "' more than once.", definition.id); }
                        }
                    }
                }
                foreach (MissionDefinition definition in missions)
                {
                    if (definition == null || string.IsNullOrEmpty(definition.id) || definition.prerequisites == null) continue;
                    for (int i = 0; i < definition.prerequisites.Count; i++)
                    {
                        string pre = definition.prerequisites[i];
                        if (!string.IsNullOrWhiteSpace(pre) && pre != definition.id && !missionIds.Contains(pre))
                            Add(issues, "unknown_prerequisite", "Mission '" + definition.id + "': unknown prerequisite '" + pre + "'.", definition.id);
                    }
                    if (definition.objectives != null)
                    {
                        for (int i = 0; i < definition.objectives.Count; i++)
                        {
                            ObjectiveDefinition objective = definition.objectives[i];
                            if (objective == null || objective.type != ObjectiveType.CompleteMission) continue;
                            if (string.IsNullOrWhiteSpace(objective.missionId)) continue;
                            if (objective.missionId == definition.id)
                                Add(issues, "self_objective_mission", "Mission '" + definition.id + "': objective cannot require its own completion.", definition.id);
                            else if (!missionIds.Contains(objective.missionId))
                                Add(issues, "unknown_objective_mission", "Mission '" + definition.id + "': objective references unknown mission '" + objective.missionId + "'.", definition.id);
                        }
                    }
                }
                DetectMissionCycles(missionMap, issues);
            }

            var achievementIds = new HashSet<string>(StringComparer.Ordinal);
            if (achievements != null)
            {
                foreach (AchievementDefinition definition in achievements)
                {
                    if (definition == null) { Add(issues, "null_definition", "Achievement list contains a null entry.", null); continue; }
                    string prefix = "Achievement '" + (definition.id ?? "<missing>") + "': ";
                    if (!ValidId(definition.id, prefix, issues, definition.id)) continue;
                    if (!achievementIds.Add(definition.id)) { Add(issues, "duplicate_id", prefix + "duplicate achievement id.", definition.id); continue; }
                    ValidateObjectives(definition.objectives, prefix, issues, false);
                    if (!definition.HasObjectives && !definition.hasLegacyUnlock)
                        Add(issues, "missing_objectives", prefix + "criteria-driven achievement needs at least one objective.", definition.id);
                    ValidateRewardSet(definition.reward, definition.rewards, prefix, issues);
                    if (definition.tiers != null)
                    {
                        long previous = 0L;
                        var thresholds = new HashSet<long>();
                        for (int i = 0; i < definition.tiers.Count; i++)
                        {
                            AchievementTier tier = definition.tiers[i];
                            if (tier == null) { Add(issues, "null_tier", prefix + "tier " + i + " is null.", definition.id); continue; }
                            if (tier.threshold <= 0L) Add(issues, "invalid_tier", prefix + "tier " + i + " threshold must be positive.", definition.id);
                            if (!thresholds.Add(tier.threshold)) Add(issues, "duplicate_tier", prefix + "duplicate tier threshold " + tier.threshold + ".", definition.id);
                            if (tier.threshold < previous) Add(issues, "unsorted_tier", prefix + "tiers must be ordered by threshold.", definition.id);
                            previous = tier.threshold;
                            ValidateReward(tier.reward, prefix + "tier " + i + ": ", issues);
                        }
                    }
                    if (!definition.HasObjectives && definition.tiers != null && definition.tiers.Count > 0)
                        Add(issues, "tier_without_objectives", prefix + "tiers need at least one objective.", definition.id);
                }
            }
            return issues;
        }

        private static bool ValidId(string id, string prefix, List<ValidationIssue> issues, string assetId)
        {
            if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, id.Trim(), StringComparison.Ordinal))
            {
                Add(issues, "invalid_id", prefix + "needs a non-empty stable id without surrounding whitespace.", assetId);
                return false;
            }
            return true;
        }

        private static void ValidateSchedule(MissionDefinition definition, string prefix, List<ValidationIssue> issues)
        {
            if (!Enum.IsDefined(typeof(MissionType), definition.missionType)) Add(issues, "invalid_schedule_type", prefix + "mission type is unknown.", definition.id);
            if (!Enum.IsDefined(typeof(MissionRepeatPolicy), definition.repeatPolicy)) Add(issues, "invalid_repeat_policy", prefix + "repeat policy is unknown.", definition.id);
            long startTicks, endTicks;
            bool hasStart = GameClockFormat.TryParseUtc(definition.startUtc, out startTicks);
            bool hasEnd = GameClockFormat.TryParseUtc(definition.endUtc, out endTicks);
            if (!string.IsNullOrWhiteSpace(definition.startUtc) && !hasStart) Add(issues, "invalid_start", prefix + "startUtc is not a valid UTC timestamp.", definition.id);
            if (!string.IsNullOrWhiteSpace(definition.endUtc) && !hasEnd) Add(issues, "invalid_end", prefix + "endUtc is not a valid UTC timestamp.", definition.id);
            if (hasStart && hasEnd && endTicks <= startTicks)
                Add(issues, "invalid_window", prefix + "endUtc must be after startUtc.", definition.id);
            if (definition.repeatCooldownSeconds < 0) Add(issues, "invalid_cooldown", prefix + "repeat cooldown cannot be negative.", definition.id);
        }

        private static void ValidateObjectives(List<ObjectiveDefinition> objectives, string prefix, List<ValidationIssue> issues, bool requireAtLeastOne)
        {
            if (requireAtLeastOne && (objectives == null || objectives.Count == 0)) Add(issues, "missing_objectives", prefix + "needs at least one objective.", null);
            if (objectives == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < objectives.Count; i++)
            {
                ObjectiveDefinition objective = objectives[i];
                if (objective == null) { Add(issues, "null_objective", prefix + "objective " + i + " is null.", null); continue; }
                if (string.IsNullOrWhiteSpace(objective.id) || !ids.Add(objective.id))
                    Add(issues, "invalid_objective_id", prefix + "objective " + i + " needs a unique non-empty id.", null);
                if (objective.target <= 0L) Add(issues, "invalid_objective_target", prefix + "objective '" + objective.id + "' target must be positive.", null);
                if (!Enum.IsDefined(typeof(ObjectiveType), objective.type)) { Add(issues, "invalid_objective_type", prefix + "objective '" + objective.id + "' has an unknown type.", null); continue; }
                if (!Enum.IsDefined(typeof(ObjectiveAggregation), objective.aggregation)) Add(issues, "invalid_aggregation", prefix + "objective '" + objective.id + "' has an unknown aggregation.", null);
                switch (objective.type)
                {
                    case ObjectiveType.Event:
                        if (string.IsNullOrWhiteSpace(objective.eventId)) Add(issues, "missing_event", prefix + "event objective '" + objective.id + "' needs eventId.", null);
                        break;
                    case ObjectiveType.ReachLevel:
                        if (objective.requiredLevel < 1) Add(issues, "invalid_level", prefix + "level objective '" + objective.id + "' needs requiredLevel >= 1.", null);
                        break;
                    case ObjectiveType.UnlockContent:
                        if (string.IsNullOrWhiteSpace(objective.unlockId)) Add(issues, "missing_unlock", prefix + "unlock objective '" + objective.id + "' needs unlockId.", null);
                        break;
                    case ObjectiveType.OwnItem:
                        if (string.IsNullOrWhiteSpace(objective.itemId)) Add(issues, "missing_item", prefix + "item objective '" + objective.id + "' needs itemId.", null);
                        break;
                    case ObjectiveType.CompleteMission:
                        if (string.IsNullOrWhiteSpace(objective.missionId)) Add(issues, "missing_mission", prefix + "mission objective '" + objective.id + "' needs missionId.", null);
                        break;
                }
            }
        }

        private static void ValidateRewardSet(Reward reward, List<Reward> rewards, string prefix, List<ValidationIssue> issues)
        {
            bool hasAny = false;
            int listCount = 0;
            if (reward != null)
            {
                hasAny = true;
                ValidateReward(reward, prefix, issues);
            }
            if (rewards != null)
            {
                for (int i = 0; i < rewards.Count; i++)
                {
                    Reward entry = rewards[i];
                    if (entry == null)
                    {
                        Add(issues, "null_reward", prefix + "reward[" + i + "] is null.", null);
                        continue;
                    }
                    listCount++;
                    hasAny = true;
                    ValidateReward(entry, prefix + "reward[" + i + "]: ", issues);
                }
            }
            if (reward != null && listCount > 0)
                Add(issues, "ambiguous_reward_config", prefix + "both reward and rewards are configured; rewards list takes precedence.", null);
            if (!hasAny)
                Add(issues, "missing_reward", prefix + "needs at least one reward.", null);
        }

        private static void ValidateReward(Reward reward, string prefix, List<ValidationIssue> issues)
        {
            if (reward == null) return;
            if (!Enum.IsDefined(typeof(RewardType), reward.type)) Add(issues, "invalid_reward", prefix + "reward type is unknown.", null);
            if (reward.amount <= 0L) Add(issues, "invalid_reward", prefix + "reward amount must be positive.", null);
            if ((reward.type == RewardType.Currency || reward.type == RewardType.Item) && string.IsNullOrWhiteSpace(reward.id))
                Add(issues, "invalid_reward", prefix + "reward needs an id.", null);
            if (reward.type == RewardType.Item && reward.amount > int.MaxValue)
                Add(issues, "invalid_reward", prefix + "item reward exceeds integer amount.", null);
        }

        private static void DetectMissionCycles(Dictionary<string, MissionDefinition> map, List<ValidationIssue> issues)
        {
            var marks = new Dictionary<string, int>(StringComparer.Ordinal);
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in map.Keys) VisitMission(id, map, marks, reported, issues);
        }

        private static void VisitMission(string id, Dictionary<string, MissionDefinition> map, Dictionary<string, int> marks,
            HashSet<string> reported, List<ValidationIssue> issues)
        {
            int state;
            if (marks.TryGetValue(id, out state) && state != 0) return;
            marks[id] = 1;
            MissionDefinition definition;
            if (map.TryGetValue(id, out definition) && definition != null && definition.prerequisites != null)
            {
                for (int i = 0; i < definition.prerequisites.Count; i++)
                {
                    string pre = definition.prerequisites[i];
                    if (string.IsNullOrWhiteSpace(pre) || !map.ContainsKey(pre)) continue;
                    int preState;
                    marks.TryGetValue(pre, out preState);
                    if (preState == 1)
                    {
                        string key = id + "->" + pre;
                        if (reported.Add(key)) Add(issues, "prerequisite_cycle", "Mission prerequisite cycle involves '" + id + "' and '" + pre + "'.", id);
                    }
                    else if (preState == 0) VisitMission(pre, map, marks, reported, issues);
                }
            }
            marks[id] = 2;
        }

        private static void Add(List<ValidationIssue> issues, string code, string message, string assetId)
        {
            issues.Add(new ValidationIssue { code = code, message = message, assetId = assetId });
        }
    }
}
