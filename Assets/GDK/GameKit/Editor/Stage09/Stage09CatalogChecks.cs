#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class Stage09CatalogChecks
    {
        public static void ValidationAndPreview(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_validation"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                MissionCatalog catalog = StageCheckUtil.Asset<MissionCatalog>(Stage09Util.StageData + "/MissionCatalog.asset");
                h.Check("mission catalog asset exists and loads", catalog != null);
                if (catalog == null) return;
                h.Check("authored catalog has three missions and one achievement",
                    catalog.missions != null && catalog.missions.Count == 3 && catalog.achievements != null && catalog.achievements.Count == 1);
                List<ValidationIssue> catalogIssues = ProgressionDefinitionValidator.Validate(catalog.missions, catalog.achievements);
                h.Check("authored catalog passes validation", catalogIssues.Count == 0, catalogIssues.Count > 0 ? catalogIssues[0].ToString() : null);
                h.Check("editor validation wrapper accepts authored catalog", GameKitProgressionPreview.Validate(catalog).Count == 0);

                string preview = GameKitProgressionPreview.BuildPreview(catalog);
                h.Check("editor preview lists mission and achievement ids",
                    preview.Contains("stage9.daily_match") && preview.Contains("stage9.chain_level") &&
                    preview.Contains("stage9.limited_event") && preview.Contains("stage9.first_steps"));
                h.Check("editor preview shows objectives, rewards and tiers",
                    preview.Contains("Objective 'pairs'") && preview.Contains("Currency coin x50") &&
                    preview.Contains("ReachLevel") && preview.Contains("Tier 0 at 2"));
                h.Check("editor preview reports missing catalog", GameKitProgressionPreview.BuildPreview(null).Contains("missing"));
                h.Check("editor preview reports invalid definitions", GameKitProgressionPreview.Validate(null).Count == 1);

                MissionDefinition dupA = defs.Mission(m => { m.id = "dup"; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition dupB = defs.Mission(m => { m.id = "dup"; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition badSchedule = defs.Mission(m =>
                {
                    m.id = "bad_schedule"; m.missionType = MissionType.LimitedTime; m.startUtc = "not-a-date"; m.endUtc = "2026-01-01T00:00:00Z";
                    m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) };
                });
                MissionDefinition badWindow = defs.Mission(m =>
                {
                    m.id = "bad_window"; m.missionType = MissionType.LimitedTime; m.startUtc = "2026-02-01T00:00:00Z"; m.endUtc = "2026-01-01T00:00:00Z";
                    m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) };
                });
                MissionDefinition noReward = defs.Mission(m => { m.id = "no_reward"; m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition nullReward = defs.Mission(m => { m.id = "null_reward"; m.rewards = new List<Reward> { null }; m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition ambiguous = defs.Mission(m => { m.id = "ambiguous"; m.reward = Stage09Util.Coin(1); m.rewards = new List<Reward> { Stage09Util.Coin(2) }; m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition emptyObjectives = defs.Mission(m => { m.id = "empty_objectives"; m.reward = Stage09Util.Coin(1); });
                MissionDefinition badObjective = defs.Mission(m =>
                {
                    m.id = "bad_objective"; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "", type = ObjectiveType.Event, eventId = "", target = 0 } };
                });
                MissionDefinition invalidAggregation = defs.Mission(m =>
                {
                    m.id = "bad_aggregation"; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.Event, eventId = "e", target = 1, aggregation = (ObjectiveAggregation)99 } };
                });
                MissionDefinition invalidType = defs.Mission(m =>
                {
                    m.id = "bad_type"; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = (ObjectiveType)99, target = 1 } };
                });
                MissionDefinition cycleA = defs.Mission(m => { m.id = "cycle_a"; m.prerequisites = new List<string> { "cycle_b" }; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition cycleB = defs.Mission(m => { m.id = "cycle_b"; m.prerequisites = new List<string> { "cycle_a" }; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition unknownPrerequisite = defs.Mission(m => { m.id = "unknown_pre"; m.prerequisites = new List<string> { "ghost" }; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                MissionDefinition selfMissionObjective = defs.Mission(m => { m.id = "self_mission"; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.CompleteMission, missionId = "self_mission", target = 1 } }; });
                MissionDefinition unknownMissionObjective = defs.Mission(m => { m.id = "unknown_mission"; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.CompleteMission, missionId = "ghost", target = 1 } }; });
                MissionDefinition badCooldown = defs.Mission(m => { m.id = "bad_cooldown"; m.repeatCooldownSeconds = -1; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });

                AchievementDefinition achDupA = defs.Achievement(a => { a.id = "ach_dup"; a.reward = Stage09Util.Coin(1); a.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                AchievementDefinition achDupB = defs.Achievement(a => { a.id = "ach_dup"; a.reward = Stage09Util.Coin(1); a.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) }; });
                AchievementDefinition achNoObjectives = defs.Achievement(a => { a.id = "ach_no_obj"; a.reward = Stage09Util.Coin(1); a.hasLegacyUnlock = false; });
                AchievementDefinition achBadTiers = defs.Achievement(a =>
                {
                    a.id = "ach_bad_tiers"; a.reward = Stage09Util.Coin(1); a.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "e", 1) };
                    a.tiers = new List<AchievementTier> { new AchievementTier { threshold = 5, reward = Stage09Util.Coin(1) }, new AchievementTier { threshold = 5, reward = Stage09Util.Coin(1) } };
                });
                AchievementDefinition achTierWithoutObjectives = defs.Achievement(a =>
                {
                    a.id = "ach_tier_legacy"; a.hasLegacyUnlock = true; a.reward = Stage09Util.Coin(1);
                    a.tiers = new List<AchievementTier> { new AchievementTier { threshold = 1, reward = Stage09Util.Coin(1) } };
                });

                MissionDefinition[] badMissions = new[]
                {
                    dupA, dupB, badSchedule, badWindow, noReward, nullReward, ambiguous, emptyObjectives, badObjective,
                    invalidAggregation, invalidType, cycleA, cycleB, unknownPrerequisite, selfMissionObjective,
                    unknownMissionObjective, badCooldown
                };
                AchievementDefinition[] badAchievements = new[] { achDupA, achDupB, achNoObjectives, achBadTiers, achTierWithoutObjectives };
                List<ValidationIssue> issues = ProgressionDefinitionValidator.Validate(badMissions, badAchievements);
                h.Check("validator detects duplicate ids", ContainsCode(issues, "duplicate_id"));
                h.Check("validator detects invalid schedule and impossible window", ContainsCode(issues, "invalid_start") && ContainsCode(issues, "invalid_window"));
                h.Check("validator detects missing, null and ambiguous rewards", ContainsCode(issues, "missing_reward") && ContainsCode(issues, "null_reward") && ContainsCode(issues, "ambiguous_reward_config"));
                h.Check("validator detects empty objective set", ContainsCode(issues, "missing_objectives"));
                h.Check("validator detects bad objective ids, targets and event ids", ContainsCode(issues, "invalid_objective_id") && ContainsCode(issues, "invalid_objective_target") && ContainsCode(issues, "missing_event"));
                h.Check("validator detects unknown objective type and aggregation", ContainsCode(issues, "invalid_objective_type") && ContainsCode(issues, "invalid_aggregation"));
                h.Check("validator detects circular mission prerequisites", ContainsCode(issues, "prerequisite_cycle"));
                h.Check("validator detects unknown prerequisite and cooldown", ContainsCode(issues, "unknown_prerequisite") && ContainsCode(issues, "invalid_cooldown"));
                h.Check("validator detects self and unknown CompleteMission references", ContainsCode(issues, "self_objective_mission") && ContainsCode(issues, "unknown_objective_mission"));
                h.Check("validator detects duplicate achievement tiers and tiers without objectives", ContainsCode(issues, "duplicate_tier") && ContainsCode(issues, "tier_without_objectives"));
            }
        }

        public static void AuthoredCatalogIntegration(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_authored_catalog"))
            {
                StageCheckHarness h = env.h;
                MissionCatalog catalog = StageCheckUtil.Asset<MissionCatalog>(Stage09Util.StageData + "/MissionCatalog.asset");
                if (catalog == null) { h.Check("authored catalog available for integration", false); return; }
                FakeGameClock missionClock = new FakeGameClock(Stage09Util.BaseUtc);
                FakeGameClock achievementClock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(missionClock);
                env.achievements.SetClock(achievementClock);
                env.missions.SetCatalog(catalog);
                env.achievements.SetCatalog(catalog);
                List<GameplayEvent> bus = new List<GameplayEvent>();
                env.h.runtime.Events.Subscribe<GameplayEvent>(e => bus.Add(e));

                MissionDefinition daily = catalog.missions.Find(m => m.id == "stage9.daily_match");
                MissionDefinition chain = catalog.missions.Find(m => m.id == "stage9.chain_level");
                MissionDefinition limited = catalog.missions.Find(m => m.id == "stage9.limited_event");
                AchievementDefinition achievement = catalog.achievements.Find(a => a.id == "stage9.first_steps");
                h.Check("authored definitions resolve by stable ids", daily != null && chain != null && limited != null && achievement != null);
                if (daily == null || chain == null || limited == null || achievement == null) return;

                h.Check("daily mission starts active, chained mission starts locked, limited is active in window",
                    env.missions.GetState(daily.id) == MissionStateKind.Active &&
                    env.missions.GetState(chain.id) == MissionStateKind.Locked &&
                    env.missions.GetState(limited.id) == MissionStateKind.Active);

                env.h.runtime.Events.Publish(new GameplayEvent("match.pair", 1, "authored-1"));
                env.h.runtime.Events.Publish(new GameplayEvent("match.pair", 1, "authored-1"));
                h.Check("event bus feeds mission and achievement once per unique id",
                    env.missions.GetProgress(daily.id).objectives[0].value == 1 &&
                    env.achievements.GetProgress(achievement.id).objectives[0].value == 1 &&
                    !env.achievements.IsUnlocked(achievement.id));

                env.h.runtime.Events.Publish(new GameplayEvent("match.pair", 2, "authored-2"));
                h.Check("authored daily mission completes on summed event target",
                    env.missions.IsComplete(daily.id) && env.missions.GetState(daily.id) == MissionStateKind.Completed);
                h.Check("authored achievement tracks progress below target",
                    !env.achievements.IsUnlocked(achievement.id) && env.achievements.GetProgress(achievement.id).tierIndex == 1);
                h.Check("one mission completion event published", CountBus(bus, GameplayEvents.MissionCompleted, null) == 1);

                long beforeDaily = env.currency.Get("coin");
                h.Check("daily mission claim grants currency through RewardGrantService", env.missions.Claim(daily.id) && env.currency.Get("coin") == beforeDaily + 50);
                h.Check("daily mission completion plus progression unlock is available", env.progression.Level == 1 && !env.progression.IsUnlocked("stage8.mission_demo"));
                env.progression.AddXp(100);
                h.Check("Stage 8 level unlock grants its authored reward", env.progression.Level == 2 && env.progression.IsUnlocked("stage8.level2_bonus") && env.currency.Get("coin") == beforeDaily + 75);
                h.Check("ReachLevel objective completes chained mission after daily prerequisite",
                    env.missions.IsComplete(chain.id) && env.missions.GetState(chain.id) == MissionStateKind.Completed);
                long xpBeforeClaim = env.progression.TotalXp;
                h.Check("chain mission claim grants XP through existing XpSystem/ProgressionSystem", env.missions.Claim(chain.id) && env.progression.TotalXp == xpBeforeClaim + 20);
                h.Check("Stage 8 mission unlock evaluates on claimed mission", env.progression.IsUnlocked("stage8.mission_demo"));
                h.Check("two mission completion events published after chain completion", CountBus(bus, GameplayEvents.MissionCompleted, null) == 2);

                long beforeAchievementClaim = env.currency.Get("coin");
                env.h.runtime.Events.Publish(new GameplayEvent("match.pair", 2, "authored-3"));
                h.Check("achievement unlocks once at target without granting reward when configured",
                    env.achievements.IsUnlocked(achievement.id) && !env.achievements.GetProgress(achievement.id).claimed &&
                    env.currency.Get("coin") == beforeAchievementClaim);
                h.Check("achievement unlock timestamp uses injected clock",
                    env.achievements.GetProgress(achievement.id).unlockedUtcTicks == achievementClock.UtcNowTicks);
                h.Check("achievement unlock event published once", CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + achievement.id) == 1);
                h.Check("achievement explicit claim grants base plus reached tier rewards",
                    env.achievements.Claim(achievement.id) && env.currency.Get("coin") == beforeAchievementClaim + 30 + 10 + 25);
                h.Check("second achievement claim rejected without duplicate reward",
                    !env.achievements.Claim(achievement.id) && env.currency.Get("coin") == beforeAchievementClaim + 65);
                env.h.runtime.Events.Publish(new GameplayEvent("match.pair", 1, "authored-4"));
                env.achievements.EvaluateAll();
                h.Check("achievement remains one-shot after extra events", CountBus(bus, GameplayEvents.AchievementUnlocked, "achievement-unlock:" + achievement.id) == 1);

                missionClock.SetUtc(new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc));
                env.h.runtime.Events.Publish(new GameplayEvent("boss.kill", 1, "boss-late"));
                h.Check("limited mission expires after window and ignores later events",
                    env.missions.GetState(limited.id) == MissionStateKind.Expired && !env.missions.IsComplete(limited.id) && !env.missions.Claim(limited.id));
            }
        }

        public static void ObjectiveAndAggregationChecks(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_objectives"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(clock);
                List<GameplayEvent> bus = new List<GameplayEvent>();
                env.h.runtime.Events.Subscribe<GameplayEvent>(e => bus.Add(e));

                MissionDefinition sum = defs.Mission(m => { m.id = "m.sum"; m.target = 5; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "sum.e", 5) }; });
                MissionDefinition max = defs.Mission(m => { m.id = "m.max"; m.target = 5; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "max.e", 5, ObjectiveAggregation.Max) }; });
                MissionDefinition latest = defs.Mission(m => { m.id = "m.latest"; m.target = 5; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "latest.e", 5, ObjectiveAggregation.SetLatest) }; });
                MissionDefinition reach = defs.Mission(m => { m.id = "m.reach"; m.target = 2; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.ReachLevel, requiredLevel = 2, target = 2 } }; });
                MissionDefinition unlock = defs.Mission(m => { m.id = "m.unlock"; m.target = 1; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.UnlockContent, unlockId = "stage8.level2_bonus", target = 1 } }; });
                MissionDefinition own = defs.Mission(m => { m.id = "m.item"; m.target = 3; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.OwnItem, itemId = "gem", target = 3 } }; });
                MissionDefinition first = defs.Mission(m => { m.id = "m.a"; m.target = 1; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "a.e", 1) }; });
                MissionDefinition second = defs.Mission(m => { m.id = "m.b"; m.target = 1; m.reward = Stage09Util.Coin(1); m.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "o", type = ObjectiveType.CompleteMission, missionId = "m.a", target = 1 } }; });
                MissionDefinition combo = defs.Mission(m =>
                {
                    m.id = "m.combo"; m.target = 2; m.reward = Stage09Util.Coin(1);
                    m.objectives = new List<ObjectiveDefinition>
                    {
                        Stage09Util.EventObjective("event", "combo.e", 2),
                        new ObjectiveDefinition { id = "item", type = ObjectiveType.OwnItem, itemId = "combo_item", target = 2 }
                    };
                });
                env.missions.SetDefinitions(new[] { sum, max, latest, reach, unlock, own, first, second, combo });
                List<MissionStateKind> sumStates = new List<MissionStateKind>();
                env.missions.StateChanged += (definition, state) => { if (definition != null && definition.id == "m.sum") sumStates.Add(state); };

                env.missions.ReportEvent(new GameplayEvent("sum.e", 2, "sum-1"));
                h.Check("Sum aggregation adds event amount and enters InProgress", ObjectiveValue(env.missions, "m.sum") == 2 && env.missions.GetState("m.sum") == MissionStateKind.InProgress);
                h.Check("incomplete mission cannot be claimed", !env.missions.Claim("m.sum") && env.currency.Get("coin") == 0 && !string.IsNullOrEmpty(env.missions.LastClaimError));
                env.missions.ReportEvent(new GameplayEvent("sum.e", 5, "sum-1"));
                h.Check("duplicate event id is ignored", ObjectiveValue(env.missions, "m.sum") == 2);
                env.missions.ReportEvent(new GameplayEvent("sum.e", 2, "sum-2"));
                env.missions.ReportEvent(new GameplayEvent("sum.e", 1, "sum-3"));
                h.Check("Sum aggregation completes exactly at target", ObjectiveValue(env.missions, "m.sum") == 5 && env.missions.IsComplete("m.sum") && env.missions.GetState("m.sum") == MissionStateKind.Completed);
                h.Check("mission state transition events follow Active/InProgress/Completed", sumStates.Count == 2 && sumStates[0] == MissionStateKind.InProgress && sumStates[1] == MissionStateKind.Completed);

                env.missions.ReportEvent(new GameplayEvent("max.e", 2, "max-1"));
                env.missions.ReportEvent(new GameplayEvent("max.e", 4, "max-2"));
                env.missions.ReportEvent(new GameplayEvent("max.e", 3, "max-3"));
                h.Check("Max aggregation keeps highest incoming amount", ObjectiveValue(env.missions, "m.max") == 4 && !env.missions.IsComplete("m.max"));
                env.missions.ReportEvent(new GameplayEvent("max.e", 5, "max-4"));
                h.Check("Max aggregation completes at target", ObjectiveValue(env.missions, "m.max") == 5 && env.missions.IsComplete("m.max"));

                env.missions.ReportEvent(new GameplayEvent("latest.e", 4, "latest-1"));
                env.missions.ReportEvent(new GameplayEvent("latest.e", 2, "latest-2"));
                h.Check("SetLatest aggregation replaces progress with latest amount", ObjectiveValue(env.missions, "m.latest") == 2 && !env.missions.IsComplete("m.latest"));
                env.missions.ReportEvent(new GameplayEvent("latest.e", 5, "latest-3"));
                h.Check("SetLatest aggregation completes at target", ObjectiveValue(env.missions, "m.latest") == 5 && env.missions.IsComplete("m.latest"));

                h.Check("ReachLevel and UnlockContent are not complete before progression state",
                    !env.missions.IsComplete("m.reach") && !env.missions.IsComplete("m.unlock") && env.progression.Level == 1);
                env.progression.AddXp(100);
                h.Check("ReachLevel objective reads Stage 8 progression level", env.missions.IsComplete("m.reach") && ObjectiveValue(env.missions, "m.reach") == 2);
                h.Check("UnlockContent objective completes from progression unlock event", env.missions.IsComplete("m.unlock") && env.progression.IsUnlocked("stage8.level2_bonus"));

                env.inventory.Add("gem", 2);
                h.Check("OwnItem objective tracks inventory amount", ObjectiveValue(env.missions, "m.item") == 2 && !env.missions.IsComplete("m.item"));
                env.inventory.Add("gem", 1);
                h.Check("OwnItem objective completes when inventory reaches target", ObjectiveValue(env.missions, "m.item") == 3 && env.missions.IsComplete("m.item"));

                env.missions.ReportEvent(new GameplayEvent("combo.e", 2, "combo-1"));
                h.Check("composable mission stays incomplete until every objective completes", !env.missions.IsComplete("m.combo") && ObjectiveValue(env.missions, "m.combo") == 2);
                env.inventory.Add("combo_item", 2);
                h.Check("composable mission completes when parallel objectives both complete", env.missions.IsComplete("m.combo") && ObjectiveValue(env.missions, "m.combo") == 4);

                env.missions.ReportEvent(new GameplayEvent("a.e", 1, "a-1"));
                h.Check("CompleteMission objective completes dependent mission", env.missions.IsComplete("m.a") && env.missions.IsComplete("m.b"));
                env.missions.ReportEvent(new GameplayEvent("a.e", 1, "a-2"));
                env.missions.EvaluateAll();
                h.Check("completion event for mission is one-shot per cycle",
                    CountBus(bus, GameplayEvents.MissionCompleted, "mission-complete:m.a:0") == 1 &&
                    CountBus(bus, GameplayEvents.MissionCompleted, "mission-complete:m.b:0") == 1);
            }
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

        public static bool ContainsCode(List<ValidationIssue> issues, string code)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i].code == code) return true;
            return false;
        }

        public static int CountBus(List<GameplayEvent> bus, string eventId, string uniqueId)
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
