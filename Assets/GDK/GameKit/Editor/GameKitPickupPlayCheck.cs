#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    [InitializeOnLoad]
    internal static class GameKitPickupPlayCheck
    {
        private const string ResponseKey = "GDK.PickupPlayCheck.Response";
        private const string SceneKey = "GDK.PickupPlayCheck.Scene";
        private const string DeadlineKey = "GDK.PickupPlayCheck.Deadline";

        static GameKitPickupPlayCheck()
        {
            
            if (Application.isBatchMode && !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(ResponseKey, "")))
                EditorApplication.update += Check;
        }

        internal static void Begin(string scenePath, string responsePath)
        {
            AiGatewayResult preflight = GameKitAiGateway.ValidatePickupScene(scenePath);
            if (preflight.status != "success")
                throw new InvalidOperationException(string.Join(" ", preflight.validation.errors));

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            global::UnityEditor.SessionState.SetString(SceneKey, scenePath);
            global::UnityEditor.SessionState.SetString(DeadlineKey, DateTime.UtcNow.AddSeconds(90).Ticks.ToString());
            global::UnityEditor.SessionState.SetString(ResponseKey, responsePath);
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
            try { EditorApplication.EnterPlaymode(); }
            catch
            {
                Clear();
                throw;
            }
        }

        private static void Check()
        {
            try
            {
                

                if (!long.TryParse(global::UnityEditor.SessionState.GetString(DeadlineKey, ""), out long deadline)
                    || DateTime.UtcNow.Ticks > deadline)
                    throw new TimeoutException("Timed out waiting for the pickup scene to initialize in Play Mode.");

                if (!EditorApplication.isPlaying) return;
                PickupDemo[] demos = UnityEngine.Object.FindObjectsByType<PickupDemo>(FindObjectsSortMode.None);
                if (demos.Length == 0) return;
                if (demos.Length != 1) throw new InvalidOperationException("Expected one active PickupDemo in Play Mode.");
                PickupDemo demo = demos[0];
                if (!demo.IsReady) return;

                VerifyPickup(demo);
                Finish("passed_play_mode", "Verified initial state, collection, counter, pickup visibility, SFX event, effect instance and repeat protection.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish("error", exception.Message);
            }
        }

        internal static void VerifyPickup(PickupDemo demo)
        {
            CurrencySystem currency = demo.GetComponent<CurrencySystem>();
            AudioManager audio = demo.GetComponent<AudioManager>();
            Scene scene = SceneManager.GetActiveScene();
            Require(currency.Get(PickupDemo.CurrencyId) == 0 && demo.CounterText == "Coins: 0" && demo.IsPickupVisible,
                "Unexpected initial pickup or counter state.");
            TMPro.TMP_Text hud = demo.Goal > 1
                ? demo.GetComponentInChildren<CurrencyView>()?.GetComponentInChildren<TMPro.TMP_Text>()
                : null;
            if (demo.Goal > 1) Require(hud != null && hud.text == "0", "CurrencyView did not initialize at zero.");
            string effectName = demo.PickupEffect.name + "(Clone)";
            int initialEffects = CountEffects(scene, effectName);
            int soundEvents = 0;
            void OnSound(AudioCue cue)
            {
                if (cue != null && cue.clip == demo.PickupSound) soundEvents++;
            }

            audio.SfxPlayed += OnSound;
            try
            {
                for (int i = 0; i < demo.Goal; i++)
                {
                    Require(demo.Collect(i), "Collection was rejected.");
                    Require(!demo.Collect(i), "A second collection of the same pickup was accepted.");
                    Require(currency.Get(PickupDemo.CurrencyId) == i + 1, "Currency did not increase by one.");
                    Require(demo.IsComplete == (i + 1 == demo.Goal), "Unexpected completion state.");
                    if (demo.Goal > 1)
                    {
                        Require(hud != null && hud.text == (i + 1).ToString(), "CurrencyView text is out of sync.");
                        Require(demo.IsCompletionVisible == demo.IsComplete, "Completion panel is out of sync.");
                    }
                }
                Require(!demo.IsPickupVisible, "First pickup is still visible.");
                Require(soundEvents == demo.Goal, $"Expected {demo.Goal} SFX events, got {soundEvents}.");
                Require(CountEffects(scene, effectName) == initialEffects + demo.Goal,
                    "Expected one new effect instance per collectible.");
            }
            finally { audio.SfxPlayed -= OnSound; }
        }

        private static int CountEffects(Scene scene, string name) =>
            scene.GetRootGameObjects().Count(root => root.name == name && root.activeInHierarchy);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Clear()
        {
            EditorApplication.update -= Check;
            global::UnityEditor.SessionState.EraseString(ResponseKey);

            global::UnityEditor.SessionState.EraseString(ResponseKey);
            global::UnityEditor.SessionState.EraseString(SceneKey);
            global::UnityEditor.SessionState.EraseString(DeadlineKey);

        }

        private static void Finish(string status, string message)
        {
            string response = global::UnityEditor.SessionState.GetString(ResponseKey, "");
            string scene = global::UnityEditor.SessionState.GetString(SceneKey, "");
            Clear();
            var result = new AiGatewayResult { status = status, tool = "PlayPickup", asset = scene, message = message };
            if (status == "error") result.validation.errors.Add(message);
            int exitCode = status == "error" ? 1 : 0;
            try { GameKitAiBatch.SaveResponse(response, result); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                exitCode = 1;
            }
            EditorApplication.Exit(exitCode);
        }
    }
}
#endif
