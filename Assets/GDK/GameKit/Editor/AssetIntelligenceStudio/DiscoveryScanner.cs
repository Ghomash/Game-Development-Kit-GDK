#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // Discovery only. No rendering, asset writes, prefab instantiation, model calls or dependency traversal.
    public sealed class DiscoveryScanner
    {
        readonly DiscoveryState draft;
        readonly ScanScope scope;
        readonly string[] paths;
        readonly Dictionary<string, List<DiscoveryRecord>> previous;
        readonly Dictionary<string, DiscoveryRecord> records;
        readonly int revision;
        int cursor;
        public int Total => paths.Length;
        public int Processed => cursor;
        public DiscoveryState Result { get; private set; }

        public DiscoveryScanner(DiscoveryState state, bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Scan in Edit Mode.");
            draft = DiscoveryStore.Copy(state);
            scope = draft.scopes[draft.activeScope];
            DiscoveryScopePolicy.Validate(scope);
            revision = GdkLocalAssetImportNotice.Revision;
            paths = AssetDatabase.FindAssets("", scope.includes.ToArray()).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => DiscoveryScopePolicy.Allows(scope, p) && !AssetDatabase.IsValidFolder(p))
                .Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
            records = draft.records.ToDictionary(x => x.objectKey, StringComparer.Ordinal);
            previous = force ? new Dictionary<string, List<DiscoveryRecord>>() :
                draft.records.Where(r => r.availability == "discovered")
                    .GroupBy(r => r.path).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            foreach (var r in draft.records) r.active = false;
            draft.issues.Clear();
            draft.reusedPaths = 0;
            draft.scannedPaths = 0;
        }

        public bool Step()
        {
            if (Result != null) return true;
            if (EditorApplication.isPlayingOrWillChangePlaymode || GdkLocalAssetImportNotice.Revision != revision)
                throw new InvalidOperationException("Project changed during scan. Previous complete scan retained; scan again.");
            if (cursor < paths.Length) { Process(paths[cursor++]); return false; }
            var issuePaths = new HashSet<string>(draft.issues.Select(i => i.path), StringComparer.Ordinal);
            foreach (var r in records.Values.Where(r => !r.active))
            {
                var current = AssetDatabase.GUIDToAssetPath(r.guid);
                r.availability = string.IsNullOrEmpty(current) ? "missing" :
                    !DiscoveryScopePolicy.Allows(scope, current) ? "out_of_scope" :
                    issuePaths.Contains(current) ? "scan_error" : "not_discovered";
            }
            draft.records = records.Values.OrderBy(r => r.path, StringComparer.Ordinal).ThenBy(r => r.objectKey, StringComparer.Ordinal).ToList();
            var activeKeys = new HashSet<string>(draft.records.Where(r => r.active).Select(r => r.objectKey));
            draft.selectedKeys = draft.selectedKeys.Where(activeKeys.Contains).Distinct().ToList();
            draft.lastScanUtc = DateTime.UtcNow.ToString("o");
            draft.lastScopeSignature = DiscoveryScopePolicy.Signature(scope);
            Result = draft;
            return true;
        }

        void Process(string path)
        {
            try {
                var guid = AssetDatabase.AssetPathToGUID(path);
                var hash = AssetDatabase.GetAssetDependencyHash(path).ToString();
                var fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
                long bytes = File.Exists(fullPath) ? new FileInfo(fullPath).Length : 0;
                if (previous.TryGetValue(path, out var cached) &&
                    cached.All(r => r.guid == guid && r.dependencyHash == hash && r.fileBytes == bytes))
                {
                    foreach (var r in cached) { r.active = true; r.availability = "discovered"; }
                    draft.reusedPaths++;
                    return;
                }
                var deps = AssetDatabase.GetDependencies(path, false).Where(p => p != path).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
                var all = AssetDatabase.LoadAllAssetsAtPath(path);
                var fresh = new List<DiscoveryRecord>();
                var seen = new HashSet<string>();
                foreach (var obj in all)
                {
                    if (obj == null || obj is Component) continue;
                    var record = Inspect(obj, path, hash, bytes, deps);
                    if (seen.Add(record.objectKey)) fresh.Add(record);
                }
                if (fresh.Count == 0) throw new InvalidDataException("No addressable Unity object found.");
                foreach (var r in fresh) records[r.objectKey] = r;
                draft.scannedPaths++;
            } catch (Exception ex) { draft.issues.Add(new ScanIssue { path = path, message = ex.GetType().Name + ": " + ex.Message }); }
        }

        static DiscoveryRecord Inspect(Object obj, string path, string hash, long bytes, List<string> deps)
        {
            string key = GameKitAssetScanner.ObjectKeyOf(obj);
            if (string.IsNullOrEmpty(key)) throw new InvalidDataException("Unity object has no GUID/local ID: " + obj.name);
            var sep = key.IndexOf(':');
            var r = new DiscoveryRecord {
                objectKey = key, guid = key.Substring(0, sep), localId = key.Substring(sep + 1),
                path = path, name = obj.name, unityType = obj.GetType().FullName,
                extension = Path.GetExtension(path).ToLowerInvariant(), subAsset = AssetDatabase.IsSubAsset(obj),
                fileBytes = bytes, dependencyHash = hash, dependencies = new List<string>(deps), active = true
            };
            r.category = Category(obj);
            if (obj is Sprite s) { r.width = Mathf.RoundToInt(s.rect.width); r.height = Mathf.RoundToInt(s.rect.height); }
            else if (obj is Texture t) { r.width = t.width; r.height = t.height; }
            if (obj is AudioClip audio) { r.audioSeconds = audio.length; r.audioChannels = audio.channels; r.audioFrequency = audio.frequency; }
            if (obj is AnimationClip clip) r.animationSeconds = clip.length;
            if (obj is GameObject go)
            {
                // Inspect persistent object components; never instantiate the prefab or run its scripts.
                var components = go.GetComponentsInChildren<Component>(true);
                r.components = components.Where(x => x != null).Select(x => x.GetType().FullName)
                    .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (components.Any(x => x is ParticleSystem)) { r.roles.Add("Particle System"); r.roles.Add("VFX"); }
                if (r.components.Contains("UnityEngine.VFX.VisualEffect") && !r.roles.Contains("VFX")) r.roles.Add("VFX");
                if (components.Any(x => x is RectTransform || x is Canvas)) r.roles.Add("UI");
                if (components.Any(x => x is MeshRenderer || x is SkinnedMeshRenderer)) r.roles.Add("3D");
                if (components.Any(x => x is SpriteRenderer)) r.roles.Add("2D");
                if (components.Any(x => x is Animator || x is Animation)) r.roles.Add("Animated");
                if (components.Any(x => x is AudioSource)) r.roles.Add("Audio");
                if (components.Any(x => x == null)) r.roles.Add("Missing Script");
            }
            return r;
        }

        public static string Category(Object obj)
        {
            if (obj is Sprite) return "Sprite";
            if (obj is Texture) return "Texture";
            if (obj is SpriteAtlas) return "Sprite Atlas";
            if (obj is GameObject go)
            {
                var kind = PrefabUtility.GetPrefabAssetType(go);
                return kind == PrefabAssetType.Model ? "3D Model" : kind == PrefabAssetType.Variant ? "Prefab Variant" : "Prefab";
            }
            if (obj is Mesh) return "Mesh";
            if (obj is AudioClip) return "Audio";
            if (obj is Material) return "Material";
            if (obj is Shader) return "Shader";
            if (obj is AnimationClip) return "Animation";
            if (obj is RuntimeAnimatorController) return "Animator Controller";
            if (obj is Font || obj.GetType().FullName == "TMPro.TMP_FontAsset") return "Font";
            if (obj is MonoScript) return "Script";
            if (obj is SceneAsset) return "Scene";
            if (obj.GetType().FullName == "UnityEngine.VFX.VisualEffectAsset") return "VFX Graph";
            if (obj is ScriptableObject) return "Scriptable Object";
            return "Other";
        }

        public static Object Resolve(DiscoveryRecord record)
        {
            var path = AssetDatabase.GUIDToAssetPath(record.guid);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(o =>
                o != null && GameKitAssetScanner.ObjectKeyOf(o) == record.objectKey);
        }
    }
}
#endif
