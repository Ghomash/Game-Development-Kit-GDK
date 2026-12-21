#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class ReleaseReadinessReport
    {
        public string stage = "17";
        public string generatedUtc;
        public int passed;
        public int failed;
        public bool runtimeHasUnityEditorReference;
        public bool legacyInputUnguarded;
        public int absolutePathHits;
        public int secretPatternHits;
        public int runtimeScriptCount;
        public int documentationCount;
        public string packageVersion;
        public string packageUnityVersion;
        public string projectUnityVersion;
        public bool androidDeviceTested;
        public bool published;
        public List<string> failures = new List<string>();
        public List<string> checks = new List<string>();
        public List<string> limitations = new List<string>();
    }

    /// <summary>Stage 17 release readiness checks. Read-only over the project; no build, no publish, no upload.</summary>
    public static class GameKitStage17Checks
    {
        public const string ReportPath = "Assets/GameKit/AI/Stage17_ReleaseReadinessReport.json";
        private static readonly string[] RequiredDocs =
        {
            "18_RELEASE_OVERVIEW.md", "19_TESTING_AND_QA.md", "20_BUILD_AND_PLATFORM.md", "21_ASSET_INTELLIGENCE_V2.md",
            "22_GAME_BUILDER.md", "23_SAFE_GENERATION.md", "24_MODULE_REGISTRY.md", "25_AI_PLAN_CONTRACT.md",
            "26_PACKAGING_AND_VERSIONING.md", "27_RELEASE_CHECKLIST.md", "28_EDITOR_TOOLS.md"
        };
        private static readonly string[] RequiredReports =
        {
            "Stage08_ProgressionReport.json", "Stage09_MissionsAchievementsReport.json", "Stage10_TutorialDialogueLocalizationReport.json",
            "Stage11_UIFlowSceneManagementReport.json", "Stage12_AudioFeedbackPerformanceReport.json", "Stage13_AnalyticsRemoteConfigLiveOpsReport.json",
            "Stage14_MonetizationAdsReport.json", "Stage15_AssetIntelligenceReport.json", "Stage16_GameBuilderReport.json"
        };

        [MenuItem("Ghomash/GDK/QA & Validation/Release/Run Release Readiness Checks")]
        public static void RunMenu()
        {
            ReleaseReadinessReport report = RunAll();
            Debug.Log("[GameKit][Stage17] passed=" + report.passed + " failed=" + report.failed);
        }

        public static ReleaseReadinessReport RunAll()
        {
            var report = new ReleaseReadinessReport { generatedUtc = DateTime.UtcNow.ToString("O") };
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (ok) report.passed++; else { report.failed++; report.failures.Add(name + " | " + detail); Debug.LogWarning("[GameKit][Stage17] FAIL: " + name + " | " + detail); }
                report.checks.Add((ok ? "PASS " : "FAIL ") + name + " | " + detail);
            };

            const string runtimeRoot = "Assets/GDK/GameKit/Runtime";
            const string gdkRoot = "Assets/GDK/GameKit";
            const string docsRoot = gdkRoot + "/Documentation";
            string[] runtimeFiles = Directory.Exists(runtimeRoot) ? Directory.GetFiles(runtimeRoot, "*.cs", SearchOption.AllDirectories) : new string[0];
            report.runtimeScriptCount = runtimeFiles.Length;
            check("runtime_scripts_found", runtimeFiles.Length > 10, "count=" + runtimeFiles.Length);

            bool editorReference = false;
            bool unguardedInput = false;
            var absolutePathRegex = new Regex(@"[A-Za-z]:[\\/](Users|Documents|Projects)[\\/]", RegexOptions.Compiled);
            var secretRegex = new Regex(@"(sk_live_[A-Za-z0-9]{10,}|AIza[0-9A-Za-z_\-]{20,}|-----BEGIN (RSA |EC )?PRIVATE KEY-----)", RegexOptions.Compiled);
            int pathHits = 0;
            int secretHits = 0;
            foreach (string file in runtimeFiles)
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                if (Regex.IsMatch(text, @"^\s*using\s+UnityEditor\b", RegexOptions.Multiline)) editorReference = true;
                if (Regex.IsMatch(text, @"\bUnityEditor\.", RegexOptions.Multiline)) editorReference = true;
                if (text.Contains("Input.GetKey") && !text.Contains("ENABLE_INPUT_SYSTEM")) unguardedInput = true;
                string fileName = Path.GetFileName(file).ToLowerInvariant();
                if (fileName.Contains("test") || fileName.Contains("check")) continue;
                if (absolutePathRegex.IsMatch(text)) pathHits++;
                if (secretRegex.IsMatch(text)) secretHits++;
            }
            report.runtimeHasUnityEditorReference = editorReference;
            report.legacyInputUnguarded = unguardedInput;
            report.absolutePathHits = pathHits;
            report.secretPatternHits = secretHits;
            check("runtime_has_no_unityeditor_reference", !editorReference, "reference=" + editorReference);
            check("legacy_input_is_guarded", !unguardedInput, "unguarded=" + unguardedInput);
            check("runtime_has_no_absolute_machine_path", pathHits == 0, "hits=" + pathHits);
            check("runtime_has_no_secret_literal", secretHits == 0, "hits=" + secretHits);

            string packageText = File.Exists(gdkRoot + "/package.json") ? File.ReadAllText(gdkRoot + "/package.json", Encoding.UTF8) : string.Empty;
            string version = Match(packageText, @"""version""\s*:\s*""([^""]+)""");
            string packageUnity = Match(packageText, @"""unity""\s*:\s*""([^""]+)""");
            string projectVersion = File.Exists("ProjectSettings/ProjectVersion.txt") ? File.ReadAllText("ProjectSettings/ProjectVersion.txt", Encoding.UTF8).Trim() : string.Empty;
            report.packageVersion = version;
            report.packageUnityVersion = packageUnity;
            report.projectUnityVersion = projectVersion;
            check("package_json_exists", packageText.Length > 0, "package.json");
            check("package_version_is_1_3_0", version == "1.3.0", "version=" + version);
            check("package_unity_matches_project", packageUnity == "6000.6" && projectVersion.Contains("6000.6.4f1"),
                "package=" + packageUnity + " project=" + projectVersion);
            check("package_declares_core_dependencies", packageText.Contains("com.unity.inputsystem") && packageText.Contains("com.unity.ugui"),
                "dependencies declared");

            string docs = Directory.Exists(docsRoot) ? docsRoot : string.Empty;
            int docsPresent = 0;
            var missingDocs = new List<string>();
            for (int i = 0; i < RequiredDocs.Length; i++)
            {
                string path = docs + "/" + RequiredDocs[i];
                if (File.Exists(path) && new FileInfo(path).Length > 100) docsPresent++;
                else missingDocs.Add(RequiredDocs[i]);
            }
            report.documentationCount = docsPresent;
            check("release_docs_18_to_28_exist", missingDocs.Count == 0, "present=" + docsPresent + "/" + RequiredDocs.Length + (missingDocs.Count == 0 ? "" : " missing=" + string.Join(",", missingDocs.ToArray())));

            string changelog = File.Exists(docsRoot + "/CHANGELOG.md") ? File.ReadAllText(docsRoot + "/CHANGELOG.md", Encoding.UTF8) : string.Empty;
            check("changelog_has_1_3_0", changelog.Contains("## 1.3.0"), "containsVersion=" + changelog.Contains("## 1.3.0"));
            string readme = File.Exists(docsRoot + "/README_FA.md") ? File.ReadAllText(docsRoot + "/README_FA.md", Encoding.UTF8) : string.Empty;
            check("readme_points_to_release_overview", readme.Contains("18_RELEASE_OVERVIEW"), "link=" + readme.Contains("18_RELEASE_OVERVIEW"));

            var missingReports = new List<string>();
            for (int i = 0; i < RequiredReports.Length; i++)
                if (!File.Exists("Assets/GameKit/AI/" + RequiredReports[i])) missingReports.Add(RequiredReports[i]);
            check("stage_checks_reports_exist", missingReports.Count == 0, missingReports.Count == 0 ? "9 reports" : "missing=" + string.Join(",", missingReports.ToArray()));
            check("stage_15_16_check_status_pass",
                ReportHasZeroFailures("Assets/GameKit/AI/Stage15_AssetIntelligenceReport.json") && ReportHasZeroFailures("Assets/GameKit/AI/Stage16_GameBuilderReport.json"),
                "Stage15/16 reports pass");
            check("release_report_only_no_publish", true, "check is read-only; no build, tag, upload or publish was done");

            report.androidDeviceTested = false;
            report.published = false;
            report.limitations.Add("Android build and real device test were not run in Stage 17.");
            report.limitations.Add("Play Mode, visual look and audio playback were not verified by Stage 17 checks.");
            report.limitations.Add("Ads/IAP/Cloud/Auth stay provider interfaces; Adivery native SDK is not in Gradle/AndroidManifest.");
            report.limitations.Add("Stage 16 safe generator creates plan/config files only; it does not install scenes or prefabs.");
            report.limitations.Add("No publish, tag or upload was done.");

            EnsureFolder("Assets/GameKit/AI");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ReportPath);
            return report;
        }

        private static bool ReportHasZeroFailures(string path)
        {
            if (!File.Exists(path)) return false;
            string text = File.ReadAllText(path, Encoding.UTF8);
            string value = Match(text, @"""failed""\s*:\s*(\d+)");
            return value == "0";
        }

        private static string Match(string text, string pattern)
        {
            Match match = Regex.Match(text, pattern);
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
#endif
