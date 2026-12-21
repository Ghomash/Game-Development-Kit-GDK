#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    [InitializeOnLoad]
    internal static class GameKitTemplatePlaySuite
    {
        private const string StateKey = "GDK.TemplatePlaySuite";
        private const string Folder = GameKitAssetScanner.Root + "/Templates";
        private const string ReportPath = GameKitAssetScanner.Root + "/TemplatePlayModeReport.json";

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        private sealed class Check
        {
            public string path;
            public string status = "pending";
            public string message;
        }

        [Serializable]
        private sealed class RunState
        {
            public string status = "running";
            public SceneEntry[] previous;
            public Check[] scenes;
            public int index;
            public bool leavingPlay;
            public long deadline;
        }

        static GameKitTemplatePlaySuite()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Templates/Run Template Play Mode Checks")]
        public static void StartChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before running template Play Mode checks.");
                return;
            }
            string[] pickups = AssetDatabase.IsValidFolder(Folder)
                ? AssetDatabase.FindAssets("t:SceneAsset", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).ToArray()
                : Array.Empty<string>();
            string shop = GameKitShopTrialBuilder.ScenePath;
            string[] paths = AssetDatabase.LoadAssetAtPath<SceneAsset>(shop) != null
                ? pickups.Concat(new[] { shop }).ToArray()
                : pickups;

            var state = new RunState
            {
                previous = setup.Select(entry => new SceneEntry
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray(),
                scenes = paths.OrderBy(path => path, StringComparer.Ordinal)
                    .Select(path => new Check { path = path }).ToArray()
            };
            if (state.scenes.Length == 0)
            {
                Debug.LogError("Build the template scenes first.");
                return;
            }
            EditorApplication.update += Tick;
            BeginScene(state);
        }

        private static void BeginScene(RunState state)
        {
            Check check = state.scenes[state.index];
            try
            {
                bool isShop = check.path == GameKitShopTrialBuilder.ScenePath;
                if (!isShop)
                {
                    AiGatewayResult preflight = GameKitAiGateway.ValidatePickupScene(check.path);
                    if (preflight.status != "success")
                        throw new InvalidOperationException(string.Join(" ", preflight.validation.errors));
                }

                Scene opened = EditorSceneManager.OpenScene(check.path, OpenSceneMode.Single);
                if (isShop)
                {
                    ShopTrial[] shops = opened.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<ShopTrial>(true)).ToArray();
                    if (shops.Length != 1 || !shops[0].IsConfigured)
                        throw new InvalidOperationException("The saved shop must contain one configured ShopTrial.");
                }
                state.leavingPlay = false;
                state.deadline = DateTime.UtcNow.AddSeconds(90).Ticks;
                Store(state);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { CompleteScene(state, false, exception.Message); }
        }

        private static void Tick()
        {
            string json = global::UnityEditor.SessionState.GetString(StateKey, "");
            if (string.IsNullOrEmpty(json)) return;
            RunState state = JsonUtility.FromJson<RunState>(json);
            if (state.leavingPlay)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                state.index++;
                if (state.index < state.scenes.Length) BeginScene(state);
                else Finish(state);
                return;
            }
            if (DateTime.UtcNow.Ticks > state.deadline)
            {
                CompleteScene(state, false, "Timed out waiting for the template to initialize.");
                return;
            }
            if (!EditorApplication.isPlaying) return;

            try
            {
                if (state.scenes[state.index].path == GameKitShopTrialBuilder.ScenePath)
                {
                    ShopTrial[] shops = UnityEngine.Object.FindObjectsByType<ShopTrial>(FindObjectsSortMode.None);
                    if (shops.Length > 1) throw new InvalidOperationException("Expected one active ShopTrial.");
                    if (shops.Length == 0 || !shops[0].IsReady) return;
                    bool passed = shops[0].RunPurchaseCheck(out string detail);
                    CompleteScene(state, passed, detail);
                    return;
                }
                PickupDemo[] demos = UnityEngine.Object.FindObjectsByType<PickupDemo>(FindObjectsSortMode.None);
                if (demos.Length > 1) throw new InvalidOperationException("Expected one active PickupDemo.");
                if (demos.Length == 0 || !demos[0].IsReady) return;
                GameKitPickupPlayCheck.VerifyPickup(demos[0]);
                CompleteScene(state, true, "Pickup count, repeat protection, sound, effect and completion verified.");
            }
            catch (Exception exception) { CompleteScene(state, false, exception.Message); }
        }

        private static void CompleteScene(RunState state, bool passed, string message)
        {
            Check check = state.scenes[state.index];
            check.status = passed ? "passed" : "failed";
            check.message = message;
            state.leavingPlay = true;
            Store(state);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }

        private static void Store(RunState state) => global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));

        private static void Finish(RunState state)
        {
            EditorApplication.update -= Tick;
            global::UnityEditor.SessionState.EraseString(StateKey);
            state.status = state.scenes.All(scene => scene.status == "passed") ? "passed_play_mode" : "failed";
            try
            {
                EditorSceneManager.RestoreSceneManagerSetup(state.previous.Select(entry => new SceneSetup
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray());
            }
            finally
            {
                File.WriteAllText(ReportPath, JsonUtility.ToJson(state, true));
                AssetDatabase.ImportAsset(ReportPath);
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath));
            }
        }
    }
}
#endif
