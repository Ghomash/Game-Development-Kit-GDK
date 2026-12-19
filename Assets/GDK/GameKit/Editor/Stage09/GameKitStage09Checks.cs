#if UNITY_EDITOR
namespace Ghomash.GameKit.Editor
{
    internal static class GameKitStage09Checks
    {
        public static void Run()
        {
            using (StageCheckHarness report = new StageCheckHarness("stage09", "missions"))
            {
                Stage09CatalogChecks.ValidationAndPreview(report);
                Stage09CatalogChecks.AuthoredCatalogIntegration(report);
                Stage09CatalogChecks.ObjectiveAndAggregationChecks(report);
                Stage09ActivationChecks.ActivationAndStates(report);
                Stage09ActivationChecks.SchedulesAndUtc(report);
                Stage09ActivationChecks.EventQueueAndReplay(report);
                Stage09AchievementChecks.AchievementChecks(report);
                Stage09PersistenceAndRecoveryChecks.PersistenceAndMigration(report);
                Stage09PersistenceAndRecoveryChecks.ClaimFailureRecovery(report);
                Stage09PersistenceAndRecoveryChecks.RegressionChecks(report);

                report.Note("Verified in Edit Mode with StageCheckHarness, FakeGameClock and controlled GameplayEvents; no Play Mode UI/visual/device verification was performed.");
                report.Note("Schedules use UTC day keys (yyyy-MM-dd) and ISO week keys (yyyy-Www); clock rollback is clamped and DST/timezone offsets normalize to UTC. Client-side clocks can be manipulated and are not server-side anti-cheat authority.");
                report.Note("Claims use RewardGrantService with stable transaction ids and remain recoverable after reward/save failures; payloads include currency, item and XP via existing reward DTOs.");
                report.Note("Stage 08 prior milestone regression was run separately via GameKitStage8To10Checks.RunStage08() (see Stage08_ProgressionReport.json); RunAll also includes Stage 10 checks.");
                report.WriteReport("Stage09_MissionsAchievementsReport.json", "Stage 9 Missions, Achievements & Advanced Rewards");
                // Stage 17 still references the historical singular report path; keep an accurate mirror.
                report.WriteReport("Stage09_MissionAchievementReport.json", "Stage 9 Missions, Achievements & Advanced Rewards (legacy mirror)");
            }
        }
    }
}
#endif
