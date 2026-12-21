#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitAssetCatalogBuilder
    {
        private const string Folder = "Assets/GameKit/AI";
        private const string CatalogPath = Folder + "/AssetCatalog.asset";

        [MenuItem("Ghomash/GDK/Assets/Index/Build Asset Catalog")]
        public static void BuildAssetCatalog()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder(Folder);
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<AssetCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.entries.Clear();
            string[] paths = AssetDatabase.GetAllAssetPaths();
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i].Replace("\\", "/");
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (path == CatalogPath || path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null || !IsCatalogCandidate(path, asset)) continue;
                catalog.entries.Add(CreateMetadata(path, asset));
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][AssetCatalog] Built " + catalog.entries.Count + " entries at " + CatalogPath);
            Selection.activeObject = catalog;
        }

        private static AssetMetadata CreateMetadata(string path, UnityEngine.Object asset)
        {
            string lower = path.ToLowerInvariant();
            AssetMetadata metadata = new AssetMetadata();
            metadata.id = "asset." + path.Substring("Assets/".Length).ToLowerInvariant().Replace("/", ".").Replace(" ", "_").Replace(".", ".");
            metadata.path = path;
            metadata.assetType = GetAssetType(path, asset);
            metadata.domain = InferDomain(lower);
            metadata.style = InferStyle(lower);
            metadata.platform = lower.Contains("mobile") ? "mobile" : "all";
            metadata.supports2D = lower.Contains("2d") || metadata.assetType == GdkAssetType.Sprite || metadata.assetType == GdkAssetType.Texture;
            metadata.supports3D = lower.Contains("3d") || metadata.assetType == GdkAssetType.Prefab || metadata.assetType == GdkAssetType.Material;
            metadata.poolable = metadata.assetType == GdkAssetType.Prefab && (metadata.domain == "vfx" || metadata.domain == "feedback");
            metadata.qualityScore = metadata.asset == null ? 0f : 1f;
            metadata.performanceScore = metadata.assetType == GdkAssetType.Audio || metadata.assetType == GdkAssetType.Texture ? 0.8f : 1f;
            string[] labels = AssetDatabase.GetLabels(asset);
            for (int i = 0; i < labels.Length; i++) AddUnique(metadata.tags, labels[i]);
            string[] tokens = Path.GetFileNameWithoutExtension(path).Split(new[] { '_', '-', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++) AddUnique(metadata.tags, tokens[i].ToLowerInvariant());
            AddUnique(metadata.tags, metadata.domain);
            AddUnique(metadata.tags, metadata.style);
            metadata.recommendedUse.Add(metadata.domain);
            metadata.asset = asset;
            return metadata;
        }

        private static bool IsCatalogCandidate(string path, UnityEngine.Object asset)
        {
            string lower = path.ToLowerInvariant();
            if (lower.Contains("/editor/") || lower.EndsWith(".cs") || lower.EndsWith(".asmdef") || lower.EndsWith(".dll")) return false;
            return asset is GameObject || asset is Material || asset is Shader || asset is Texture || asset is AudioClip || asset is ScriptableObject || asset is Font || asset is TMPro.TMP_FontAsset || lower.EndsWith(".unity");
        }

        private static GdkAssetType GetAssetType(string path, UnityEngine.Object asset)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return GdkAssetType.Scene;
            if (asset is GameObject) return GdkAssetType.Prefab;
            if (asset is Material) return GdkAssetType.Material;
            if (asset is Shader) return GdkAssetType.Shader;
            if (asset is Sprite) return GdkAssetType.Sprite;
            if (asset is Texture) return GdkAssetType.Texture;
            if (asset is AudioClip) return GdkAssetType.Audio;
            if (asset is Font || asset is TMPro.TMP_FontAsset) return GdkAssetType.Font;
            if (asset is ScriptableObject) return GdkAssetType.ScriptableObject;
            return GdkAssetType.Other;
        }

        private static string InferDomain(string path)
        {
            if (path.Contains("shader") || path.Contains("material")) return "graphics";
            if (path.Contains("vfx") || path.Contains("effect") || path.Contains("particle") || path.Contains("toon fx")) return "vfx";
            if (path.Contains("audio") || path.Contains("sound") || path.EndsWith(".wav") || path.EndsWith(".mp3")) return "audio";
            if (path.Contains("ui") || path.Contains("button") || path.Contains("panel") || path.Contains("gui")) return "ui";
            if (path.Contains("feedback") || path.Contains("feel")) return "feedback";
            if (path.Contains("scene")) return "scene";
            return "content";
        }

        private static string InferStyle(string path)
        {
            if (path.Contains("toon") || path.Contains("casual")) return "toon-casual";
            if (path.Contains("pixel")) return "pixel";
            if (path.Contains("realistic")) return "realistic";
            return "unclassified";
        }

        private static void AddUnique(List<string> list, string value) { if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value); }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            string name = Path.GetFileName(folder);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
