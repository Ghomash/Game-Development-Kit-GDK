#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class GenerationEntry
    {
        public string path;
        public string action = "create";
        public string sha256;
        public string backupPath;
        public bool isDirectory;
    }

    [Serializable]
    public sealed class GenerationManifest
    {
        public string schemaVersion = "1.0.0";
        public string manifestId;
        public string createdUtc;
        public string status = "planned";
        public string request;
        public string recipeId;
        public string outputFolder;
        public bool approved;
        public string providerId;
        public List<GenerationEntry> entries = new List<GenerationEntry>();
    }

    [Serializable]
    public sealed class GenerationPlan
    {
        public string manifestId;
        public string outputFolder;
        public bool allowed;
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public List<GenerationEntry> entries = new List<GenerationEntry>();
        [NonSerialized] public List<string> contents = new List<string>();
    }

    [Serializable]
    public sealed class GenerationResult
    {
        public bool ok;
        public string manifestId;
        public string manifestPath;
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public List<string> createdFiles = new List<string>();
        public List<string> removedFiles = new List<string>();
    }

    /// <summary>
    /// Stage 16 safe generator. Every write needs an explicit approval flag, stays inside Assets/GameKit/Generated/,
    /// records a manifest and can be rolled back. Rollback only removes files the generator created.
    /// </summary>
    public static class GameKitSafeGenerator
    {
        public const string OutputRoot = "Assets/GameKit/Generated";
        public const string ManifestRoot = "Assets/GameKit/AI/GameBuilder";

        public static bool IsSafeOutputFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            string normalized = Normalize(folder).TrimEnd('/');
            if (normalized.Contains("..") || normalized.Contains(":") || normalized.Contains("\\") || normalized.Contains("//")) return false;
            if (!normalized.StartsWith(OutputRoot + "/", StringComparison.Ordinal)) return false;
            for (int i = 0; i < normalized.Length; i++)
                if (char.IsWhiteSpace(normalized[i])) return false;
            return true;
        }

        public static string ManifestPath(string manifestId)
        {
            return ManifestRoot + "/" + manifestId + ".json";
        }

        public static GenerationPlan DryRun(GameFeatureRecipe recipe, string outputFolder)
        {
            var plan = new GenerationPlan
            {
                manifestId = "gen_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                outputFolder = Normalize(outputFolder ?? string.Empty).TrimEnd('/')
            };
            PlanValidationResult validation = GameBuilderPlanValidator.Validate(recipe);
            plan.errors.AddRange(validation.errors);
            if (!IsSafeOutputFolder(plan.outputFolder))
                plan.errors.Add("Output folder must be a subfolder of " + OutputRoot + "/ and must not contain '..', ':', spaces or backslashes.");
            if (plan.errors.Count == 0)
            {
                plan.entries.Add(new GenerationEntry { path = plan.outputFolder + "/plan.md", action = "create" });
                plan.contents.Add("# Generation plan\n\nRecipe: " + recipe.id + "\n\nDescription: " + recipe.description + "\n\nRequest: " + recipe.description + "\n\nSteps: " + recipe.steps.Count + "\n");
                plan.entries.Add(new GenerationEntry { path = plan.outputFolder + "/recipe.json", action = "create" });
                plan.contents.Add(JsonUtility.ToJson(recipe, true));
                var seen = new HashSet<string>(StringComparer.Ordinal) { plan.entries[0].path, plan.entries[1].path };
                for (int i = 0; i < recipe.steps.Count; i++)
                {
                    GameFeatureStep step = recipe.steps[i];
                    if (step.type == GameFeatureStepType.InstallTemplate)
                    {
                        string path = plan.outputFolder + "/Templates/" + step.referenceId + ".installplan.json";
                        if (!seen.Add(path)) continue;
                        plan.entries.Add(new GenerationEntry { path = path, action = "create" });
                        plan.contents.Add("{\n  \"template\": \"" + step.referenceId + "\",\n  \"step\": \"" + step.id + "\",\n  \"status\": \"planned\",\n  \"note\": \"Install plan only. No prefab or scene was created by the safe generator.\"\n}\n");
                    }
                    else if (step.type == GameFeatureStepType.Configure)
                    {
                        string path = plan.outputFolder + "/Config/" + step.id + ".json";
                        if (!seen.Add(path)) continue;
                        plan.entries.Add(new GenerationEntry { path = path, action = "create" });
                        plan.contents.Add(step.configurationJson ?? "{}");
                    }
                }
                for (int i = 0; i < plan.entries.Count; i++)
                {
                    if (File.Exists(ToAbsolute(plan.entries[i].path)))
                        plan.errors.Add("Target file already exists: " + plan.entries[i].path);
                }
            }
            plan.allowed = plan.errors.Count == 0;
            return plan;
        }

        public static GenerationResult Apply(GameFeatureRecipe recipe, string outputFolder, bool approved, string providerId = "offline-keyword-v1")
        {
            var result = new GenerationResult();
            if (!approved)
            {
                result.errors.Add("Approval is required. Set approved=true only after the plan was reviewed.");
                return result;
            }
            GenerationPlan plan = DryRun(recipe, outputFolder);
            if (!plan.allowed)
            {
                result.errors.AddRange(plan.errors);
                result.manifestId = plan.manifestId;
                return result;
            }
            try
            {
                for (int i = 0; i < plan.entries.Count; i++)
                {
                    string absolute = ToAbsolute(plan.entries[i].path);
                    string directory = Path.GetDirectoryName(absolute);
                    if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                    File.WriteAllText(absolute, plan.contents[i], new UTF8Encoding(false));
                    plan.entries[i].sha256 = Hash(plan.contents[i]);
                    result.createdFiles.Add(plan.entries[i].path);
                }
                var manifest = new GenerationManifest
                {
                    manifestId = plan.manifestId,
                    createdUtc = DateTime.UtcNow.ToString("O"),
                    status = "applied",
                    request = recipe.description,
                    recipeId = recipe.id,
                    outputFolder = plan.outputFolder,
                    approved = true,
                    providerId = providerId,
                    entries = plan.entries
                };
                EnsureFolder(ManifestRoot);
                string manifestPath = ManifestPath(manifest.manifestId);
                File.WriteAllText(ToAbsolute(manifestPath), JsonUtility.ToJson(manifest, true), new UTF8Encoding(false));
                AssetDatabase.ImportAsset(manifestPath);
                AssetDatabase.Refresh();
                result.ok = true;
                result.manifestId = manifest.manifestId;
                result.manifestPath = manifestPath;
            }
            catch (Exception exception)
            {
                result.errors.Add("Apply failed: " + exception.Message);
                TryRollback(plan.manifestId, result);
            }
            return result;
        }

        public static GenerationResult Rollback(string manifestId)
        {
            var result = new GenerationResult { manifestId = manifestId };
            TryRollback(manifestId, result);
            return result;
        }

        private static void TryRollback(string manifestId, GenerationResult result)
        {
            if (string.IsNullOrWhiteSpace(manifestId) || manifestId.Contains("..") || manifestId.Contains("/") || manifestId.Contains("\\"))
            {
                result.errors.Add("Invalid manifest id.");
                return;
            }
            string manifestPath = ManifestPath(manifestId);
            if (!File.Exists(ToAbsolute(manifestPath)))
            {
                result.errors.Add("Manifest not found: " + manifestPath);
                return;
            }
            GenerationManifest manifest;
            try { manifest = JsonUtility.FromJson<GenerationManifest>(File.ReadAllText(ToAbsolute(manifestPath), Encoding.UTF8)); }
            catch (Exception exception) { result.errors.Add("Manifest is unreadable: " + exception.Message); return; }
            if (manifest == null || manifest.entries == null) { result.errors.Add("Manifest is empty."); return; }
            if (manifest.status != "applied" && manifest.status != "planned")
            {
                result.errors.Add("Manifest status is '" + manifest.status + "'. Rollback is only available for applied plans.");
                return;
            }
            if (!IsSafeOutputFolder(manifest.outputFolder))
            {
                result.errors.Add("Manifest output folder is outside the safe root: " + manifest.outputFolder);
                return;
            }
            for (int i = 0; i < manifest.entries.Count; i++)
            {
                GenerationEntry entry = manifest.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.path) || !entry.path.StartsWith(manifest.outputFolder + "/", StringComparison.Ordinal)) continue;
                if (entry.path.Contains("..")) continue;
                string absolute = ToAbsolute(entry.path);
                if (entry.action == "modify" && !string.IsNullOrEmpty(entry.backupPath) && File.Exists(ToAbsolute(entry.backupPath)))
                {
                    File.Copy(ToAbsolute(entry.backupPath), absolute, true);
                    result.removedFiles.Add(entry.path + " (restored)");
                }
                else if (File.Exists(absolute))
                {
                    File.Delete(absolute);
                    if (File.Exists(absolute + ".meta")) File.Delete(absolute + ".meta");
                    result.removedFiles.Add(entry.path);
                }
            }
            RemoveEmptyFolders(manifest.outputFolder);
            manifest.status = "rolledBack";
            File.WriteAllText(ToAbsolute(manifestPath), JsonUtility.ToJson(manifest, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(manifestPath);
            AssetDatabase.Refresh();
            result.ok = true;
            result.manifestPath = manifestPath;
        }

        private static void RemoveEmptyFolders(string folder)
        {
            string absolute = ToAbsolute(folder);
            if (!Directory.Exists(absolute)) return;
            string[] subfolders = Directory.GetDirectories(absolute);
            for (int i = 0; i < subfolders.Length; i++)
            {
                string sub = subfolders[i];
                if (Directory.GetFiles(sub).Length == 0 && Directory.GetDirectories(sub).Length == 0)
                {
                    Directory.Delete(sub);
                    string meta = sub + ".meta";
                    if (File.Exists(meta)) File.Delete(meta);
                }
            }
            if (Directory.GetFiles(absolute).Length == 0 && Directory.GetDirectories(absolute).Length == 0)
            {
                Directory.Delete(absolute);
                string meta = absolute + ".meta";
                if (File.Exists(meta)) File.Delete(meta);
            }
        }

        private static string Hash(string content)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(new UTF8Encoding(false).GetBytes(content))).Replace("-", string.Empty).ToLowerInvariant();
        }

        private static string Normalize(string path) { return (path ?? string.Empty).Replace("\\", "/"); }
        private static string ToAbsolute(string path) { return Path.Combine(Directory.GetCurrentDirectory(), path); }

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
