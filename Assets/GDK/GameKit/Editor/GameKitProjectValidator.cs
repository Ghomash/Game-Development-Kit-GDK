#if UNITY_EDITOR
using System.Collections.Generic;
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    public enum GameKitValidationSeverity { Error, Warning }

    [Serializable]
    public sealed class GameKitValidationIssue
    {
        public GameKitValidationSeverity severity;
        public string code;
        public string message;
        public string path;
    }

    [Serializable]
    public sealed class GameKitValidationReport
    {
        public string generatedAtUtc;
        public int errorCount;
        public int warningCount;
        public List<GameKitValidationIssue> issues = new List<GameKitValidationIssue>();
    }

    public static class GameKitProjectValidator
    {
        [MenuItem("Ghomash/GDK/QA & Validation/Project/Validate Project")]
        public static void ValidateMenu()
        {
            GameKitValidationReport report = ValidateQualityGate();
            for (int i = 0; i < report.issues.Count; i++)
            {
                GameKitValidationIssue issue = report.issues[i];
                if (issue.severity == GameKitValidationSeverity.Error) Debug.LogError("[GameKit][QualityGate] " + issue.code + ": " + issue.message);
                else Debug.LogWarning("[GameKit][QualityGate] " + issue.code + ": " + issue.message);
            }
            if (report.errorCount == 0) EditorUtility.DisplayDialog("GameKit Quality Gate", report.warningCount + " warning(s), no blocking errors.", "OK");
            else EditorUtility.DisplayDialog("GameKit Quality Gate", report.errorCount + " error(s) and " + report.warningCount + " warning(s). See Console.", "OK");
        }

        public static List<string> Validate()
        {
            GameKitValidationReport report = ValidateQualityGate();
            List<string> errors = new List<string>();
            for (int i = 0; i < report.issues.Count; i++) if (report.issues[i].severity == GameKitValidationSeverity.Error) errors.Add(report.issues[i].message);
            return errors;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Project/Export Quality Gate Report")]
        public static void ExportQualityGateReport()
        {
            GameKitValidationReport report = ValidateQualityGate();
            string folder = "Assets/GameKit/AI";
            if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
            string path = folder + "/ValidationReport.json";
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            AssetDatabase.ImportAsset(path);
            Debug.Log("[GameKit][QualityGate] Report exported to " + path);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        }

        public static GameKitValidationReport ValidateQualityGate()
        {
            GameKitValidationReport report = new GameKitValidationReport { generatedAtUtc = DateTime.UtcNow.ToString("O") };
            string[] projectGuids = AssetDatabase.FindAssets("t:GameKitProjectDefinition");
            if (projectGuids.Length == 0)
            {
                Add(report, GameKitValidationSeverity.Error, "PROJECT_MISSING", "No GameKitProjectDefinition asset exists.", string.Empty);
                return Finish(report);
            }
            if (projectGuids.Length > 1) Add(report, GameKitValidationSeverity.Error, "PROJECT_DUPLICATE", "More than one GameKitProjectDefinition exists.", string.Empty);
            string projectPath = AssetDatabase.GUIDToAssetPath(projectGuids[0]);
            GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(projectPath);
            if (project == null) { Add(report, GameKitValidationSeverity.Error, "PROJECT_UNREADABLE", "Project Definition could not be loaded.", projectPath); return Finish(report); }
            if (project.feedbackLibrary == null) Add(report, GameKitValidationSeverity.Error, "FEEDBACK_LIBRARY_MISSING", "Project Definition has no FeedbackLibrary.", projectPath);
            if (project.localization == null) Add(report, GameKitValidationSeverity.Error, "LOCALIZATION_MISSING", "Project Definition has no LocalizationTable.", projectPath);
            if (project.uiTheme == null) Add(report, GameKitValidationSeverity.Error, "UI_THEME_MISSING", "Project Definition has no UITheme.", projectPath);
            if (project.audioCatalog == null) Add(report, GameKitValidationSeverity.Error, "AUDIO_CATALOG_MISSING", "Project Definition has no AudioCatalog.", projectPath);
            if (project.featureFlags == null) Add(report, GameKitValidationSeverity.Error, "FEATURE_FLAGS_MISSING", "Project Definition has no FeatureFlagSet.", projectPath);
            if (project.assetCatalog == null) Add(report, GameKitValidationSeverity.Error, "ASSET_CATALOG_MISSING", "Project Definition has no AssetCatalog.", projectPath);
            else ValidateAssets(project.assetCatalog, report);
            if (project.templateLibrary == null) Add(report, GameKitValidationSeverity.Error, "TEMPLATE_LIBRARY_MISSING", "Project Definition has no TemplateLibrary.", projectPath);
            else ValidateTemplates(project.templateLibrary, report);
            if (project.feedbackLibrary != null) ValidateFeedbackReport(project.feedbackLibrary, report);
            if (project.audioCatalog != null) ValidateAudioReport(project.audioCatalog, report);
            ValidateLevelsReport(project.levels, report);
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameKit/Prefabs/GameKitRoot.prefab") == null) Add(report, GameKitValidationSeverity.Error, "ROOT_PREFAB_MISSING", "GameKitRoot.prefab does not exist. Run Create Project Template.", "Assets/GameKit/Prefabs/GameKitRoot.prefab");
            if (project.assetCatalog != null && (project.assetCatalog.entries == null || project.assetCatalog.entries.Count == 0)) Add(report, GameKitValidationSeverity.Warning, "ASSET_CATALOG_EMPTY", "AssetCatalog is empty. Run Build Asset Catalog.", AssetDatabase.GetAssetPath(project.assetCatalog));
            if (project.templateLibrary != null && (project.templateLibrary.templates == null || project.templateLibrary.templates.Count == 0)) Add(report, GameKitValidationSeverity.Warning, "TEMPLATE_LIBRARY_EMPTY", "TemplateLibrary is empty. Run Create Standard Template Library.", AssetDatabase.GetAssetPath(project.templateLibrary));
            return Finish(report);
        }

        private static void ValidateAssets(AssetCatalog catalog, GameKitValidationReport report)
        {
            HashSet<string> ids = new HashSet<string>();
            if (catalog.entries == null) return;
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                AssetMetadata entry = catalog.entries[i];
                if (entry == null) { Add(report, GameKitValidationSeverity.Error, "ASSET_ENTRY_MISSING", "AssetCatalog contains a missing entry.", AssetDatabase.GetAssetPath(catalog)); continue; }
                if (string.IsNullOrEmpty(entry.id)) Add(report, GameKitValidationSeverity.Error, "ASSET_ID_MISSING", "AssetCatalog entry has no ID.", entry.path);
                else if (!ids.Add(entry.id)) Add(report, GameKitValidationSeverity.Error, "ASSET_ID_DUPLICATE", "Duplicate Asset ID: " + entry.id, entry.path);
                if (string.IsNullOrEmpty(entry.path)) Add(report, GameKitValidationSeverity.Warning, "ASSET_PATH_MISSING", "AssetCatalog entry has no path.", entry.id);
                if (entry.asset == null) Add(report, GameKitValidationSeverity.Warning, "ASSET_REFERENCE_MISSING", "AssetCatalog entry has no loaded reference.", entry.path);
                if (string.IsNullOrEmpty(entry.schemaVersion)) Add(report, GameKitValidationSeverity.Warning, "ASSET_SCHEMA_MISSING", "AssetCatalog entry has no schema version.", entry.path);
            }
        }

        private static void ValidateTemplates(TemplateLibrary library, GameKitValidationReport report)
        {
            HashSet<string> ids = new HashSet<string>();
            if (library.templates == null) return;
            for (int i = 0; i < library.templates.Count; i++)
            {
                TemplateDefinition template = library.templates[i];
                if (template == null) { Add(report, GameKitValidationSeverity.Error, "TEMPLATE_ENTRY_MISSING", "TemplateLibrary contains a missing entry.", AssetDatabase.GetAssetPath(library)); continue; }
                if (string.IsNullOrEmpty(template.id)) Add(report, GameKitValidationSeverity.Error, "TEMPLATE_ID_MISSING", "Template has no ID.", AssetDatabase.GetAssetPath(library));
                else if (!ids.Add(template.id)) Add(report, GameKitValidationSeverity.Error, "TEMPLATE_ID_DUPLICATE", "Duplicate Template ID: " + template.id, template.id);
                if (template.prefab == null && template.type != GdkTemplateType.Other) Add(report, GameKitValidationSeverity.Warning, "TEMPLATE_PREFAB_MISSING", "Template has no Prefab assigned yet: " + template.id, template.id);
                if (string.IsNullOrEmpty(template.schemaVersion)) Add(report, GameKitValidationSeverity.Warning, "TEMPLATE_SCHEMA_MISSING", "Template has no schema version: " + template.id, template.id);
                if (template.parameters != null)
                    for (int j = 0; j < template.parameters.Count; j++)
                        if (template.parameters[j] == null || string.IsNullOrEmpty(template.parameters[j].key)) Add(report, GameKitValidationSeverity.Error, "TEMPLATE_PARAMETER_INVALID", "Template contains an invalid parameter: " + template.id, template.id);
            }
        }

        private static void ValidateFeedbackReport(FeedbackLibrary library, GameKitValidationReport report)
        {
            List<string> errors = new List<string>();
            ValidateFeedback(library, errors);
            for (int i = 0; i < errors.Count; i++) Add(report, GameKitValidationSeverity.Error, "FEEDBACK_INVALID", errors[i], AssetDatabase.GetAssetPath(library));
        }

        private static void ValidateAudioReport(AudioCatalog catalog, GameKitValidationReport report)
        {
            List<string> errors = new List<string>();
            ValidateAudio(catalog, errors);
            for (int i = 0; i < errors.Count; i++) Add(report, GameKitValidationSeverity.Error, "AUDIO_INVALID", errors[i], AssetDatabase.GetAssetPath(catalog));
        }

        private static void ValidateLevelsReport(List<LevelDefinition> levels, GameKitValidationReport report)
        {
            List<string> errors = new List<string>();
            ValidateLevels(levels, errors);
            for (int i = 0; i < errors.Count; i++) Add(report, GameKitValidationSeverity.Error, "LEVEL_INVALID", errors[i], string.Empty);
        }

        private static void Add(GameKitValidationReport report, GameKitValidationSeverity severity, string code, string message, string path)
        {
            report.issues.Add(new GameKitValidationIssue { severity = severity, code = code, message = message, path = path });
        }

        private static GameKitValidationReport Finish(GameKitValidationReport report)
        {
            report.errorCount = 0;
            report.warningCount = 0;
            for (int i = 0; i < report.issues.Count; i++)
            {
                if (report.issues[i].severity == GameKitValidationSeverity.Error) report.errorCount++;
                else report.warningCount++;
            }
            return report;
        }

        private static List<string> LegacyValidate()
        {
            List<string> errors = new List<string>();
            string[] projectGuids = AssetDatabase.FindAssets("t:GameKitProjectDefinition");
            if (projectGuids.Length == 0) { errors.Add("No GameKitProjectDefinition asset exists."); return errors; }
            if (projectGuids.Length > 1) errors.Add("More than one GameKitProjectDefinition exists. Keep one active project definition per game.");
            GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(AssetDatabase.GUIDToAssetPath(projectGuids[0]));
            if (project.feedbackLibrary == null) errors.Add("Project Definition has no FeedbackLibrary.");
            if (project.localization == null) errors.Add("Project Definition has no LocalizationTable.");
            if (project.uiTheme == null) errors.Add("Project Definition has no UITheme.");
            if (project.audioCatalog == null) errors.Add("Project Definition has no AudioCatalog.");
            if (project.featureFlags == null) errors.Add("Project Definition has no FeatureFlagSet.");
            if (project.assetCatalog == null) errors.Add("Project Definition has no AssetCatalog. Run Build Asset Catalog.");
            if (project.templateLibrary == null) errors.Add("Project Definition has no TemplateLibrary. Run Create Standard Template Library.");
            if (project.feedbackLibrary != null) ValidateFeedback(project.feedbackLibrary, errors);
            if (project.audioCatalog != null) ValidateAudio(project.audioCatalog, errors);
            ValidateLevels(project.levels, errors);
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameKit/Prefabs/GameKitRoot.prefab") == null) errors.Add("GameKitRoot.prefab does not exist. Run Create Project Template.");
            return errors;
        }

        private static void ValidateFeedback(FeedbackLibrary library, List<string> errors)
        {
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < library.cues.Count; i++)
            {
                FeedbackCue cue = library.cues[i];
                if (cue == null) { errors.Add("FeedbackLibrary contains a missing cue."); continue; }
                if (string.IsNullOrEmpty(cue.id)) errors.Add("Feedback cue " + cue.name + " has no ID.");
                else if (!ids.Add(cue.id)) errors.Add("Duplicate Feedback cue ID: " + cue.id);
                if (cue.sound == null) errors.Add("Feedback cue " + cue.id + " has no AudioCue.");
            }
        }

        private static void ValidateLevels(List<LevelDefinition> levels, List<string> errors)
        {
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition level = levels[i];
                if (level == null) { errors.Add("Project Definition contains a missing level."); continue; }
                if (string.IsNullOrEmpty(level.id)) errors.Add("A LevelDefinition has no ID.");
                else if (!ids.Add(level.id)) errors.Add("Duplicate Level ID: " + level.id);
                if (string.IsNullOrEmpty(level.sceneName)) errors.Add("Level " + level.id + " has no scene name.");
            }
        }

        private static void ValidateAudio(AudioCatalog catalog, List<string> errors)
        {
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < catalog.cues.Count; i++)
            {
                AudioCue cue = catalog.cues[i];
                if (cue == null) { errors.Add("AudioCatalog contains a missing cue."); continue; }
                if (string.IsNullOrEmpty(cue.id)) errors.Add("Audio cue " + cue.name + " has no ID.");
                else if (!ids.Add(cue.id)) errors.Add("Duplicate Audio cue ID: " + cue.id);
            }
        }
    }
}
#endif
