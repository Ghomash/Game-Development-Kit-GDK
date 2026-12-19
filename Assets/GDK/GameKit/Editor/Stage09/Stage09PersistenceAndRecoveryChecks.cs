#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class Stage09PersistenceAndRecoveryChecks
    {
        public static void PersistenceAndMigration(StageCheckHarness report)
        {
            string savedMissionJson;
            string savedAchievementJson;
            using (Stage09Defs defs = new Stage09Defs())
            {
                MissionDefinition persistMission = defs.Mission(m =>
                {
                    m.id = "persist.m"; m.target = 2; m.reward = Stage09Util.Coin(20);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "p.e", 2) };
                });
                AchievementDefinition persistAchievement = defs.Achievement(d =>
                {
                    d.id = "persist.a"; d.hasLegacyUnlock = false; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(30);
                    d.tiers = new List<AchievementTier> { new AchievementTier { threshold = 1, reward = Stage09Util.Coin(5) } };
                    d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "p.e", 2) };
                });

                using (Stage09Env env = new Stage09Env(report, "stage09_persistence", true, 7912))
                {
                    StageCheckHarness h = env.h;
                    FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                    env.missions.SetClock(clock);
                    env.achievements.SetClock(clock);
                    env.missions.SetDefinitions(new[] { persistMission });
                    env.achievements.SetDefinitions(new[] { persistAchievement });

                    env.h.runtime.Events.Publish(new GameplayEvent("p.e", 1, "persist-1"));
                    h.Check("runtime event bus feeds persisted mission and achievement",
                        ObjectiveValue(env.missions, "persist.m") == 1 &&
                        env.achievements.GetProgress("persist.a").objectives[0].value == 1);
                    env.save.DeleteSlot(7920);
                    env.save.SaveSlot(7920);
                    env.save.SetActiveSlot(7912);
                    h.Check("save slot writes mission/achievement state", env.save.HasSave(7920));

                    env.h.runtime.Events.Publish(new GameplayEvent("p.e", 1, "persist-2"));
                    h.Check("pre-reload mutation completes and unlocks both systems",
                        env.missions.IsComplete("persist.m") && env.achievements.IsUnlocked("persist.a"));
                    h.Check("pre-reload claims grant mission and achievement rewards",
                        env.missions.Claim("persist.m") && env.achievements.Claim("persist.a") &&
                        env.currency.Get("coin") == 20 + 30 + 5);

                    h.Check("validated SaveSystem load restores persisted Stage 9 state", env.save.LoadSlot(7920));
                    h.Check("mission state rolls back to saved in-progress snapshot",
                        ObjectiveValue(env.missions, "persist.m") == 1 && !env.missions.IsComplete("persist.m") &&
                        env.missions.GetState("persist.m") == MissionStateKind.InProgress && !env.missions.GetProgress("persist.m").claimed);
                    h.Check("achievement state rolls back to saved locked snapshot",
                        env.achievements.GetProgress("persist.a").objectives[0].value == 1 &&
                        !env.achievements.IsUnlocked("persist.a") && !env.achievements.GetProgress("persist.a").claimed &&
                        env.achievements.GetProgress("persist.a").tierIndex == 1);
                    h.Check("currency and grant ledger roll back with save",
                        env.currency.Get("coin") == 0 && !env.grants.IsGranted("mission:persist.m:permanent:0") &&
                        !env.grants.IsGranted("achievement:persist.a"));
                    env.h.runtime.Events.Publish(new GameplayEvent("p.e", 1, "persist-1"));
                    h.Check("event replayed after save load is ignored",
                        ObjectiveValue(env.missions, "persist.m") == 1 &&
                        env.achievements.GetProgress("persist.a").objectives[0].value == 1);
                    env.h.runtime.Events.Publish(new GameplayEvent("p.e", 1, "persist-3"));
                    h.Check("new event after load completes and claims both once",
                        env.missions.Claim("persist.m") && env.achievements.Claim("persist.a") &&
                        env.currency.Get("coin") == 20 + 30 + 5 &&
                        !env.missions.Claim("persist.m") && !env.achievements.Claim("persist.a") &&
                        env.currency.Get("coin") == 55);
                    env.save.DeleteSlot(7920);
                    savedMissionJson = env.missions.CaptureJson();
                    savedAchievementJson = env.achievements.CaptureJson();
                }

                using (Stage09Env restarted = new Stage09Env(report, "stage09_persistence_restart"))
                using (Stage09Defs restartDefs = new Stage09Defs())
                {
                    StageCheckHarness h = restarted.h;
                    MissionDefinition rMission = restartDefs.Mission(m =>
                    {
                        m.id = "persist.m"; m.target = 2; m.reward = Stage09Util.Coin(20);
                        m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "p.e", 2) };
                    });
                    AchievementDefinition rAchievement = restartDefs.Achievement(d =>
                    {
                        d.id = "persist.a"; d.hasLegacyUnlock = false; d.grantRewardOnUnlock = false; d.reward = Stage09Util.Coin(30);
                        d.tiers = new List<AchievementTier> { new AchievementTier { threshold = 1, reward = Stage09Util.Coin(5) } };
                        d.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "p.e", 2) };
                    });
                    restarted.missions.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                    restarted.achievements.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                    restarted.missions.SetDefinitions(new[] { rMission });
                    restarted.achievements.SetDefinitions(new[] { rAchievement });
                    restarted.missions.RestoreJson(savedMissionJson);
                    restarted.achievements.RestoreJson(savedAchievementJson);
                    h.Check("restored state preserves claimed mission and achievement",
                        restarted.missions.GetState("persist.m") == MissionStateKind.Claimed &&
                        restarted.missions.GetProgress("persist.m").claimed &&
                        restarted.achievements.IsUnlocked("persist.a") &&
                        restarted.achievements.GetProgress("persist.a").claimed);
                    restarted.missions.ReportEvent(new GameplayEvent("p.e", 1, "persist-3"));
                    restarted.achievements.ReportEvent(new GameplayEvent("p.e", 1, "persist-3"));
                    h.Check("replayed persisted event id stays ignored after process restart",
                        ObjectiveValue(restarted.missions, "persist.m") == 2 &&
                        restarted.achievements.GetProgress("persist.a").objectives[0].value == 2 &&
                        !restarted.missions.Claim("persist.m") && !restarted.achievements.Claim("persist.a"));
                }

                using (Stage09Env migration = new Stage09Env(report, "stage09_migration"))
                using (Stage09Defs migrationDefs = new Stage09Defs())
                {
                    StageCheckHarness h = migration.h;
                    migration.missions.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                    migration.achievements.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                    MissionDefinition legacyMission = migrationDefs.Mission(m => { m.id = "legacy.m"; m.target = 3; m.reward = Stage09Util.Coin(5); });
                    AchievementDefinition legacyAchievement = migrationDefs.Achievement(d => { d.id = "legacy.a"; d.hasLegacyUnlock = true; d.reward = Stage09Util.Coin(5); });
                    migration.missions.SetDefinitions(new[] { legacyMission });
                    migration.achievements.SetDefinitions(new[] { legacyAchievement });

                    string legacyMissionJson = "{\"missions\":[{\"id\":\"legacy.m\",\"value\":2}]}";
                    h.Check("legacy v0 mission save validates", migration.missions.ValidateSavedJson(legacyMissionJson, out _));
                    migration.missions.RestoreJson(legacyMissionJson);
                    h.Check("legacy mission value migrates to current schema", migration.missions.GetProgress("legacy.m") != null && Mathf.Approximately(migration.missions.GetProgress("legacy.m").value, 2f) && !migration.missions.IsComplete("legacy.m"));
                    migration.missions.Report("legacy.m", 1f);
                    h.Check("migrated legacy mission remains claimable", migration.missions.IsComplete("legacy.m") && migration.missions.Claim("legacy.m") && migration.currency.Get("coin") == 5);
                    string legacyClaimed = "{\"missions\":[{\"id\":\"legacy.m\",\"value\":3,\"claimed\":true}]}";
                    h.Check("legacy claimed mission save validates and restores claimed", migration.missions.ValidateSavedJson(legacyClaimed, out _));
                    migration.missions.RestoreJson(legacyClaimed);
                    h.Check("legacy claimed mission migrates to Claimed state", migration.missions.GetState("legacy.m") == MissionStateKind.Claimed && migration.missions.GetProgress("legacy.m").claimed && migration.missions.IsComplete("legacy.m"));

                    string legacyAchievementJson = "{\"achievements\":[{\"id\":\"legacy.a\",\"claimed\":true}]}";
                    h.Check("legacy v0 achievement save validates with migration", migration.achievements.ValidateSavedJson(legacyAchievementJson, out _));
                    migration.achievements.RestoreJson(legacyAchievementJson);
                    h.Check("legacy claimed achievement regains unlocked state",
                        migration.achievements.IsUnlocked("legacy.a") && migration.achievements.GetProgress("legacy.a").unlocked &&
                        migration.achievements.GetProgress("legacy.a").claimed &&
                        migration.achievements.GetProgress("legacy.a").unlockedUtcTicks > 0,
                        "unlocked=" + migration.achievements.GetProgress("legacy.a").unlocked +
                        " claimed=" + migration.achievements.GetProgress("legacy.a").claimed +
                        " ticks=" + migration.achievements.GetProgress("legacy.a").unlockedUtcTicks +
                        " err=" + migration.achievements.LastRestoreError);

                    h.Check("mission validation rejects duplicate/malformed saves",
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2,\"missions\":[{\"id\":\"a\"},{\"id\":\"a\"}]}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2,\"missions\":[{\"id\":\"a\",\"objectives\":[{\"id\":\"o\",\"value\":-1}]}]}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":99,\"missions\":[]}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2,\"missions\":[{\"id\":\"a\",\"cycle\":-1}]}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2,\"missions\":[{\"id\":\"a\",\"state\":99}]}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2}", out _) &&
                        !migration.missions.ValidateSavedJson("{\"schemaVersion\":2,\"missions\":[],\"processedEventIds\":[\"e\",\"e\"]}", out _));
                    h.Check("achievement validation rejects malformed saves",
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":2,\"achievements\":[{\"id\":\"a\"},{\"id\":\"a\"}]}", out _) &&
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":2,\"achievements\":[{\"id\":\"a\",\"tierIndex\":-1}]}", out _) &&
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":2,\"achievements\":[{\"id\":\"a\",\"claimed\":true}]}", out _) &&
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":99,\"achievements\":[]}", out _) &&
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":2,\"achievements\":[],\"unlocked\":[\"a\",\"a\"]}", out _) &&
                        !migration.achievements.ValidateSavedJson("{\"schemaVersion\":2,\"achievements\":[],\"processedEventIds\":[\"e\",\"e\"]}", out _));
                    migration.missions.RestoreJson("{\"schemaVersion\":2,\"missions\":[{\"id\":\"x\"},{\"id\":\"x\"}]}");
                    migration.achievements.RestoreJson("{\"schemaVersion\":2,\"achievements\":[{\"id\":\"x\"},{\"id\":\"x\"}]}");
                    h.Check("invalid restore is rejected without overwriting live state",
                        migration.missions.GetState("legacy.m") == MissionStateKind.Claimed &&
                        migration.achievements.IsUnlocked("legacy.a") &&
                        !string.IsNullOrEmpty(migration.missions.LastRestoreError) &&
                        !string.IsNullOrEmpty(migration.achievements.LastRestoreError));
                }
            }
            savedMissionJson = null;
            savedAchievementJson = null;
        }

        public static void ClaimFailureRecovery(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_claim_reward_failure"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                env.missions.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                MissionDefinition failGrant = defs.Mission(m =>
                {
                    m.id = "fail.grant"; m.target = 1; m.reward = Stage09Util.Coin(30);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "fg.e", 1) };
                });
                env.missions.SetDefinitions(new[] { failGrant });
                env.missions.ReportEvent(new GameplayEvent("fg.e", 1, "fg-1"));
                try
                {
                    RewardGrantService.TestFailDuringGrant = tx =>
                    {
                        if (tx != null && tx.StartsWith("mission:fail.grant", StringComparison.Ordinal))
                            throw new InvalidOperationException("injected mission reward failure");
                    };
                    h.Check("mission claim reward failure preserves claimability and reports error",
                        !env.missions.Claim("fail.grant") && env.currency.Get("coin") == 0 &&
                        env.missions.GetState("fail.grant") == MissionStateKind.Completed &&
                        !env.missions.GetProgress("fail.grant").claimed && env.missions.CanClaim("fail.grant") &&
                        !string.IsNullOrEmpty(env.missions.LastClaimError) && !env.grants.IsGranted("mission:fail.grant:permanent:0"));
                }
                finally { RewardGrantService.TestFailDuringGrant = null; }
                h.Check("mission claim recovers after reward failure without duplicate",
                    env.missions.Claim("fail.grant") && env.currency.Get("coin") == 30 &&
                    env.missions.GetState("fail.grant") == MissionStateKind.Claimed &&
                    env.grants.IsGranted("mission:fail.grant:permanent:0") &&
                    !env.missions.Claim("fail.grant") && env.currency.Get("coin") == 30);
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_claim_save_failure", true, 7913))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                FakeGameClock clock = new FakeGameClock(Stage09Util.BaseUtc);
                env.missions.SetClock(clock);
                MissionDefinition failSave = defs.Mission(m =>
                {
                    m.id = "fail.save"; m.target = 1; m.reward = Stage09Util.Coin(40);
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "fs.e", 1) };
                });
                env.missions.SetDefinitions(new[] { failSave });
                env.missions.ReportEvent(new GameplayEvent("fs.e", 1, "fs-1"));
                try
                {
                    int calls = 0;
                    SaveSystem.TestFailBeforeWrite = slot =>
                    {
                        calls++;
                        if (calls == 2) throw new InvalidOperationException("injected mission claim save failure");
                    };
                    h.Check("mission claim persistence failure rolls back claimed state after reward grant",
                        !env.missions.Claim("fail.save") && env.missions.GetProgress("fail.save").claimed == false &&
                        env.missions.GetState("fail.save") == MissionStateKind.Completed && env.missions.CanClaim("fail.save") &&
                        env.currency.Get("coin") == 40 && env.grants.IsGranted("mission:fail.save:permanent:0") &&
                        !string.IsNullOrEmpty(env.missions.LastClaimError));
                }
                finally { SaveSystem.TestFailBeforeWrite = null; }
                h.Check("mission claim retry after save failure commits without duplicate reward",
                    env.missions.Claim("fail.save") && env.currency.Get("coin") == 40 &&
                    env.missions.GetState("fail.save") == MissionStateKind.Claimed &&
                    env.missions.GetProgress("fail.save").claimed &&
                    env.missions.GetProgress("fail.save").claimedUtcTicks == clock.UtcNowTicks &&
                    !env.missions.Claim("fail.save") && env.currency.Get("coin") == 40);
            }

            using (Stage09Env env = new Stage09Env(report, "stage09_claim_mixed_rewards"))
            using (Stage09Defs defs = new Stage09Defs())
            {
                StageCheckHarness h = env.h;
                env.missions.SetClock(new FakeGameClock(Stage09Util.BaseUtc));
                MissionDefinition mixed = defs.Mission(m =>
                {
                    m.id = "mixed"; m.target = 1;
                    m.rewards = new List<Reward> { Stage09Util.Coin(10), Stage09Util.Item("gem", 2), Stage09Util.Xp(5) };
                    m.objectives = new List<ObjectiveDefinition> { Stage09Util.EventObjective("o", "mix.e", 1) };
                });
                env.missions.SetDefinitions(new[] { mixed });
                env.missions.ReportEvent(new GameplayEvent("mix.e", 1, "mix-1"));
                try
                {
                    RewardGrantService.TestFailDuringGrant = tx =>
                    {
                        if (tx != null && tx.StartsWith("mission:mixed", StringComparison.Ordinal))
                            throw new InvalidOperationException("injected mixed reward failure");
                    };
                    h.Check("mixed reward failure rolls back currency, item and XP grants",
                        !env.missions.Claim("mixed") && env.currency.Get("coin") == 0 &&
                        env.inventory.Get("gem") == 0 && env.progression.TotalXp == 0 &&
                        env.missions.CanClaim("mixed") && !string.IsNullOrEmpty(env.missions.LastClaimError) &&
                        !env.grants.IsGranted("mission:mixed:permanent:0:0") &&
                        !env.grants.IsGranted("mission:mixed:permanent:0:1") &&
                        !env.grants.IsGranted("mission:mixed:permanent:0:2"));
                }
                finally { RewardGrantService.TestFailDuringGrant = null; }
                h.Check("mixed reward claim succeeds using existing RewardGrantService types",
                    env.missions.Claim("mixed") && env.currency.Get("coin") == 10 &&
                    env.inventory.Get("gem") == 2 && env.progression.TotalXp == 5 &&
                    env.grants.IsGranted("mission:mixed:permanent:0:0") &&
                    env.grants.IsGranted("mission:mixed:permanent:0:1") &&
                    env.grants.IsGranted("mission:mixed:permanent:0:2"));
                h.Check("mixed reward second claim is rejected without duplicates",
                    !env.missions.Claim("mixed") && env.currency.Get("coin") == 10 &&
                    env.inventory.Get("gem") == 2 && env.progression.TotalXp == 5);
            }
        }

        public static void RegressionChecks(StageCheckHarness report)
        {
            using (Stage09Env env = new Stage09Env(report, "stage09_regression"))
            {
                StageCheckHarness h = env.h;
                ProgressionConfig config = StageCheckUtil.Asset<ProgressionConfig>(Stage09Util.Data + "/ProgressionConfig.asset");
                h.Check("Stage 8 progression config remains valid", config != null && ProgressionConfigValidator.Validate(config).Count == 0);
                h.Check("Stage 7 RewardGrantService claims transaction once via existing DTO",
                    env.grants.Grant("regression:tx", Stage09Util.Coin(5)) && !env.grants.Grant("regression:tx", Stage09Util.Coin(5)) &&
                    env.currency.Get("coin") == 5 && env.grants.IsGranted("regression:tx"));
                env.progression.AddXp(100);
                h.Check("Stage 8 progression level/unlock flow remains functional",
                    env.progression.Level == 2 && env.progression.IsUnlocked("stage8.level2_bonus"));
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
    }
}
#endif
