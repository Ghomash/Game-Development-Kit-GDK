#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // A discovered object is not always something a renderer can instantiate directly.
    // Prefab/model files expose their child GameObjects and Meshes as separate addressable
    // objects, so the exact record identity must be resolved into a renderable target:
    // the main asset root plus the hierarchy path that represents the selected object.
    public sealed class PreviewTarget
    {
        public Object asset;          // exact resolved object (the record identity)
        public string objectKey = ""; // discovery identity of the selected record
        public GameObject root;       // main prefab/model root to instantiate; null = calibration only
        public string focusPath = ""; // hierarchy path inside root; empty = whole root
        public string key = "";       // rendered-target identity used by the preview fingerprint
        public string note = "";      // evidence note appended to the receipt
    }

    // Single source of truth for generator order and coverage, shared by the job and the UI preflight.
    internal static class PreviewGenerators
    {
        public static readonly IAssetPreviewGenerator[] All =
        {
            new SpriteImageGenerator(), new SpriteAtlasImageGenerator(), new TextureImageGenerator(),
            new AudioImageGenerator(), new AnimationImageGenerator(), new SceneImageGenerator()
        };
    }

    internal static class PreviewTargetResolver
    {
        public static PreviewTarget Resolve(DiscoveryRecord record, Object asset)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (asset == null) throw new PreviewUnsupportedException("Exact object no longer resolves.");
            var target = new PreviewTarget { asset = asset, objectKey = record.objectKey };

            if (asset is GameObject selected)
            {
                var main = AssetDatabase.LoadMainAssetAtPath(record.path);
                if (!(main is GameObject root))
                    throw new PreviewUnsupportedException("Selected GameObject is not part of a main prefab/model asset.");
                target.root = root;
                if (main != selected)
                {
                    var path = PathOf(selected.transform, root.transform);
                    if (string.IsNullOrEmpty(path))
                        throw new PreviewUnsupportedException("Selected GameObject is not inside the main asset hierarchy.");
                    target.focusPath = path;
                    target.key = path;
                    target.note = " Rendered inside its main prefab/model root at '" + path + "'.";
                }
                return target;
            }

            if (asset is Mesh mesh)
            {
                // A model file exposes its meshes as sub-assets. Rendering the containing model
                // is far more useful than a neutral-material calibration of the bare mesh.
                if (AssetDatabase.LoadMainAssetAtPath(record.path) is GameObject root)
                {
                    var user = FindMeshUser(root.transform, mesh);
                    target.root = root;
                    target.focusPath = user == null ? "" : PathOf(user, root.transform);
                    target.key = target.focusPath;
                    target.note = user == null
                        ? " Mesh sub-asset of a model; the containing model is rendered."
                        : " Mesh sub-asset rendered through the model part that uses it.";
                }
                return target;
            }

            return target;
        }

        static string PathOf(Transform child, Transform root)
        {
            if (child == null || root == null) return "";
            if (child == root) return "";
            return AnimationUtility.CalculateTransformPath(child, root);
        }

        static Transform FindMeshUser(Transform root, Mesh mesh)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    if (skinned.sharedMesh == mesh) return renderer.transform;
                }
                else if (renderer is MeshRenderer)
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh == mesh) return renderer.transform;
                }
            }
            return null;
        }
    }

    // Cheap preflight used by the UI so unsupported objects are visible before a queue runs.
    internal static class PreviewSupport
    {
        public static string Explain(DiscoveryRecord record, Object asset)
            => Explain(record, asset, PreviewGenerators.All);

        public static string Explain(DiscoveryRecord record, Object asset, IAssetPreviewGenerator[] generators)
        {
            if (asset == null) return "Object no longer resolves; rescan the scope.";
            var generator = generators.FirstOrDefault(g => g.CanGenerate(asset));
            if (generator == null) return "No visual generator for " + asset.GetType().Name + ".";
            try
            {
                if (!(asset is AudioClip) && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    return "Graphics-enabled Unity Editor required.";
                var target = PreviewTargetResolver.Resolve(record, asset);
                if (target.root != null) PreviewPrefabPolicy.Validate(target.root);
                return null;
            }
            catch (PreviewUnsupportedException ex) { return ex.Message.Trim(); }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; }
        }
    }
}
#endif
