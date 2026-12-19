#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class Stage09ActivationChecks
    {
        public static void ActivationAndStates(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_activation"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(clock);
                string startIso = Stage09Util.BaseUtc.AddHours(-1).ToString("O");
                string endIso = Stage09Util.BaseUtc.AddHours(1).ToString("O");
                MissionDefinition prereq = defs.Mission(m => { m.id = "p"; m.reward = Stage09Util.Coin(5); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "pre.e", 1) }; });
                MissionDefinition gated = defs.Mission(m =>
                {
                    m.id = "g"; m.prerequisites = new List<string> { "p" }; m.reward = Stage09Util.Coin(5);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "gate.e", 2) };
                });
                MissionDefinition explicitMission = defs.Mission(m =>
                {
                    m.id = "x"; m.autoActivate = false; m.reward = Stage09Util.Coin(5);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "x.e", 1) };
                });
                MissionDefinition explicitLimited = defs.Mission(m =>
                {
                    m.id = "xl"; m.autoActivate = false; m.missionType = MissionType.LimitedTime; m.startUtc = startIso; m.endUtc = endIso;
                    m.reward = Stage09Util.Coin(5); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "xl.e", 1) };
                });
                MissionDefinition expired = defs.Mission(m =>
                {
                    m.id = "l"; m.missionType = MissionType.LimitedTime; m.startUtc = "2026-01-01T00:00:00Z"; m.endUtc = "2026-03-01T00:00:00Z";
                    m.reward = Stage09Util.Coin(5); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "l.e", 1) };
                });
                MissionDefinition upcoming = defs.Mission(m =>
                {
                    m.id = "u"; m.missionType = MissionType.LimitedTime; m.startUtc = "2026-04-01T00:00:00Z"; m.endUtc = "2026-05-01T00:00:00Z";
                    m.reward = Stage09Util.Coin(5); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "u.e", 1) };
                });
                MissionDefinition repeat = defs.Mission(m =>
                {
                    m.id = "r"; m.repeatPolicy = MissionRepeatPolicy.RepeatAfterClaim; m.repeatCooldownSeconds = 60; m.reward = Stage09Util.Coin(7);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "r.e", 1) };
                });
                MissionDefinition repeatInstant = defs.Mission(m =>
                {
                    m.id = "r0"; m.repeatPolicy = MissionRepeatPolicy.RepeatAfterClaim; m.repeatCooldownSeconds = 0; m.reward = Stage09Util.Coin(2);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "r0.e", 1) };
                });
                env.missions.SetDefinitions(new[] { prereq, gated, explicitMission, explicitLimited, expired, upcoming, repeat, repeatInstant });

                h.Check("gated mission starts locked", env.missions.GetState("g") == MissionStateKind.Locked);
                h.Check("autoActivate=false mission waits for explicit activation", env.missions.GetState("x") == MissionStateKind.Locked);
                h.Check("autoActivate=false limited mission inside window still waits", env.missions.GetState("xl") == MissionStateKind.Locked);
                h.Check("expired limited mission starts expired", env.missions.GetState("l") == MissionStateKind.Expired);
                h.Check("future limited mission starts locked", env.missions.GetState("u") == MissionStateKind.Locked);

                env.missions.ReportEvent(new GameplayEvent("gate.e", 1, "gate-locked"));
                h.Check("locked mission ignores event progress", env.missions.GetState("g") == MissionStateKind.Locked && ObjectiveValue(env.missions, "g") == 0);
                env.missions.ReportEvent(new GameplayEvent("pre.e", 1, "pre-1"));
                h.Check("prerequisite completion activates gated mission", env.missions.IsComplete("p") && env.missions.GetState("g") == MissionStateKind.Active);
                env.missions.ReportEvent(new GameplayEvent("gate.e", 1, "gate-1"));
                env.missions.ReportEvent(new GameplayEvent("gate.e", 1, "gate-2"));
                h.Check("activated gated mission accumulates events and completes", env.missions.IsComplete("g") && env.missions.GetState("g") == MissionStateKind.Completed);

                env.missions.ReportEvent(new GameplayEvent("x.e", 1, "x-locked"));
                h.Check("explicit mission ignores events before Activate", env.missions.GetState("x") == MissionStateKind.Locked && ObjectiveValue(env.missions, "x") == 0);
                h.Check("Activate unknown id reports failure", !env.missions.Activate("missing") && !string.IsNullOrEmpty(env.missions.LastActivationError));
                h.Check("Activate transitions explicit mission to active", env.missions.Activate("x") && env.missions.GetState("x") == MissionStateKind.Active);
                h.Check("Activate on active mission is idempotent", env.missions.Activate("x"));
                env.missions.ReportEvent(new GameplayEvent("x.e", 1, "x-1"));
                h.Check("explicit mission progresses after activation", env.missions.IsComplete("x") && env.missions.GetState("x") == MissionStateKind.Completed);
                h.Check("Activate completed mission is rejected", !env.missions.Activate("x") && env.missions.LastActivationError.IndexOf("complete", StringComparison.OrdinalIgnoreCase) >= 0);

                env.missions.ReportEvent(new GameplayEvent("xl.e", 1, "xl-locked"));
                h.Check("explicit limited mission ignores events before Activate", env.missions.GetState("xl") == MissionStateKind.Locked && ObjectiveValue(env.missions, "xl") == 0);
                h.Check("explicit limited mission activates inside window", env.missions.Activate("xl") && env.missions.GetState("xl") == MissionStateKind.Active);
                env.missions.ReportEvent(new GameplayEvent("xl.e", 1, "xl-1"));
                h.Check("explicit limited mission completes after activation", env.missions.IsComplete("xl"));

                env.missions.ReportEvent(new GameplayEvent("l.e", 1, "l-late"));
                h.Check("expired mission rejects events and claim", env.missions.GetState("l") == MissionStateKind.Expired && ObjectiveValue(env.missions, "l") == 0 && !env.missions.Claim("l"));
                clock.SetUtc(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
                env.missions.EvaluateAll();
                h.Check("clock rollback does not revive expired mission", env.missions.GetState("l") == MissionStateKind.Expired);
                clock.SetUtc(new DateTime(2026, 4, 2, 0, 0, 0, DateTimeKind.Utc));
                env.missions.EvaluateAll();
                h.Check("future limited mission activates when window opens", env.missions.GetState("u") == MissionStateKind.Active);
                env.missions.ReportEvent(new GameplayEvent("u.e", 1, "u-1"));
                h.Check("window-limited mission completes inside window", env.missions.IsComplete("u"));

                env.missions.ReportEvent(new GameplayEvent("r.e", 1, "r-1"));
                h.Check("repeatable mission completes first cycle", env.missions.IsComplete("r") && env.missions.GetProgress("r").cycle == 0);
                long beforeRepeat = env.currency.Get("coin");
                h.Check("repeatable mission first claim grants reward and enters cooldown", env.missions.Claim("r") && env.currency.Get("coin") == beforeRepeat + 7 && env.missions.GetState("r") == MissionStateKind.Claimed);
                h.Check("second claim during cooldown is rejected without reward", !env.missions.Claim("r") && env.currency.Get("coin") == beforeRepeat + 7);
                clock.AdvanceSeconds(30);
                env.missions.EvaluateAll();
                h.Check("repeatable mission stays claimed before cooldown completes", env.missions.GetState("r") == MissionStateKind.Claimed && env.missions.GetProgress("r").cycle == 0);
                clock.AdvanceSeconds(30);
                env.missions.EvaluateAll();
                h.Check("repeatable mission resets to next cycle after cooldown", env.missions.GetState("r") == MissionStateKind.Active && env.missions.GetProgress("r").cycle == 1 && !env.missions.GetProgress("r").claimed && ObjectiveValue(env.missions, "r") == 0);
                env.missions.ReportEvent(new GameplayEvent("r.e", 1, "r-2"));
                h.Check("repeatable mission can complete and claim next cycle", env.missions.IsComplete("r") && env.missions.Claim("r") && env.currency.Get("coin") == beforeRepeat + 14 && env.missions.GetProgress("r").cycle == 1);

                env.missions.ReportEvent(new GameplayEvent("r0.e", 1, "r0-1"));
                long beforeInstant = env.currency.Get("coin");
                h.Check("zero-cooldown repeatable claim succeeds and immediately resets new cycle",
                    env.missions.Claim("r0") && env.currency.Get("coin") == beforeInstant + 2 &&
                    env.missions.GetProgress("r0").cycle == 1 && !env.missions.GetProgress("r0").claimed &&
                    env.missions.GetState("r0") == MissionStateKind.Active);
            }
        }

        public static void SchedulesAndUtc(StageCheckHarness report)
        {
            long minusTicks = 0L, plusTicks = 0L, fallA = 0L, fallB = 0L;
            bool parsed = GameClockFormat.TryParseUtc("2026-03-08T01:30:00-05:00", out minusTicks) &&
                          GameClockFormat.TryParseUtc("2026-03-08T01:30:00+05:00", out plusTicks) &&
                          GameClockFormat.TryParseUtc("2026-11-01T01:30:00-04:00", out fallA) &&
                          GameClockFormat.TryParseUtc("2026-11-01T01:30:00-05:00", out fallB);
            using (Stage09Env env = new Stage09Env(report, "stage09_schedule_parse"))
            {
                StageCheckHarness h = env.h;
                h.Check("ISO timestamps with offsets parse deterministically", parsed);
                h.Check("offset timestamps normalize to UTC ticks",
                    minusTicks == new DateTime(2026, 3, 8, 6, 30, 0, DateTimeKind.Utc).Ticks &&
                    plusTicks == new DateTime(2026, 3, 7, 20, 30, 0, DateTimeKind.Utc).Ticks);
                h.Check("UTC day keys ignore local timezone offsets",
                    GameClockFormat.DayKey(minusTicks) == "2026-03-08" && GameClockFormat.DayKey(plusTicks) == "2026-03-07");
                h.Check("ambiguous DST fall-back local times map to distinct UTC instants",
                    fallA == new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc).Ticks &&
                    fallB == new DateTime(2026, 11, 1, 6, 30, 0, DateTimeKind.Utc).Ticks);
                h.Check("DST fall-back instants remain same UTC day",
                    GameClockFormat.DayKey(fallA) == "2026-11-01" && GameClockFormat.DayKey(fallB) == "2026-11-01");
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_daily_dst"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(new DateTime(2026, 3, 8, 6, 30, 0, DateTimeKind.Utc));
                env.missions.SetClock(clock);
                MissionDefinition daily = defs.Mission(m =>
                {
                    m.id = "d"; m.missionType = MissionType.Daily; m.target = 2; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "d.e", 2) };
                });
                env.missions.SetDefinitions(new[] { daily });
                env.missions.ReportEvent(new GameplayEvent("d.e", 1, "d-1"));
                h.Check("daily mission initialized with UTC day period key",
                    env.missions.GetProgress("d").periodKey == "2026-03-08" && ObjectiveValue(env.missions, "d") == 1);
                clock.SetUtc(new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc));
                env.missions.EvaluateAll();
                h.Check("daily mission is not reset by local DST spring-forward boundary",
                    env.missions.GetProgress("d").periodKey == "2026-03-08" && ObjectiveValue(env.missions, "d") == 1 && env.missions.GetProgress("d").cycle == 0);
                clock.SetUtc(new DateTime(2026, 3, 8, 23, 59, 59, DateTimeKind.Utc));
                env.missions.EvaluateAll();
                h.Check("daily mission remains in same UTC day before midnight",
                    env.missions.GetProgress("d").periodKey == "2026-03-08" && ObjectiveValue(env.missions, "d") == 1);
                clock.AdvanceSeconds(1);
                env.missions.EvaluateAll();
                h.Check("daily mission resets exactly at UTC midnight",
                    env.missions.GetProgress("d").periodKey == "2026-03-09" && ObjectiveValue(env.missions, "d") == 0 &&
                    env.missions.GetProgress("d").cycle == 1 && env.missions.GetState("d") == MissionStateKind.Active);
                clock.SetUtc(new DateTime(2026, 3, 8, 12, 0, 0, DateTimeKind.Utc));
                env.missions.EvaluateAll();
                h.Check("clock moving backward is clamped and does not reset schedule again",
                    env.missions.GetProgress("d").periodKey == "2026-03-09" && env.missions.GetProgress("d").cycle == 1);
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_weekly"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(new DateTime(2026, 3, 15, 23, 59, 59, DateTimeKind.Utc));
                env.missions.SetClock(clock);
                MissionDefinition weekly = defs.Mission(m =>
                {
                    m.id = "w"; m.missionType = MissionType.Weekly; m.target = 3; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "w.e", 3) };
                });
                env.missions.SetDefinitions(new[] { weekly });
                string oldWeek = env.missions.GetProgress("w").periodKey;
                env.missions.ReportEvent(new GameplayEvent("w.e", 2, "w-1"));
                h.Check("weekly mission records ISO week key", oldWeek == "2026-W11" && ObjectiveValue(env.missions, "w") == 2, oldWeek);
                clock.AdvanceSeconds(1);
                env.missions.EvaluateAll();
                string newWeek = env.missions.GetProgress("w").periodKey;
                h.Check("weekly mission resets at Monday 00:00 UTC ISO week boundary",
                    oldWeek != newWeek && newWeek == "2026-W12" && env.missions.GetProgress("w").cycle == 1 &&
                    ObjectiveValue(env.missions, "w") == 0 && env.missions.GetState("w") == MissionStateKind.Active, newWeek);
                long localMonday;
                GameClockFormat.TryParseUtc("2026-03-16T02:00:00+05:00", out localMonday);
                h.Check("weekly key uses UTC, not local Monday offset",
                    GameClockFormat.IsoWeekKey(localMonday) == oldWeek);
                long dec31 = new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc).Ticks;
                long jan1 = new DateTime(2027, 1, 1, 1, 0, 0, DateTimeKind.Utc).Ticks;
                long jan4 = new DateTime(2027, 1, 4, 0, 0, 0, DateTimeKind.Utc).Ticks;
                h.Check("ISO week key handles ISO year boundary",
                    GameClockFormat.IsoWeekKey(dec31) == GameClockFormat.IsoWeekKey(jan1) &&
                    GameClockFormat.IsoWeekKey(jan1) != GameClockFormat.IsoWeekKey(jan4));
            }
        }

        public static void EventQueueAndReplay(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_event_queue"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(clock);
                MissionDefinition pre = defs.Mission(m =>
                {
                    m.id = "pre"; m.target = 4; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "pre.e", 4) };
                });
                env.missions.ReportEvent(new GameplayEvent("pre.e", 2, "pre-dup"));
                env.missions.ReportEvent(new GameplayEvent("pre.e", 2, "pre-dup"));
                h.Check("events before definitions loaded remain queued", ObjectiveValue(env.missions, "pre") == -1L);
                env.missions.SetDefinitions(new[] { pre });
                h.Check("pending events flush after definitions load with duplicate id ignored",
                    ObjectiveValue(env.missions, "pre") == 2 && env.missions.GetState("pre") == MissionStateKind.InProgress);
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_event_replay"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(clock);
                MissionDefinition dedup = defs.Mission(m =>
                {
                    m.id = "dedup"; m.target = 100; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "dedup.e", 100) };
                });
                MissionDefinition once = defs.Mission(m =>
                {
                    m.id = "once"; m.target = 1; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "once.e", 1) };
                });
                env.missions.SetDefinitions(new[] { dedup, once });
                List<GameplayEvent> bus = new List<GameplayEvent>();
                env.h.runtime.Events.Subscribe<GameplayEvent>(e => bus.Add(e));
                int onceCompleted = 0;
                env.missions.Completed += definition => { if (definition != null && definition.id == "once") onceCompleted++; };

                env.missions.ReportEvent(new GameplayEvent("dedup.e", 1, "old-id"));
                h.Check("initial unique event progresses objective", ObjectiveValue(env.missions, "dedup") == 1);
                for (int i = 0; i < 300; i++)
                    env.missions.ReportEvent(new GameplayEvent("noise", 1, "noise-" + i));
                env.missions.ReportEvent(new GameplayEvent("dedup.e", 5, "old-id"));
                h.Check("processed event ids are not evicted after more than 256 events",
                    ObjectiveValue(env.missions, "dedup") == 1);
                string json = env.missions.CaptureJson();
                h.Check("processed event ids are persisted in capture", json.Contains("noise-299") && json.Contains("old-id"));
                h.Check("captured mission save validates", env.missions.ValidateSavedJson(json, out _));

                env.missions.ReportEvent(new GameplayEvent("once.e", 1, "once-1"));
                h.Check("mission completion delegate and bus event fire once",
                    onceCompleted == 1 && CountBus(bus, GameplayEvents.MissionCompleted, "mission-complete:once:0") == 1);
                env.missions.ReportEvent(new GameplayEvent("once.e", 1, "once-2"));
                env.missions.EvaluateAll();
                h.Check("completed mission does not publish duplicate completion",
                    onceCompleted == 1 && CountBus(bus, GameplayEvents.MissionCompleted, "mission-complete:once:0") == 1);

                using (Stage09Env restarted = new Stage09Env(report, "stage09_event_replay_restart"))
                using (Stage09Defs restartDefs = new Stage09Defs())
                {
                    MissionDefinition rDedup = restartDefs.Mission(m =>
                    {
                        m.id = "dedup"; m.target = 100; m.reward = Stage09Util.Coin(1);
                        m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "dedup.e", 100) };
                    });
                    MissionDefinition rOnce = restartDefs.Mission(m =>
                    {
                        m.id = "once"; m.target = 1; m.reward = Stage09Util.Coin(1);
                        m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "once.e", 1) };
                    });
                    restarted.missions.SetDefinitions(new[] { rDedup, rOnce });
                    restarted.missions.RestoreJson(json);
                    restarted.missions.ReportEvent(new GameplayEvent("dedup.e", 5, "old-id"));
                    restarted.missions.ReportEvent(new GameplayEvent("noise", 1, "noise-299"));
                    restarted.h.Check("replayed event after restore is ignored",
                        ObjectiveValue(restarted.missions, "dedup") == 1);
                    restarted.h.Check("new unique event after restore still progresses",
                        RunEvent(restarted.missions, "dedup.e", 3, "fresh-id") &&
                        ObjectiveValue(restarted.missions, "dedup") == 4);
                }
            }
        }

        private static bool RunEvent(MissionSystem missions, string eventId, long amount, string uniqueId)
        {
            missions.ReportEvent(new GameplayEvent(eventId, amount, uniqueId));
            return true;
        }

        private static long ObjectiveValue(MissionSystem missions, string missionId)
        {
            MissionProgress progress = missions.GetProgress(missionId);
            if (progress == null) return -1L;
            long sum = 0L;
            if (progress.objectives != null)
                for (int i = 0; i < progress.objectives.Count; i++)
                    if (progress.objectives[i] != null) sum += progress.objectives[i].value;
            return sum;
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
