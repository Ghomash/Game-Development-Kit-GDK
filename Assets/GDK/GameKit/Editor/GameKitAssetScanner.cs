#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class AssetScanReport
    {
        public string schemaVersion = "1.3.0";
        public string generatedAt;
        public int skippedFileCount;
        public int reusedRecordCount;
        public long scanElapsedMilliseconds;
        public string projectRoot = "Assets";
        public List<AssetMetadata> assets = new List<AssetMetadata>();
        public List<string> duplicateGroups = new List<string>();
        public List<string> unusedAssets = new List<string>();
        public List<PackageCapability> packages = new List<PackageCapability>();
    }

    [Serializable]
    internal sealed class AssetScanReportWrapper
    {
        public AssetScanReport report;
    }

    public static class GameKitAssetScanner
    {
        internal const string Root = "Assets/GameKit/AI";
        internal const string CatalogPath = Root + "/AssetCatalog.asset";
        private const string ReportPath = Root + "/AssetScanReport.json";
        private const string ThumbnailRoot = Root + "/Thumbnails";

        [MenuItem("Ghomash/GDK/Assets/Index/Scan All Assets", priority = 20)]
        public static void ScanAllAssets() => ScanAssets("Assets");

        public static AssetScanReport ScanAssets(string scope)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            scope = Normalize(scope).TrimEnd('/');
            if ((scope != "Assets" && !IsProjectAsset(scope)) || !AssetDatabase.IsValidFolder(scope))
                throw new ArgumentException("Expected an existing folder under Assets.", nameof(scope));
            EnsureFolder(Root);
            EnsureFolder(ThumbnailRoot);
            AssetScanReport report = new AssetScanReport { generatedAt = DateTime.UtcNow.ToString("o"), projectRoot = scope };
            AssetCatalog previous = AssetDatabase.LoadAssetAtPath<AssetCatalog>(CatalogPath);
            var cachedByKey = new Dictionary<string, AssetMetadata>(StringComparer.Ordinal);
            if (previous != null && previous.entries != null)
            {
                for (int i = 0; i < previous.entries.Count; i++)
                {
                    AssetMetadata entry = previous.entries[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.objectKey)) cachedByKey[entry.objectKey] = entry;
                }
            }
            string[] paths = AssetDatabase.GetAllAssetPaths();
            HashSet<string> referenced = BuildReferencedSet(paths);
            Dictionary<string, List<string>> fingerprints = new Dictionary<string, List<string>>();
            // A folder scan keeps catalog entries outside the scope. Deleted files are dropped.
            if (previous != null && previous.entries != null && !string.Equals(scope, "Assets", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < previous.entries.Count; i++)
                {
                    AssetMetadata entry = previous.entries[i];
                    if (entry == null || string.IsNullOrEmpty(entry.path)) continue;
                    if (entry.path.StartsWith(scope + "/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!File.Exists(ToAbsolute(entry.path))) continue;
                    report.assets.Add(CopyEntry(entry, entry.referencedByProject));
                }
            }
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    string path = Normalize(paths[i]);
                    if (!IsProjectAsset(path) || path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) || AssetDatabase.IsValidFolder(path)) continue;
                    if (!path.StartsWith(scope + "/", StringComparison.OrdinalIgnoreCase)) continue;
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null) continue;
                    string scanFingerprint = "1.3.0:" + Application.unityVersion + ":" + ContentFingerprint(path);
                    bool isReferenced = referenced.Contains(path);
                    int initialCount = report.assets.Count;
                    // Match previous records by GUID + Local File ID, not by path. Rename and move keep the record.
                    AssetMetadata cachedMain;
                    string mainKey = ObjectKeyOf(asset);
                    if (IsSupported(path, asset) && !string.IsNullOrEmpty(mainKey)
                        && cachedByKey.TryGetValue(mainKey, out cachedMain) && cachedMain.asset != null
                        && cachedMain.scanFingerprint == scanFingerprint && string.IsNullOrEmpty(cachedMain.inspectionError))
                    {
                        report.assets.Add(CopyEntry(cachedMain, isReferenced));
                        report.reusedRecordCount++;
                    }
                    else if (IsSupported(path, asset))
                    {
                        report.assets.Add(Inspect(path, asset, isReferenced));
                    }
                    if (asset is Texture || asset is GameObject || asset is Sprite)
                    {
                        foreach (UnityEngine.Object child in AssetDatabase.LoadAllAssetsAtPath(path))
                        {
                            if (child == null || child == asset || !(child is Sprite || child is AnimationClip)) continue;
                            AssetMetadata cachedChild;
                            string childKey = ObjectKeyOf(child);
                            if (!string.IsNullOrEmpty(childKey) && cachedByKey.TryGetValue(childKey, out cachedChild)
                                && cachedChild.asset != null && cachedChild.scanFingerprint == scanFingerprint
                                && string.IsNullOrEmpty(cachedChild.inspectionError))
                            {
                                report.assets.Add(CopyEntry(cachedChild, isReferenced));
                                report.reusedRecordCount++;
                            }
                            else
                            {
                                report.assets.Add(Inspect(path, child, isReferenced));
                            }
                        }
                    }
                    for (int entryIndex = initialCount; entryIndex < report.assets.Count; entryIndex++)
                        report.assets[entryIndex].scanFingerprint = scanFingerprint;
                    if (report.assets.Count == initialCount) { report.skippedFileCount++; continue; }
                    if (asset == null) continue;
                    string fingerprint = Fingerprint(path, asset);
                    if (!string.IsNullOrEmpty(fingerprint))
                    {
                        if (!fingerprints.ContainsKey(fingerprint)) fingerprints.Add(fingerprint, new List<string>());
                        fingerprints[fingerprint].Add(path);
                    }
                    if (i % 25 == 0) EditorUtility.DisplayProgressBar("GDK Asset Scanner", path, (float)i / paths.Length);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            foreach (KeyValuePair<string, List<string>> pair in fingerprints)
            {
                if (pair.Value.Count < 2) continue;
                string group = string.Join("|", pair.Value.ToArray());
                report.duplicateGroups.Add(group);
                for (int i = 0; i < report.assets.Count; i++) if (pair.Value.Contains(report.assets[i].path)) report.assets[i].duplicateCandidate = true;
            }
            for (int i = 0; i < report.assets.Count; i++)
            {
                AssetMetadata item = report.assets[i];
                if (!item.referencedByProject && item.assetType != GdkAssetType.ScriptableObject) { item.unusedCandidate = true; AddUnique(report.unusedAssets, item.path); }
            }
            report.packages = ScanPackages();
            report.scanElapsedMilliseconds = timer.ElapsedMilliseconds;
            WriteReport(report);
            BuildCatalog(report.assets);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][AssetScanner] Scanned " + report.assets.Count + " assets, " + report.duplicateGroups.Count + " duplicate groups, " + report.unusedAssets.Count + " assets without a detected static reference.");
            return report;
        }

        [MenuItem("Ghomash/GDK/Assets/Index/Build Asset Manifest", priority = 21)]
        public static void BuildManifest()
        {
            if (!File.Exists(ToAbsolute(ReportPath))) ScanAllAssets();
            TextAsset report = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            if (report == null) return;
            string manifestPath = Root + "/AssetManifest.json";
            File.WriteAllText(ToAbsolute(manifestPath), report.text, Encoding.UTF8);
            AssetDatabase.ImportAsset(manifestPath);
            Debug.Log("[GameKit][AssetScanner] Manifest written to " + manifestPath);
        }

        public static AssetMetadata InspectAsset(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            UnityEngine.Object asset;
            int separator = path.IndexOf(':');
            if (separator > 0 && long.TryParse(path.Substring(separator + 1), out long localId))
            {
                string guid = path.Substring(0, separator);
                path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) return null;
                asset = AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(candidate =>
                    candidate != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out string candidateGuid, out long candidateId)
                        && candidateGuid == guid && candidateId == localId);
            }
            else asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null || !IsProjectAsset(path)) return null;
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(CatalogPath);
            AssetMetadata cached = catalog?.entries.Find(item => item.asset == asset);
            return Inspect(path, asset, cached != null && cached.referencedByProject);
        }

        /// <summary>Inspect all import objects in one asset file without rebuilding the shared catalog.</summary>
        public static IReadOnlyList<AssetMetadata> InspectFileObjects(string path)
        {
            if (string.IsNullOrEmpty(path) || !IsProjectAsset(path) || AssetDatabase.IsValidFolder(path))
                return Array.Empty<AssetMetadata>();

            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(CatalogPath);
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .Where(asset => asset != null)
                .Select(asset => Inspect(path, asset, catalog != null &&
                    catalog.entries.Exists(entry => entry != null && entry.asset == asset && entry.referencedByProject), createPreview: false))
                .ToArray();
        }

        private static AssetMetadata Inspect(string path, UnityEngine.Object asset, bool referenced, bool createPreview = true)
        {
            string lower = path.ToLowerInvariant();
            AssetMetadata m = new AssetMetadata();
            m.id = "asset." + path.Substring("Assets/".Length).ToLowerInvariant().Replace("/", ".").Replace(" ", "_");
            m.asset = asset;
            m.path = path;
            m.guid = AssetDatabase.AssetPathToGUID(path);
            m.schemaVersion = "1.3.0";
            m.objectName = asset.name;
            m.contentFingerprint = ContentFingerprint(path);
            m.isSubAsset = AssetDatabase.IsSubAsset(asset);
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId))
            {
                m.guid = guid;
                m.localFileId = localId;
                m.objectKey = guid + ":" + localId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (m.isSubAsset) m.id += ":" + localId;
            }
            // File-level identity (main asset) so several Sprites from one Texture share manual file data.
            UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(path);
            if (mainAsset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mainAsset, out string fileGuid, out long fileLocalId))
            {
                m.fileGuid = fileGuid;
                m.fileObjectKey = fileGuid + ":" + fileLocalId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            AddUnique(m.tags, asset.name.ToLowerInvariant());
            m.fileExtension = Path.GetExtension(path).ToLowerInvariant();
            string absolute = ToAbsolute(path);
            m.fileSizeBytes = File.Exists(absolute) ? new FileInfo(absolute).Length : 0;
            m.assetType = GetAssetType(path, asset);
            m.domain = InferDomain(lower);
            m.style = InferStyle(lower);
            m.platform = lower.Contains("mobile") ? "mobile" : "all";
            m.supports2D = m.assetType == GdkAssetType.Sprite || m.assetType == GdkAssetType.Texture || lower.Contains("2d");
            m.supports3D = m.assetType == GdkAssetType.Prefab || m.assetType == GdkAssetType.PrefabVariant || m.assetType == GdkAssetType.Model || m.assetType == GdkAssetType.Material || lower.Contains("3d");
            m.poolable = m.assetType == GdkAssetType.Prefab && (m.domain == "vfx" || m.domain == "feedback" || lower.Contains("projectile"));
            m.referencedByProject = referenced;
            m.license = InferLicense(path);
            m.licenseSource = InferLicenseSource(path);
            AddTokens(m, path);
            foreach (string dependency in AssetDatabase.GetDependencies(path, false)) if (dependency != path) AddUnique(m.dependencies, dependency);
            if (m.assetType == GdkAssetType.Prefab || m.assetType == GdkAssetType.PrefabVariant) InspectPrefab(m);
            if (asset is Sprite sprite)
            {
                m.spriteRect = sprite.rect;
                m.previewDimensions.Add(sprite.rect.width + "x" + sprite.rect.height);
            }
            Texture texture = asset as Texture;
            if (texture != null) m.previewDimensions.Add(texture.width + "x" + texture.height);
            if (createPreview && NeedsPreview(asset))
                m.thumbnailPath = CreateThumbnail(m, asset);
            if (asset is AudioClip audio)
            {
                m.audioSeconds = audio.length;
                m.audioChannels = audio.channels;
                m.audioFrequency = audio.frequency;
            }
            m.qualityScore = ScoreQuality(m);
            m.performanceScore = ScorePerformance(m);
            return m;
        }

        private static void InspectPrefab(AssetMetadata m)
        {
            GameObject instance = null;
            try
            {
                instance = PrefabUtility.LoadPrefabContents(m.path);
                Component[] components = instance.GetComponentsInChildren<Component>(true);
                m.prefabComponentCount = components.Length;
                for (int i = 0; i < components.Length; i++)
                {
                    Component component = components[i];
                    if (component == null)
                    {
                        AddUnique(m.referenceEvidence, "Missing script in prefab hierarchy");
                        continue;
                    }
                    var property = new SerializedObject(component).GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        UnityEngine.Object target = property.objectReferenceValue;
                        if (target == null || !EditorUtility.IsPersistent(target)) continue;
                        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string targetGuid, out long targetId)) continue;
                        AddUnique(m.referenceEvidence, AnimationUtility.CalculateTransformPath(component.transform, instance.transform)
                            + "|" + component.GetType().FullName + "|" + property.propertyPath + "|" + targetGuid + ":" + targetId);
                    }
                    string name = components[i].GetType().Name;
                    AddUnique(m.components, name);
                    if (component is ParticleSystem particles)
                    {
                        AddUnique(m.vfxSystems, name);
                        m.loopsParticles |= particles.main.loop;
                    }
                    Animator animator = components[i] as Animator;
                    if (animator != null && animator.runtimeAnimatorController != null)
                        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips) if (clip != null) AddUnique(m.animationClips, clip.name);
                }
            }
            catch (Exception e) { m.inspectionError = e.Message; Debug.LogWarning("[GameKit][AssetScanner] Prefab inspection failed for " + m.path + ": " + e.Message); }
            finally { if (instance != null) PrefabUtility.UnloadPrefabContents(instance); }
        }

        internal static string ContentFingerprint(string path)
        {
            // Hash the file bytes, not the import hash: rename and move keep the same fingerprint,
            // so manual notes stay attached to the same GUID after a move.
            string absolute = ToAbsolute(path);
            if (File.Exists(absolute))
            {
                using (SHA1 sha = SHA1.Create())
                using (FileStream stream = File.OpenRead(absolute))
                    return Convert.ToBase64String(sha.ComputeHash(stream));
            }
            return AssetDatabase.GetAssetDependencyHash(path).ToString();
        }

        internal static string ObjectKeyOf(UnityEngine.Object asset)
        {
            if (asset == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId)) return string.Empty;
            return guid + ":" + localId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static AssetMetadata CopyEntry(AssetMetadata entry, bool referenced)
        {
            AssetMetadata copy = JsonUtility.FromJson<AssetMetadata>(JsonUtility.ToJson(entry));
            copy.asset = entry.asset;
            copy.referencedByProject = referenced;
            copy.duplicateCandidate = false;
            copy.unusedCandidate = false;
            if (entry.asset != null)
            {
                string currentPath = AssetDatabase.GetAssetPath(entry.asset);
                if (!string.IsNullOrEmpty(currentPath))
                {
                    copy.path = currentPath;
                    copy.guid = AssetDatabase.AssetPathToGUID(currentPath);
                }
                if (NeedsPreview(copy.asset) && (string.IsNullOrEmpty(copy.thumbnailPath) || !File.Exists(ToAbsolute(copy.thumbnailPath))))
                    copy.thumbnailPath = CreateThumbnail(copy, copy.asset);
            }
            return copy;
        }

        private static bool NeedsPreview(UnityEngine.Object asset) => asset is Texture || asset is Sprite || asset is GameObject;

        private static string CreateThumbnail(AssetMetadata metadata, UnityEngine.Object asset)
        {
            Texture2D preview = AssetPreview.GetAssetPreview(asset);
            if (preview == null || !preview.isReadable || string.IsNullOrEmpty(metadata.objectKey)) return string.Empty;
            string fileName = metadata.guid + "_" + metadata.localFileId + ".png";
            string output = ThumbnailRoot + "/" + fileName;
            byte[] bytes = preview.EncodeToPNG();
            if (bytes == null || bytes.Length == 0) return string.Empty;
            string absolute = ToAbsolute(output);
            if (!File.Exists(absolute) || !File.ReadAllBytes(absolute).SequenceEqual(bytes))
            {
                EnsureFolder(ThumbnailRoot);
                File.WriteAllBytes(absolute, bytes);
                AssetDatabase.ImportAsset(output);
            }
            return output;
        }

        private static void BuildCatalog(List<AssetMetadata> entries)
        {
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(CatalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<AssetCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            catalog.entries = entries;
            catalog.version = "2.0.0";
            EditorUtility.SetDirty(catalog);
        }

        private static void WriteReport(AssetScanReport report)
        {
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(ToAbsolute(ReportPath), json, Encoding.UTF8);
            AssetDatabase.ImportAsset(ReportPath);
        }

        private static HashSet<string> BuildReferencedSet(string[] paths)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = Normalize(paths[i]);
                if (!IsProjectAsset(path) || path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) || AssetDatabase.IsValidFolder(path)) continue;
                foreach (string dependency in AssetDatabase.GetDependencies(path, false)) if (dependency != path) result.Add(Normalize(dependency));
            }
            return result;
        }

        private static List<PackageCapability> ScanPackages()
        {
            List<PackageCapability> result = new List<PackageCapability>();
            string[] roots = AssetDatabase.FindAssets("t:DefaultAsset", new[] { "Assets/GDK/Plugins", "Assets/Plugins" });
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < roots.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(roots[i]);
                string[] parts = path.Split('/');
                if (parts.Length < 4) continue;
                string root = string.Join("/", parts.Take(4).ToArray());
                if (!seen.Add(root)) continue;
                PackageCapability p = new PackageCapability { packageId = parts[3].ToLowerInvariant(), displayName = parts[3], rootPath = root };
                p.capabilities.Add(InferDomain(root.ToLowerInvariant()));
                result.Add(p);
            }
            return result;
        }

        private static bool IsSupported(string path, UnityEngine.Object asset) => GetAssetType(path, asset) != GdkAssetType.Other;
        private static bool IsProjectAsset(string path)
        {
            return path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase);
        }
        private static string Normalize(string path) { return path.Replace("\\", "/"); }
        private static string ToAbsolute(string path) { return Path.Combine(Directory.GetCurrentDirectory(), path); }
        private static void AddUnique(List<string> list, string value) { if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value); }
        private static void AddTokens(AssetMetadata m, string path) { foreach (string token in Path.GetFileNameWithoutExtension(path).Split('_', '-', ' ')) AddUnique(m.tags, token.ToLowerInvariant()); AddUnique(m.tags, m.domain); AddUnique(m.tags, m.style); m.recommendedUse.Add(m.domain); }
        private static string Fingerprint(string path, UnityEngine.Object asset)
        {
            string absolute = ToAbsolute(path);
            if (File.Exists(absolute))
            {
                using (SHA1 sha = SHA1.Create()) using (FileStream stream = File.OpenRead(absolute)) return Convert.ToBase64String(sha.ComputeHash(stream));
            }
            string source = asset.GetType().FullName + ":" + path;
            using (SHA1 sha = SHA1.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(source)));
        }
        private static float ScoreQuality(AssetMetadata m) { return m.prefabComponentCount > 0 || m.previewDimensions.Count > 0 ? 1f : 0.7f; }
        private static float ScorePerformance(AssetMetadata m) { if (m.vfxSystems.Count > 4) return 0.55f; if (m.dependencies.Count > 20) return 0.65f; return 0.9f; }
        private static string InferLicense(string path) { string lower = path.ToLowerInvariant(); if (lower.Contains("feel") || lower.Contains("dotween") || lower.Contains("sirenix")) return "third-party"; return "project-authored-or-unclassified"; }
        private static string InferLicenseSource(string path) { string lower = path.ToLowerInvariant(); if (lower.Contains("feel")) return "More Mountains Feel"; if (lower.Contains("dotween")) return "Demigiant DOTween"; if (lower.Contains("sirenix")) return "Sirenix Odin Inspector"; return string.Empty; }
        private static GdkAssetType GetAssetType(string path, UnityEngine.Object asset) { if (path.EndsWith(".unity")) return GdkAssetType.Scene; if (asset is GameObject gameObject)
            {
                switch (PrefabUtility.GetPrefabAssetType(gameObject))
                {
                    case PrefabAssetType.Model: return GdkAssetType.Model;
                    case PrefabAssetType.Variant: return GdkAssetType.PrefabVariant;
                    case PrefabAssetType.Regular: return GdkAssetType.Prefab;
                    default: return GdkAssetType.Other;
                }
            }
            if (path.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase)) return GdkAssetType.PackageArchive;
            if (asset is UnityEngine.U2D.SpriteAtlas) return GdkAssetType.SpriteAtlas;
            if (asset is RuntimeAnimatorController) return GdkAssetType.AnimatorController;
            if (asset is AnimationClip) return GdkAssetType.Animation;
            if (asset is MonoScript) return GdkAssetType.Script; if (asset is Material) return GdkAssetType.Material; if (asset is Shader) return GdkAssetType.Shader; if (asset is Sprite) return GdkAssetType.Sprite; if (asset is Texture) return GdkAssetType.Texture; if (asset is AudioClip) return GdkAssetType.Audio; if (asset is Font) return GdkAssetType.Font; if (asset is ScriptableObject) return GdkAssetType.ScriptableObject; return GdkAssetType.Other; }
        private static string InferDomain(string path) { if (path.Contains("shader") || path.Contains("material")) return "graphics"; if (path.Contains("vfx") || path.Contains("effect") || path.Contains("particle") || path.Contains("feel")) return "vfx"; if (path.Contains("audio") || path.Contains("sound")) return "audio"; if (path.Contains("ui") || path.Contains("button") || path.Contains("panel")) return "ui"; if (path.Contains("scene")) return "scene"; return "content"; }
        private static string InferStyle(string path) { if (path.Contains("toon") || path.Contains("casual")) return "toon-casual"; if (path.Contains("pixel")) return "pixel"; if (path.Contains("realistic")) return "realistic"; return "unclassified"; }
        private static void EnsureFolder(string folder) { if (AssetDatabase.IsValidFolder(folder)) return; string parent = Path.GetDirectoryName(folder).Replace("\\", "/"); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(folder)); }
    }
}
#endif
