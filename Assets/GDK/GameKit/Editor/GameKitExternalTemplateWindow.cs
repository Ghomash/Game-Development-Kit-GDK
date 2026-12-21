#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal sealed class GameKitExternalTemplateWindow : EditorWindow
    {
        private DefaultAsset folder;
        private string query = "";
        private string sceneName = "ImportedCrystalTrial";
        private AudioClip sound;
        private GameObject effect;
        private AssetMetadata[] matches = Array.Empty<AssetMetadata>();
        private int selected;
        private string searchedScope;
        private string searchedQuery;
        private string status;

        [MenuItem("Ghomash/GDK/Samples & Demos/Imported Graphics Trial")]
        private static void Open() => GetWindow<GameKitExternalTemplateWindow>("Imported Graphics Trial");

        private void OnGUI()
        {
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Graphics folder", folder, typeof(DefaultAsset), false);
            query = EditorGUILayout.TextField("Sprite search", query);
            sound = (AudioClip)EditorGUILayout.ObjectField("Pickup sound", sound, typeof(AudioClip), false);
            effect = (GameObject)EditorGUILayout.ObjectField("Particle prefab", effect, typeof(GameObject), false);
            sceneName = EditorGUILayout.TextField("Scene name", sceneName);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Scan and search imported graphics")) Execute(Search);
                if (matches.Length > 0)
                {
                    selected = EditorGUILayout.Popup("Pickup Sprite", selected,
                        matches.Select(item => $"{item.objectName} | {item.path} | {item.localFileId}").ToArray());
                    if (GUILayout.Button("Preview")) Execute(() => Process(false));
                    if (GUILayout.Button("Build and verify")) Execute(() => Process(true));
                }
            }

            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
        }

        private void Execute(Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                status = exception.Message;
                Debug.LogError(status);
            }
        }

        private void Search()
        {
            matches = Array.Empty<AssetMetadata>();
            selected = 0;
            string scope = folder == null ? "" : AssetDatabase.GetAssetPath(folder);
            if (!scope.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsValidFolder(scope))
                throw new InvalidOperationException("Select the imported graphics folder under Assets.");
            if (string.IsNullOrWhiteSpace(query))
                throw new InvalidOperationException("Enter a Sprite description or name.");

            AiGatewayResult scan = GameKitAiGateway.ScanProject("Assets");
            if (scan.status == "error") throw new InvalidOperationException(scan.message);
            AiGatewayResult result = GameKitAiGateway.SearchAssets(query, 20, scope, "Sprite");
            if (result.status != "success") throw new InvalidOperationException(result.message);
            matches = result.assets.Where(asset => !string.IsNullOrEmpty(asset.objectKey)).ToArray();
            searchedScope = scope;
            searchedQuery = query;
            status = $"Found {matches.Length} matching Sprites.";
        }

        private void Process(bool build)
        {
            if (folder == null || AssetDatabase.GetAssetPath(folder) != searchedScope || query != searchedQuery)
                throw new InvalidOperationException("Search again after changing the folder or query.");
            if (string.IsNullOrEmpty(sceneName) || !sceneName.All(c => char.IsLetterOrDigit(c) || c == '_'))
                throw new InvalidOperationException("Use letters, digits or underscores for the scene name.");

            string scene = GameKitAssetScanner.Root + "/Templates/" + sceneName + ".unity";
            string[] keys = { matches[selected].objectKey, ObjectKey(sound), ObjectKey(effect) };
            AiGatewayResult preview = GameKitAiGateway.BuildPickupVariant(scene, false, keys[0], keys[1], keys[2], 3);
            Require(preview, "planned");
            if (!preview.assets.Select(asset => asset.objectKey).SequenceEqual(keys)
                || !preview.assets[0].path.StartsWith(searchedScope + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("The selected identities or graphics folder changed. Search again.");

            if (!build)
            {
                status = "Selected assets: " + string.Join(", ", preview.assets.Select(asset => asset.objectName));
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                Require(GameKitAiGateway.BuildPickupVariant(scene, true, keys[0], keys[1], keys[2], 3), "applied");

            var openScene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scene);
            if (openScene.IsValid() && openScene.isDirty)
                throw new InvalidOperationException("Save the existing scene before verifying it.");

            AiGatewayResult result = GameKitAiGateway.ValidatePickupScene(scene);
            Require(result, "success");
            var expected = Enumerable.Repeat(keys[0], 3).Concat(keys.Skip(1));
            if (result.pickupCount != 3 || !result.boundAssetKeys.SequenceEqual(expected)
                || !preview.assets.All(asset => result.dependencies.Contains(asset.path)))
                throw new InvalidOperationException("The saved scene does not match the selected assets. Choose a new scene name.");

            string report = GameKitAssetScanner.Root + "/ImportedTemplateVerification.json";
            result.status = "passed_edit_mode";
            File.WriteAllText(report, JsonUtility.ToJson(result, true));
            AssetDatabase.ImportAsset(report);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene));
            status = $"Verified {scene}. Evidence saved to {report}.";
        }

        private static string ObjectKey(UnityEngine.Object asset)
        {
            if (asset == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id))
                throw new InvalidOperationException("Assign a project AudioClip and particle prefab.");
            return guid + ":" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void Require(AiGatewayResult result, string expected)
        {
            if (result.status != expected)
                throw new InvalidOperationException(result.message + " " + string.Join(" ", result.validation.errors));
        }
    }
}
#endif
