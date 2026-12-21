#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class Stage12ValidationItem
    {
        public string code;
        public string message;
        public string assetId;
    }

    [Serializable]
    public sealed class Stage12AuthoringReport
    {
        public string generatedUtc;
        public int audioCueCount;
        public int feedbackCueCount;
        public int issueCount;
        public List<Stage12ValidationItem> issues = new List<Stage12ValidationItem>();
    }

    /// <summary>Stage 12 Editor validation and setup for authored audio/feedback data. Existing assets are never replaced.</summary>
    public static class Stage12AudioFeedbackAuthoringTools
    {
        public const string AudioCatalogPath = "Assets/GameKit/Project/Data/AudioCatalog.asset";
        public const string FeedbackLibraryPath = "Assets/GameKit/Project/Data/FeedbackLibrary.asset";
        public const string ProjectPath = "Assets/GameKit/Project/Data/GameProject.asset";
        public const string ReportPath = "Assets/GameKit/AI/Stage12_AuthoringValidationReport.json";

        [MenuItem("Ghomash/GDK/Gameplay Systems/Audio & Feedback/Setup Assets")]
        public static void SetupAssets()
        {
            GameKitStage8To14Setup.Setup();
            ValidateAllAndLog();
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Validate Audio & Feedback")]
        public static void ValidateMenu()
        {
            Stage12AuthoringReport report = ValidateAllAndLog();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            Debug.Log("[GameKit][Stage12] validation issues=" + report.issueCount);
        }

        public static Stage12AuthoringReport ValidateAllAndLog()
        {
            Stage12AuthoringReport report = ValidateAll();
            string directory = Path.GetDirectoryName(ReportPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            AssetDatabase.Refresh();
            return report;
        }

        public static Stage12AuthoringReport ValidateAll()
        {
            Stage12AuthoringReport report = new Stage12AuthoringReport { generatedUtc = DateTime.UtcNow.ToString("O") };
            AudioCatalog catalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(AudioCatalogPath);
            FeedbackLibrary library = AssetDatabase.LoadAssetAtPath<FeedbackLibrary>(FeedbackLibraryPath);
            report.audioCueCount = catalog == null || catalog.cues == null ? 0 : catalog.cues.Count;
            report.feedbackCueCount = library == null || library.cues == null ? 0 : library.cues.Count;

            AddIssues(report, AudioCueValidator.Validate(catalog));
            AddIssues(report, FeedbackCueValidator.Validate(library));

            if (catalog != null && library != null && library.cues != null)
            {
                for (int i = 0; i < library.cues.Count; i++)
                {
                    FeedbackCue cue = library.cues[i];
                    if (cue == null || cue.sound == null) continue;
                    if (catalog.cues == null || !catalog.cues.Contains(cue.sound))
                    {
                        Add(report, "feedback_sound_not_in_catalog", "Feedback cue '" + cue.id + "' references an AudioCue outside the project AudioCatalog.", cue.id);
                    }
                }
            }

            GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(ProjectPath);
            if (project == null)
            {
                Add(report, "project_missing", "GameProject.asset was not found.", ProjectPath);
            }
            else
            {
                if (project.audioCatalog == null) Add(report, "project_audio_catalog_missing", "GameProject has no AudioCatalog reference.", ProjectPath);
                else if (catalog != null && project.audioCatalog != catalog) Add(report, "project_audio_catalog_mismatch", "GameProject references a different AudioCatalog.", ProjectPath);
                if (project.feedbackLibrary == null) Add(report, "project_feedback_library_missing", "GameProject has no FeedbackLibrary reference.", ProjectPath);
                else if (library != null && project.feedbackLibrary != library) Add(report, "project_feedback_library_mismatch", "GameProject references a different FeedbackLibrary.", ProjectPath);
            }
            report.issueCount = report.issues.Count;
            return report;
        }

        private static void AddIssues(Stage12AuthoringReport report, List<ValidationIssue> issues)
        {
            if (issues == null) return;
            for (int i = 0; i < issues.Count; i++)
            {
                ValidationIssue issue = issues[i];
                if (issue == null) continue;
                Add(report, issue.code, issue.message, issue.assetId);
            }
        }

        private static void Add(Stage12AuthoringReport report, string code, string message, string assetId)
        {
            report.issues.Add(new Stage12ValidationItem { code = code, message = message, assetId = assetId });
        }
    }
}
#endif
