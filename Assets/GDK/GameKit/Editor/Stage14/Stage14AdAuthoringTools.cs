#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class Stage14ValidationIssue
    {
        public string code;
        public string message;
        public string assetId;
    }

    [Serializable]
    public sealed class Stage14AdConfigValidation
    {
        public string path;
        public string providerKind;
        public string environment;
        public bool appIdConfigured;
        public int placementCount;
        public int issueCount;
        public List<Stage14ValidationIssue> issues = new List<Stage14ValidationIssue>();
    }

    [Serializable]
    public sealed class Stage14AdValidationReport
    {
        public string generatedUtc;
        public int configCount;
        public int totalIssues;
        public bool productionReady;
        public List<Stage14AdConfigValidation> configs = new List<Stage14AdConfigValidation>();
    }

    /// <summary>
    /// Stage 14 Editor validation for authored ad configuration assets. Reports missing IDs,
    /// unsafe test/production mixes and invalid placements without exposing appId values or secrets.
    /// </summary>
    public static class Stage14AdAuthoringTools
    {
        public const string StageData = "Assets/GameKit/Project/Data/Stages8_14";
        public const string TestConfigPath = StageData + "/AdConfig_Test.asset";
        public const string ProductionConfigPath = StageData + "/AdConfig_Production.asset";
        public const string ReportPath = "Assets/GameKit/AI/Stage14_AdValidationReport.json";

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration")]
        public static void ValidateMenu()
        {
            Stage14AdValidationReport report = ValidateAllAndLog();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            Debug.Log("[GameKit][Stage14] configs=" + report.configCount + " issues=" + report.totalIssues + " productionReady=" + report.productionReady);
        }

        public static Stage14AdValidationReport ValidateAllAndLog()
        {
            Stage14AdValidationReport report = ValidateAll();
            string directory = Path.GetDirectoryName(ReportPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            AssetDatabase.Refresh();
            return report;
        }

        public static Stage14AdValidationReport ValidateAll()
        {
            Stage14AdValidationReport report = new Stage14AdValidationReport { generatedUtc = DateTime.UtcNow.ToString("O") };
            AdProviderConfig testConfig = AssetDatabase.LoadAssetAtPath<AdProviderConfig>(TestConfigPath);
            AdProviderConfig productionConfig = AssetDatabase.LoadAssetAtPath<AdProviderConfig>(ProductionConfigPath);
            Stage14AdConfigValidation testResult = ValidateConfig(TestConfigPath, testConfig);
            Stage14AdConfigValidation productionResult = ValidateConfig(ProductionConfigPath, productionConfig);
            report.configs.Add(testResult);
            report.configs.Add(productionResult);
            report.configCount = report.configs.Count;
            report.totalIssues = testResult.issueCount + productionResult.issueCount;
            report.productionReady = productionConfig != null &&
                productionResult.issueCount == 0 &&
                productionResult.appIdConfigured &&
                (productionConfig.providerKind == AdProviderKind.Adivery || productionConfig.providerKind == AdProviderKind.Mock) &&
                testResult.issueCount == 0;
            return report;
        }

        private static Stage14AdConfigValidation ValidateConfig(string path, AdProviderConfig config)
        {
            Stage14AdConfigValidation result = new Stage14AdConfigValidation { path = path };
            if (config == null)
            {
                result.issues.Add(new Stage14ValidationIssue { code = "missing_config", message = "Ad provider config asset is missing.", assetId = path });
                result.issueCount = result.issues.Count;
                return result;
            }
            result.providerKind = config.providerKind.ToString();
            result.environment = config.environment.ToString();
            result.appIdConfigured = !string.IsNullOrWhiteSpace(config.appId);
            result.placementCount = config.placements == null ? 0 : config.placements.Count;
            List<ValidationIssue> issues = AdConfigValidator.Validate(config);
            for (int i = 0; i < issues.Count; i++)
            {
                ValidationIssue issue = issues[i];
                if (issue == null) continue;
                result.issues.Add(new Stage14ValidationIssue { code = issue.code, message = issue.message, assetId = issue.assetId });
            }
            result.issueCount = result.issues.Count;
            return result;
        }
    }
}
#endif
