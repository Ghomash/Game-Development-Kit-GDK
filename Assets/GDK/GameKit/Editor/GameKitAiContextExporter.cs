#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class GameKitAiContextExport
    {
        public string generatedAtUtc;
        public string packageVersion;
        public string projectId;
        public string displayName;
        public List<string> skills = new List<string>();
        public List<string> assetIds = new List<string>();
        public List<string> templateIds = new List<string>();
        public List<string> validationErrors = new List<string>();
        public List<string> validationWarnings = new List<string>();
    }

    [Serializable]
    internal sealed class PackageManifest
    {
        public string version;
    }

    public static class GameKitAiContextExporter
    {
        private const string ExportFolder = "Assets/GameKit/AI";
        private const string ExportPath = ExportFolder + "/GDK_AI_PROJECT_CONTEXT.json";

        [MenuItem("Ghomash/GDK/AI & Automation/Export Project Context")]
        public static void Export()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder(ExportFolder);
            GameKitAiContextExport context = new GameKitAiContextExport();
            context.generatedAtUtc = DateTime.UtcNow.ToString("O");
            TextAsset package = LoadPackageManifest();
            PackageManifest manifest = package == null ? null : JsonUtility.FromJson<PackageManifest>(package.text);
            context.packageVersion = manifest == null ? string.Empty : manifest.version;
            string[] projectGuids = AssetDatabase.FindAssets("t:GameKitProjectDefinition");
            if (projectGuids.Length > 0)
            {
                GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(AssetDatabase.GUIDToAssetPath(projectGuids[0]));
                if (project != null)
                {
                    context.projectId = project.gameId;
                    context.displayName = project.displayName;
                    AddAssetIds(project.assetCatalog, context.assetIds);
                    AddTemplateIds(project.templateLibrary, context.templateIds);
                }
            }
            AddSkillPaths(context.skills);
            GameKitValidationReport report = GameKitProjectValidator.ValidateQualityGate();
            if (report != null)
            {
                for (int i = 0; i < report.issues.Count; i++)
                {
                    if (report.issues[i].severity == GameKitValidationSeverity.Error) context.validationErrors.Add(report.issues[i].message);
                    else context.validationWarnings.Add(report.issues[i].message);
                }
            }
            File.WriteAllText(ExportPath, JsonUtility.ToJson(context, true));
            AssetDatabase.ImportAsset(ExportPath);
            Debug.Log("[GameKit][AI] Project context exported to " + ExportPath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<TextAsset>(ExportPath);
        }

        private static TextAsset LoadPackageManifest()
        {
            string[] paths = AssetDatabase.GetAllAssetPaths();
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (path.EndsWith("GameKit/package.json", StringComparison.OrdinalIgnoreCase)) return AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            }
            return null;
        }

        private static void AddAssetIds(AssetCatalog catalog, List<string> target)
        {
            if (catalog == null || catalog.entries == null) return;
            for (int i = 0; i < catalog.entries.Count; i++) if (catalog.entries[i] != null && !string.IsNullOrEmpty(catalog.entries[i].id)) target.Add(catalog.entries[i].id);
        }

        private static void AddTemplateIds(TemplateLibrary library, List<string> target)
        {
            if (library == null || library.templates == null) return;
            for (int i = 0; i < library.templates.Count; i++) if (library.templates[i] != null && !string.IsNullOrEmpty(library.templates[i].id)) target.Add(library.templates[i].id);
        }

        private static void AddSkillPaths(List<string> target)
        {
            string[] paths = AssetDatabase.GetAllAssetPaths();
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (path.EndsWith("SKILL.md", StringComparison.OrdinalIgnoreCase)) target.Add(path);
            }
            if (target.Count == 0) target.Add("Skills/README_FA.md");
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
