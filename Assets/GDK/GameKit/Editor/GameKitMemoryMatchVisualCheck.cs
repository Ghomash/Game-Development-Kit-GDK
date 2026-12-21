#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Captures 1080x1920 Play Mode screenshots of the Gem Memory scene into Assets/GameKit/AI/Screenshots.
    /// Uses test save slot 78 and deletes it afterwards.
    /// Run from Ghomash/GameKit/Checks/Capture Memory Match Screenshots.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitMemoryMatchVisualCheck
    {
        private const string StateKey = "GDK.MemoryMatchVisualCheck";
        internal const string ShotFolder = "Assets/GameKit/AI/Screenshots";
        private const int TestSlot = 78;

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        private sealed class RunState
        {
            public string status = "running";
            public SceneEntry[] previous;
            public int phase;
            public bool leavingPlay;
            public long deadline;
            public string error;
        }

        private static MemoryMatchVisualRunner runner;

        static GameKitMemoryMatchVisualCheck()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Samples/Capture Memory Match Screenshots")]
        public static void StartCapture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before capturing Gem Memory screenshots.");
                return;
            }
            try
            {
                Scene opened = EditorSceneManager.OpenScene(GameKitMemoryMatchBuilder.ScenePath, OpenSceneMode.Single);
                MemoryMatchGame[] games = opened.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MemoryMatchGame>(true)).ToArray();
                if (games.Length != 1 || !games[0].IsConfigured)
                    throw new InvalidOperationException("The Gem Memory scene must contain one configured MemoryMatchGame.");
                SaveSystem save = games[0].GetComponent<SaveSystem>();
                SerializedObject saveObject = new SerializedObject(save);
                saveObject.FindProperty("defaultSlot").intValue = TestSlot;
                saveObject.ApplyModifiedPropertiesWithoutUndo();
                save.DeleteSlot(TestSlot);

                var state = new RunState
                {
                    previous = setup.Select(entry => new SceneEntry
                        { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray(),
                    deadline = DateTime.UtcNow.AddSeconds(90).Ticks
                };
                runner = null;
                Store(state);
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Debug.LogError("[GameKit][MemoryMatchVisual] " + exception.Message);
            }
        }

        private static void Tick()
        {
            string json = global::UnityEditor.SessionState.GetString(StateKey, "");
            if (string.IsNullOrEmpty(json)) { EditorApplication.update -= Tick; return; }
            RunState state = JsonUtility.FromJson<RunState>(json);
            if (state.leavingPlay)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Finish(state);
                return;
            }
            if (DateTime.UtcNow.Ticks > state.deadline)
            {
                state.status = "timeout";
                state.error = "Timed out waiting for Gem Memory screenshot capture.";
                BeginLeave(state);
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (state.phase == 0)
            {
                MemoryMatchGame[] games = UnityEngine.Object.FindObjectsByType<MemoryMatchGame>(FindObjectsSortMode.None);
                if (games.Length != 1 || !games[0].IsReady || !games[0].IsRunning) return;
                var runnerObject = new GameObject("MemoryMatchVisualRunner");
                runnerObject.hideFlags = HideFlags.HideAndDontSave;
                runner = runnerObject.AddComponent<MemoryMatchVisualRunner>();
                runner.Begin(games[0]);
                state.phase = 1;
                state.deadline = DateTime.UtcNow.AddSeconds(90).Ticks;
                Store(state);
                return;
            }
            if (runner == null || !runner.Done) return;
            state.status = runner.Error == null ? "done" : "failed";
            state.error = runner.Error;
            BeginLeave(state);
        }

        private static void BeginLeave(RunState state)
        {
            state.leavingPlay = true;
            Store(state);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }

        private static void Finish(RunState state)
        {
            EditorApplication.update -= Tick;
            global::UnityEditor.SessionState.EraseString(StateKey);
            runner = null;
            try
            {
                EditorSceneManager.RestoreSceneManagerSetup(state.previous.Select(entry => new SceneSetup
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray());
            }
            finally
            {
                foreach (string pattern in new[] { "gamekit_slot_78.json", "gamekit_slot_78.json.*" })
                {
                    foreach (string file in Directory.GetFiles(Application.persistentDataPath, pattern))
                    {
                        try { File.Delete(file); } catch (Exception) { }
                    }
                }
                AssetDatabase.Refresh();
                Debug.Log("[GameKit][MemoryMatchVisual] status=" + state.status
                    + (string.IsNullOrEmpty(state.error) ? "" : " error=" + state.error));
            }
        }

        private static void Store(RunState state)
        {
            global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }
    }

    internal sealed class MemoryMatchVisualRunner : MonoBehaviour
    {
        public bool Done { get; private set; }
        public string Error { get; private set; }

        public void Begin(MemoryMatchGame game)
        {
            StartCoroutine(GuardRun(game));
        }

        private IEnumerator GuardRun(MemoryMatchGame game)
        {
            IEnumerator scenario = Run(game);
            while (true)
            {
                bool moved;
                object current = null;
                try
                {
                    moved = scenario.MoveNext();
                    current = scenario.Current;
                }
                catch (Exception exception)
                {
                    Error = exception.Message;
                    break;
                }
                if (!moved) break;
                yield return current;
            }
            Done = true;
        }

        private static IEnumerator Run(MemoryMatchGame game)
        {
            var serialized = new SerializedObject(game);
            float mismatchDelay = serialized.FindProperty("mismatchDelay").floatValue;
            IEnumerator captureRoutine = null;

            yield return new WaitForSeconds(0.5f);
            captureRoutine = Capture(game, "01_board_start.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Reveal a mismatching pair.
            int missA = -1, missB = -1;
            for (int i = 0; i < game.CardCount && missA < 0; i++)
            {
                for (int j = i + 1; j < game.CardCount; j++)
                {
                    if (game.FaceIndexOf(i) != game.FaceIndexOf(j)) { missA = i; missB = j; break; }
                }
            }
            game.SelectCard(missA);
            game.SelectCard(missB);
            yield return new WaitForSeconds(0.25f);
            captureRoutine = Capture(game, "02_mismatch_revealed.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;
            yield return new WaitForSeconds(mismatchDelay + 0.45f);

            // Match one pair.
            int matchA = -1, matchB = -1;
            for (int i = 0; i < game.CardCount && matchA < 0; i++)
            {
                if (game.CardAt(i).State != MemoryMatchCardState.Hidden) continue;
                for (int j = i + 1; j < game.CardCount; j++)
                {
                    if (game.CardAt(j).State != MemoryMatchCardState.Hidden) continue;
                    if (game.FaceIndexOf(i) == game.FaceIndexOf(j)) { matchA = i; matchB = j; break; }
                }
            }
            game.SelectCard(matchA);
            game.SelectCard(matchB);
            yield return new WaitForSeconds(0.35f);
            captureRoutine = Capture(game, "03_match_pair.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Solve the rest of the first round.
            while (game.IsRunning)
            {
                int a = -1, b = -1;
                for (int i = 0; i < game.CardCount && a < 0; i++)
                {
                    if (game.CardAt(i).State != MemoryMatchCardState.Hidden) continue;
                    for (int j = i + 1; j < game.CardCount; j++)
                    {
                        if (game.CardAt(j).State != MemoryMatchCardState.Hidden) continue;
                        if (game.FaceIndexOf(i) == game.FaceIndexOf(j)) { a = i; b = j; break; }
                    }
                }
                if (a < 0) break;
                game.SelectCard(a);
                game.SelectCard(b);
            }
            yield return new WaitForSeconds(0.5f);
            captureRoutine = Capture(game, "04_result_win.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Second win: mission ready to claim.
            game.Restart();
            while (game.IsRunning)
            {
                int a = -1, b = -1;
                for (int i = 0; i < game.CardCount && a < 0; i++)
                {
                    if (game.CardAt(i).State != MemoryMatchCardState.Hidden) continue;
                    for (int j = i + 1; j < game.CardCount; j++)
                    {
                        if (game.CardAt(j).State != MemoryMatchCardState.Hidden) continue;
                        if (game.FaceIndexOf(i) == game.FaceIndexOf(j)) { a = i; b = j; break; }
                    }
                }
                if (a < 0) break;
                game.SelectCard(a);
                game.SelectCard(b);
            }
            yield return new WaitForSeconds(0.4f);
            captureRoutine = Capture(game, "05_result_mission_ready.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Claim mission reward: coin blast effect on the claim button.
            game.ClaimMission();
            yield return new WaitForSeconds(0.25f);
            captureRoutine = Capture(game, "06_mission_claimed.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Timeout round.
            serialized.Update();
            serialized.FindProperty("roundSeconds").floatValue = 0.3f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            game.Restart();
            yield return new WaitForSeconds(0.8f);
            captureRoutine = Capture(game, "07_result_timeout.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;
        }

        private static IEnumerator Capture(MemoryMatchGame game, string fileName)
        {
            yield return new WaitForEndOfFrame();
            Canvas canvas = game.GetComponentInChildren<Canvas>(true);
            if (canvas == null) throw new InvalidOperationException("Canvas not found.");
            const int width = 1080;
            const int height = 1920;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var cameraObject = new GameObject("MemoryMatchShotCamera");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = cameraObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.cullingMask = ~0;
            cam.transform.position = new Vector3(0, 0, -10f);
            cam.targetTexture = rt;

            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera;
            Canvas.ForceUpdateCanvases();
            cam.targetTexture = null;
            Destroy(cameraObject);
            rt.Release();
            Destroy(rt);
            Directory.CreateDirectory(GameKitMemoryMatchVisualCheck.ShotFolder);
            File.WriteAllBytes(GameKitMemoryMatchVisualCheck.ShotFolder + "/" + fileName, texture.EncodeToPNG());
            Destroy(texture);
            yield return null;
        }
    }
}
#endif
