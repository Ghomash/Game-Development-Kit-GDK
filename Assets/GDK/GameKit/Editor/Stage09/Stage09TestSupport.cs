#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class Stage09Util
    {
        public const string Data = "Assets/GameKit/Project/Data";
        public const string StageData = "Assets/GameKit/Project/Data/Stages8_14";
        public static readonly DateTime BaseUtc = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);

        public static Reward Coin(long amount) { return StageCheckUtil.Coin(amount); }
        public static Reward Item(string id, long amount) { return new Reward { type = RewardType.Item, id = id, amount = amount }; }
        public static Reward Xp(long amount) { return new Reward { type = RewardType.Xp, id = "xp", amount = amount }; }

        public static ObjectiveDefinition EventObjective(string id, string eventId, long target, ObjectiveAggregation aggregation = ObjectiveAggregation.Sum)
        {
            return new ObjectiveDefinition { id = id, type = ObjectiveType.Event, eventId = eventId, target = target, aggregation = aggregation };
        }
    }

    /// <summary>Owns synchronous ScriptableObject test definitions and destroys them on dispose.</summary>
    internal sealed class Stage09Defs : IDisposable
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        public MissionDefinition Mission(Action<MissionDefinition> configure = null)
        {
            MissionDefinition definition = ScriptableObject.CreateInstance<MissionDefinition>();
            created.Add(definition);
            definition.id = "mission";
            definition.target = 1f;
            definition.autoActivate = true;
            if (configure != null) configure(definition);
            return definition;
        }

        public AchievementDefinition Achievement(Action<AchievementDefinition> configure = null)
        {
            AchievementDefinition definition = ScriptableObject.CreateInstance<AchievementDefinition>();
            created.Add(definition);
            definition.id = "achievement";
            definition.hasLegacyUnlock = false;
            if (configure != null) configure(definition);
            return definition;
        }

        public void Dispose()
        {
            for (int i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) UnityEngine.Object.DestroyImmediate(created[i]);
            created.Clear();
        }
    }

    /// <summary>Isolated Stage 09 runtime service graph. Counts are merged into the shared report on dispose.</summary>
    internal sealed class Stage09Env : IDisposable
    {
        public readonly StageCheckHarness h;
        public readonly SaveSystem save;
        public readonly CurrencySystem currency;
        public readonly InventorySystem inventory;
        public readonly RewardGrantService grants;
        public readonly ProgressionSystem progression;
        public readonly XpSystem xp;
        public readonly AchievementSystem achievements;
        public readonly MissionSystem missions;
        private readonly StageCheckHarness report;
        private readonly bool ownsSaveSlot;
        private readonly int slot;

        public Stage09Env(StageCheckHarness report, string name, bool withSave = false, int slot = 7910)
        {
            this.report = report;
            this.slot = slot;
            ownsSaveSlot = withSave;
            h = new StageCheckHarness("stage09", name);
            if (withSave)
            {
                save = h.Add<SaveSystem>();
                save.SetActiveSlot(slot);
                save.DeleteSlot(slot);
            }
            currency = h.Add<CurrencySystem>();
            inventory = h.Add<InventorySystem>();
            grants = h.Add<RewardGrantService>();
            progression = h.Add<ProgressionSystem>();
            ProgressionConfig config = StageCheckUtil.Asset<ProgressionConfig>(Stage09Util.Data + "/ProgressionConfig.asset");
            progression.SetConfig(config);
            xp = h.Add<XpSystem>();
            achievements = h.Add<AchievementSystem>();
            missions = h.Add<MissionSystem>();
        }

        public void Dispose()
        {
            RewardGrantService.TestFailDuringGrant = null;
            SaveSystem.TestFailBeforeWrite = null;
            if (ownsSaveSlot && save != null)
            {
                try { save.DeleteSlot(slot); } catch { }
            }
            h.Dispose();
            report.Passed += h.Passed;
            report.Failed += h.Failed;
            report.Failures.AddRange(h.Failures);
            report.Notes.AddRange(h.Notes);
        }
    }
}
#endif
