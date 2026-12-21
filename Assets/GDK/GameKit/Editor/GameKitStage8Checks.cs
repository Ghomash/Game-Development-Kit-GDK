#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Stage 8: builds a real Windows Standalone Player from the Shop Trial scene and runs
    /// the runtime self-check twice (fresh + relaunch after a real process restart).
    /// </summary>
    public static class GameKitStage8Checks
    {
        private const string ScenePath = "Assets/GameKit/Templates/ShopTrial.unity";
        private const string OutputFolder = "Builds/Stage8";
        private const string ExecutableName = "ShopTrialStage8.exe";
        private const string ReportFolder = "Assets/GameKit/AI";
        private const string FreshReport = ReportFolder + "/Stage8PlayerFreshReport.json";
        private const string RelaunchReport = ReportFolder + "/Stage8PlayerRelaunchReport.json";
        private const string SummaryReport = ReportFolder + "/Stage8PlayerBuildReport.json";
        private const int TestSlot = 88;

        [Serializable]
        private sealed class Summary
        {
            public string status;
            public string buildResult;
            public string playerPath;
            public string freshReportPath;
            public string relaunchReportPath;
            public int freshExitCode;
            public int relaunchExitCode;
            public string mainSlotBefore;
            public string mainSlotAfter;
            public bool mainSlotUntouched;
            public string detail;
            public string finishedAtUtc;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Build and Run Player Checks")]
        public static void BuildAndRun()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run Stage 8 Player checks in Edit Mode.");

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string buildDirectory = Path.Combine(projectRoot, OutputFolder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(buildDirectory);
            string exePath = Path.Combine(buildDirectory, ExecutableName);
            string logPath = Path.Combine(buildDirectory, "player.log");
            string freshReportPath = Path.Combine(projectRoot, FreshReport.Replace('/', Path.DirectorySeparatorChar));
            string relaunchReportPath = Path.Combine(projectRoot, RelaunchReport.Replace('/', Path.DirectorySeparatorChar));
            string summaryPath = Path.Combine(projectRoot, SummaryReport.Replace('/', Path.DirectorySeparatorChar));

            string mainSlotPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
            var summary = new Summary
            {
                playerPath = exePath,
                freshReportPath = FreshReport,
                relaunchReportPath = RelaunchReport,
                mainSlotBefore = HashFile(mainSlotPath),
                freshExitCode = -1,
                relaunchExitCode = -1
            };

            try
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                    throw new InvalidOperationException("Missing Shop Trial scene: " + ScenePath);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = exePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                summary.buildResult = report.summary.result.ToString();
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Player build failed: " + report.summary.result + " (" + report.summary.totalErrors + " errors).");

                DeleteIfExists(freshReportPath);
                DeleteIfExists(freshReportPath + ".baseline.json");
                DeleteIfExists(relaunchReportPath);
                DeleteIfExists(logPath);

                summary.freshExitCode = RunPlayer(exePath, "fresh", freshReportPath, logPath, 180);
                if (!File.Exists(freshReportPath))
                    throw new InvalidOperationException("Fresh Player run did not write a report (exit code " + summary.freshExitCode + ").");

                summary.relaunchExitCode = RunPlayer(exePath, "relaunch", relaunchReportPath, logPath, 180);
                if (!File.Exists(relaunchReportPath))
                    throw new InvalidOperationException("Relaunch Player run did not write a report (exit code " + summary.relaunchExitCode + ").");

                summary.mainSlotAfter = HashFile(mainSlotPath);
                summary.mainSlotUntouched = summary.mainSlotBefore == summary.mainSlotAfter;
                bool passed = summary.freshExitCode == 0 && summary.relaunchExitCode == 0 && summary.mainSlotUntouched
                    && ReadStatus(freshReportPath) == "passed_player_build" && ReadStatus(relaunchReportPath) == "passed_player_build";
                summary.status = passed ? "passed_player_build" : "failed";
                summary.detail = passed
                    ? "Real Windows Player build ran fresh and relaunch self-checks on slot " + TestSlot + "; main slot 0 untouched."
                    : "See fresh/relaunch reports and player log: " + logPath;
            }
            catch (Exception exception)
            {
                summary.status = "failed";
                summary.detail = exception.Message;
            }
            finally
            {
                summary.finishedAtUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(summaryPath, JsonUtility.ToJson(summary, true));
                AssetDatabase.ImportAsset(SummaryReport);
                if (File.Exists(freshReportPath)) AssetDatabase.ImportAsset(FreshReport);
                if (File.Exists(relaunchReportPath)) AssetDatabase.ImportAsset(RelaunchReport);
                AssetDatabase.Refresh();
            }
            UnityEngine.Debug.Log("[GameKit][Stage8] status=" + summary.status + " detail=" + summary.detail);
        }

        private static int RunPlayer(string exePath, string phase, string reportPath, string logPath, int timeoutSeconds)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "-gdkStage8 " + phase + " -gdkStage8Report \"" + reportPath + "\" -gdkStage8Slot " + TestSlot
                    + " -screen-fullscreen 0 -screen-width 1024 -screen-height 768"
                    + " -logFile \"" + logPath + "\"",
                UseShellExecute = false,
                CreateNoWindow = false,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty
            };
            using (Process process = Process.Start(startInfo))
            {
                if (process == null) throw new InvalidOperationException("Could not start Player: " + exePath);
                if (!process.WaitForExit(timeoutSeconds * 1000))
                {
                    try { process.Kill(); } catch { }
                    throw new TimeoutException("Player " + phase + " run did not exit in " + timeoutSeconds + " seconds.");
                }
                return process.ExitCode;
            }
        }

        private static string ReadStatus(string reportPath)
        {
            string json = File.ReadAllText(reportPath);
            const string marker = "\"status\": \"";
            int index = json.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0) return "unknown";
            int start = index + marker.Length;
            int end = json.IndexOf('"', start);
            return end > start ? json.Substring(start, end - start) : "unknown";
        }

        private static string HashFile(string path)
        {
            if (!File.Exists(path)) return "missing";
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = sha.ComputeHash(stream);
                StringBuilder builder = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
#endif
