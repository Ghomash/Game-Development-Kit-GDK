#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // Explicit editor smoke test. Creates and removes only its own uniquely named fixture folder.
    public static class DiscoverySmokeCheck
    {
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Studio/Run Discovery Smoke Check")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the smoke check in Edit Mode.");
            var folderName = "GDKDiscoverySmoke_" + Guid.NewGuid().ToString("N");
            var root = "Assets/" + folderName;
            bool created = false;
            try
            {
                var policy = new ScanScope();
                policy.includes.Add("Assets/Test");
                policy.excludes.Add("Assets/Test/Excluded");
                Require(DiscoveryScopePolicy.Allows(policy, "Assets/Test/A.png"), "Included child rejected");
                Require(!DiscoveryScopePolicy.Allows(policy, "Assets/Testing/A.png"), "Sibling prefix escaped");
                Require(!DiscoveryScopePolicy.Allows(policy, "Assets/Test/Excluded/A.png"), "Exclusion ignored");
                Require(!DiscoveryScopePolicy.Allows(policy, "Assets/Test/../A.png"), "Traversal accepted");
                policy.includes.Add("Assets");
                Require(!DiscoveryScopePolicy.Allows(policy, "Assets/GDKGenerated/A.png"), "Generated output accepted");
                Require(!DiscoveryScopePolicy.Allows(policy, "Packages/Test/A.png"), "Package accepted");

                Require(!AssetDatabase.IsValidFolder(root), "Fixture root already exists");
                Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", folderName)), "Could not create fixture");
                created = true;
                AssetDatabase.CreateFolder(root, "Excluded");
                string path = root + "/clips.asset";
                var main = new AnimationClip { name = "Main clip" };
                AssetDatabase.CreateAsset(main, path);
                var sub = new AnimationClip { name = "Sub clip" };
                AssetDatabase.AddObjectToAsset(sub, path);
                AssetDatabase.CreateAsset(new AnimationClip { name = "Excluded clip" }, root + "/Excluded/no.asset");
                AssetDatabase.SaveAssetIfDirty(main);
                AssetDatabase.SaveAssetIfDirty(sub);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var initial = new DiscoveryState();
                initial.scopes[0].includes.Add(root);
                initial.scopes[0].excludes.Add(root + "/Excluded");
                var first = Complete(initial);
                var active = first.records.Where(r => r.active).ToArray();
                Require(first.issues.Count == 0, "Discovery reported issues");
                Require(active.Length == 2, "Expected main and sub-asset only");
                Require(active.All(r => r.category == "Animation" && r.path == path), "Wrong classification or scope");
                Require(active.Select(r => r.objectKey).Distinct().Count() == 2, "Duplicate object key");
                Require(active.Select(r => r.guid).Distinct().Count() == 1, "Expected shared GUID");
                Require(active.Any(r => r.subAsset), "Sub-asset missing");
                Require(initial.records.Count == 0, "Scan mutated original snapshot");
                first.selectedKeys.Add(active.First(r => r.subAsset).objectKey);
                var abandoned = new DiscoveryScanner(first, true);
                abandoned.Step();
                Require(first.records.Count == 2 && first.selectedKeys.Count == 1, "Abandoned scan changed snapshot");
                var second = Complete(first);
                Require(second.reusedPaths == 1 && second.scannedPaths == 0, "Cache not reused");
                Require(second.selectedKeys.SequenceEqual(first.selectedKeys), "Selection lost");
                var moved = root + "/renamed.asset";
                Require(AssetDatabase.MoveAsset(path, moved) == "", "Fixture move failed");
                var third = Complete(second);
                Require(third.records.Where(r => r.active).All(r => r.path == moved), "Rename not recorded");
                Require(third.selectedKeys.SequenceEqual(first.selectedKeys), "Identity did not survive move");
                Require(AssetDatabase.DeleteAsset(moved), "Fixture deletion failed");
                var fourth = Complete(third);
                Require(fourth.records.All(r => !r.active && r.availability == "missing"), "Missing history not retained");
                Require(fourth.selectedKeys.Count == 0, "Deleted object remained selected");
                Debug.Log("GDK Discovery smoke check PASS: scope, exclusion, identity, sub-assets, isolation, cache, rename, deletion.");
            }
            finally
            {
                if (created && !AssetDatabase.DeleteAsset(root))
                    Debug.LogWarning("Could not remove smoke fixture: " + root);
            }
        }

        static DiscoveryState Complete(DiscoveryState state)
        {
            var scanner = new DiscoveryScanner(state, false);
            while (!scanner.Step()) { }
            return scanner.Result;
        }
    }
}
#endif
