#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class Stage09AchievementChecks
    {
        private sealed class Counters
        {
            public readonly Dictionary<string, int> unlocked = new Dictionary<string, int>();
            public readonly Dictionary<string, int> claimed = new Dictionary<string, int>();
            public void OnUnlocked(AchievementDefinition definition) { Increment(unlocked, definition == null ? string.Empty : definition.id); }
            public void OnClaimed(AchievementDefinition definition, bool success) { if (success) Increment(claimed, definition == null ? string.Empty : definition.id); }
            private static void Increment(Dictionary<string, int> map, string id) { int value; map.TryGetValue(id, out value); map[id] = value + 1; }
            public static int Get(Dictionary<string, int> map, string id) { int value; return map.TryGetValue(id, out value) ? value : 0; }
        }

        public static void AchievementChecks(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_achievements", true, 7911))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.achievements.SetClock(clock);
                List<GameplayEvent> bus = new List<GameplayEvent>();
                env.h.runtime.Events.Subscribe<GameplayEvent>(e => bus.Add(e));
                Counters counters = new Counters();
                env.achievements.Unlocked += counters.OnUnlocked;
                env.achievements.Claimed += counters.OnClaimed;

                AchievementDefinition a = defs.Achievement(d =>
                {
                    d.id = "ach.event"; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(30);
                    d.tiers = new List<AchievementTier>
                    {
                        new AchievementTier { threshold = 2, reward = Stage09Util.Coin(10) },
                        new AchievementTier { threshold = 5, reward = Stage09Util.Coin(25) }
                    };
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "ach.pair", 5) };
                });
                AchievementDefinition b = defs.Achievement(d =>
                {
                    d.id = "ach.grant"; d.grantRewardOnUnlock = true; d.reward = Stage09Util.Coin(5);
                    d.tiers = new List<AchievementTier>
                    {
                        new AchievementTier { threshold = 1, reward = Stage09Util.Coin(3) },
                        new AchievementTier { threshold = 2, reward = Stage09Util.Coin(4) }
                    };
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "b.e", 2) };
                });
                AchievementDefinition c = defs.Achievement(d =>
                {
                    d.id = "ach.c"; d.grantRewardOnUnlock = true; d.reward = Stage09Util.Coin(20);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "c.e", 1) };
                });
                AchievementDefinition dSave = defs.Achievement(d =>
                {
                    d.id = "ach.d"; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(15);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "d.e", 1) };
                });
                AchievementDefinition e = defs.Achievement(d =>
                {
                    d.id = "ach.e"; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(40);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e.e", 1) };
                });
                AchievementDefinition f = defs.Achievement(d =>
                {
                    d.id = "ach.f"; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(25);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "f.e", 1) };
                });
                AchievementDefinition g = defs.Achievement(d =>
                {
                    d.id = "ach.g"; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(5);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "g.e", 1) };
                });
                AchievementDefinition legacy = defs.Achievement(d =>
                {
                    d.id = "ach.legacy"; d.hasLegacyUnlock = true; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(5);
                });
                env.achievements.SetDefinitions(new[] { a, b, c, dSave, e, f, g, legacy });

                env.achievements.ReportEvent(new GameplayEvent("ach.pair", 2, "a-1"));
                AchievementProgress ap = env.achievements.GetProgress(a.id);
                h.Check("achievement tracks summed event progress below target", !env.achievements.IsUnlocked(a.id) && ap.objectives[0].value == 2 && ap.tierIndex == 1);
                h.Check("tier progress does not unlock or grant reward early", env.currency.Get("coin") == 0 && Counters.Get(counters.unlocked, a.id) == 0);
                env.achievements.ReportEvent(new GameplayEvent("ach.pair", 3, "a-2"));
                h.Check("achievement unlocks once at objective target", env.achievements.IsUnlocked(a.id) && Counters.Get(counters.unlocked, a.id) == 1);
                h.Check("achievement unlock persists injected timestamp", ap.unlocked && ap.unlockedUtcTicks == clock.UtcNowTicks && ap.tierIndex == 2);
                h.Check("achievement unlock does not grant reward when configured", env.currency.Get("coin") == 0 && !ap.claimed);
                h.Check("achievement unlock bus event published once", CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + a.id) == 1);
                env.achievements.ReportEvent(new GameplayEvent("ach.pair", 2, "a-3"));
                env.achievements.EvaluateAll();
                h.Check("already unlocked achievement remains one-shot on extra events",
                    Counters.Get(counters.unlocked, a.id) == 1 && CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + a.id) == 1 && ap.objectives[0].value == 5);
                clock.AdvanceSeconds(120);
                long beforeClaimA = env.currency.Get("coin");
                h.Check("achievement explicit claim grants base and reached tier rewards", env.achievements.Claim(a.id) && env.currency.Get("coin") == beforeClaimA + 30 + 10 + 25);
                h.Check("achievement claim records timestamp and state", ap.claimed && ap.claimedUtcTicks == clock.UtcNowTicks && Counters.Get(counters.claimed, a.id) == 1);
                h.Check("second achievement claim is rejected without duplicate reward", !env.achievements.Claim(a.id) && env.currency.Get("coin") == beforeClaimA + 65 && Counters.Get(counters.claimed, a.id) == 1);

                env.achievements.ReportEvent(new GameplayEvent("b.e", 1, "b-1"));
                h.Check("grantRewardOnUnlock achievement waits for actual unlock", !env.achievements.IsUnlocked(b.id) && env.achievements.GetProgress(b.id).tierIndex == 1 && env.currency.Get("coin") == 65);
                env.achievements.ReportEvent(new GameplayEvent("b.e", 1, "b-2"));
                h.Check("grantRewardOnUnlock grants base and tier rewards once", env.achievements.IsUnlocked(b.id) && env.currency.Get("coin") == 65 + 5 + 3 + 4 && env.achievements.GetProgress(b.id).claimed);
                h.Check("grantRewardOnUnlock achievement cannot be claimed twice", !env.achievements.Claim(b.id) && env.currency.Get("coin") == 77);
                env.achievements.ReportEvent(new GameplayEvent("b.e", 1, "b-3"));
                h.Check("repeat events after grantRewardOnUnlock do not duplicate", env.currency.Get("coin") == 77 && Counters.Get(counters.unlocked, b.id) == 1);

                try
                {
                    RewardGrantService.TestFailDuringGrant = tx =>
                    {
                        if (tx != null && tx.StartsWith("achievement:ach.c", StringComparison.Ordinal))
                            throw new InvalidOperationException("injected unlock reward failure");
                    };
                    env.achievements.ReportEvent(new GameplayEvent("c.e", 1, "c-1"));
                    h.Check("unlock reward failure keeps achievement locked without publishing unlock",
                        !env.achievements.IsUnlocked(c.id) && !env.achievements.GetProgress(c.id).claimed &&
                        env.currency.Get("coin") == 77 && Counters.Get(counters.unlocked, c.id) == 0 &&
                        CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + c.id) == 0 &&
                        !string.IsNullOrEmpty(env.achievements.LastRewardError));
                }
                finally { RewardGrantService.TestFailDuringGrant = null; }
                env.achievements.ReportEvent(new GameplayEvent("c.e", 1, "c-2"));
                h.Check("unlock recovers after reward failure and grants once",
                    env.achievements.IsUnlocked(c.id) && env.currency.Get("coin") == 97 &&
                    Counters.Get(counters.unlocked, c.id) == 1 &&
                    CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + c.id) == 1);

                try
                {
                    SaveSystem.TestFailBeforeWrite = slot => { throw new InvalidOperationException("injected achievement unlock save failure"); };
                    env.achievements.ReportEvent(new GameplayEvent("d.e", 1, "d-1"));
                    h.Check("achievement unlock save failure rolls back unlocked state and events",
                        !env.achievements.IsUnlocked(dSave.id) && env.achievements.GetProgress(dSave.id).objectives[0].value == 1 &&
                        Counters.Get(counters.unlocked, dSave.id) == 0 &&
                        CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + dSave.id) == 0 &&
                        !string.IsNullOrEmpty(env.achievements.LastRewardError));
                }
                finally { SaveSystem.TestFailBeforeWrite = null; }
                env.achievements.ReportEvent(new GameplayEvent("d.e", 1, "d-2"));
                h.Check("achievement unlock recovers after save failure",
                    env.achievements.IsUnlocked(dSave.id) && Counters.Get(counters.unlocked, dSave.id) == 1 &&
                    env.achievements.GetProgress(dSave.id).unlockedUtcTicks == clock.UtcNowTicks);

                env.achievements.ReportEvent(new GameplayEvent("e.e", 1, "e-1"));
                try
                {
                    RewardGrantService.TestFailDuringGrant = tx =>
                    {
                        if (tx != null && tx.StartsWith("achievement:ach.e", StringComparison.Ordinal))
                            throw new InvalidOperationException("injected claim reward failure");
                    };
                    h.Check("achievement claim failure preserves claimability and reports error",
                        !env.achievements.Claim(e.id) && env.achievements.IsUnlocked(e.id) && !env.achievements.GetProgress(e.id).claimed &&
                        env.currency.Get("coin") == 97 && !string.IsNullOrEmpty(env.achievements.LastClaimError));
                }
                finally { RewardGrantService.TestFailDuringGrant = null; }
                h.Check("achievement claim recovers after reward failure without duplicate",
                    env.achievements.Claim(e.id) && env.currency.Get("coin") == 137 &&
                    env.achievements.GetProgress(e.id).claimed && !env.achievements.Claim(e.id) && env.currency.Get("coin") == 137);

                env.achievements.ReportEvent(new GameplayEvent("f.e", 1, "f-1"));
                try
                {
                    int calls = 0;
                    SaveSystem.TestFailBeforeWrite = slot =>
                    {
                        calls++;
                        if (calls == 2) throw new InvalidOperationException("injected achievement claim save failure");
                    };
                    h.Check("achievement claim save failure after reward grant keeps claim uncommitted",
                        !env.achievements.Claim(f.id) && !env.achievements.GetProgress(f.id).claimed &&
                        env.currency.Get("coin") == 137 + 25 && env.grants.IsGranted("achievement:ach.f") &&
                        !string.IsNullOrEmpty(env.achievements.LastClaimError));
                }
                finally { SaveSystem.TestFailBeforeWrite = null; }
                h.Check("achievement claim retry after save failure grants no duplicate reward",
                    env.achievements.Claim(f.id) && env.currency.Get("coin") == 162 &&
                    env.achievements.GetProgress(f.id).claimed && !env.achievements.Claim(f.id) && env.currency.Get("coin") == 162);

                h.Check("criteria-driven achievement rejects direct Unlock", !env.achievements.Unlock(g.id) && !env.achievements.IsUnlocked(g.id) && !string.IsNullOrEmpty(env.achievements.LastRewardError));
                env.achievements.ReportEvent(new GameplayEvent("g.e", 1, "g-1"));
                h.Check("criteria-driven achievement unlocks via objective", env.achievements.IsUnlocked(g.id));
                long beforeLegacy = env.currency.Get("coin");
                h.Check("legacy direct Unlock works for objective-less legacy definition", env.achievements.Unlock(legacy.id) && env.achievements.IsUnlocked(legacy.id));
                h.Check("second legacy direct Unlock is idempotent", !env.achievements.Unlock(legacy.id) && env.currency.Get("coin") == beforeLegacy);
                h.Check("legacy direct unlock reward claimed explicitly once",
                    env.achievements.Claim(legacy.id) && env.currency.Get("coin") == beforeLegacy + 5 &&
                    Counters.Get(counters.unlocked, legacy.id) == 1 && !env.achievements.Claim(legacy.id));
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_achievement_queue"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.achievements.SetClock(clock);
                AchievementDefinition q = defs.Achievement(d =>
                {
                    d.id = "ach.queue"; d.hasLegacyUnlock = false; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(1);
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "q.e", 2) };
                });
                env.achievements.ReportEvent(new GameplayEvent("q.e", 1, "q-1"));
                h.Check("achievement events before definitions are queued", !env.achievements.IsUnlocked(q.id));
                env.achievements.SetDefinitions(new[] { q });
                h.Check("achievement pending events flush after definitions load",
                    env.achievements.GetProgress(q.id).objectives[0].value == 1 && !env.achievements.IsUnlocked(q.id));
            }
        }

        private static int CountBus(List<GameplayEvent> bus, string eventId, string uniqueId)
        {
            int count = 0;
            for (int i = 0; i < bus.Count; i++)
            {
                if (bus[i].eventId != eventId) continue;
                if (uniqueId != null && bus[i].uniqueId != uniqueId) continue;
                count++;
            }
            return count;
        }
    }
}
#endif
