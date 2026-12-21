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

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Captures 1080x1920 Play Mode screenshots of the Rune Cascade scene into Assets/GameKit/AI/Screenshots/RuneCascade.
    /// Uses test save slot 79 and deletes it afterwards.
    /// Run from Ghomash/GameKit/Checks/Capture Rune Cascade Screenshots.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitRuneCascadeVisualCheck
    {
        private const string StateKey = "GDK.RuneCascadeVisualCheck";
        internal const string ShotFolder = "Assets/GameKit/AI/Screenshots/RuneCascade";
        private const int TestSlot = GameKitRuneCascadeChecks.TestSlot;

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

        private static RuneCascadeVisualRunner runner;

        static GameKitRuneCascadeVisualCheck()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Samples/Capture Rune Cascade Screenshots")]
        public static void StartCapture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before capturing Rune Cascade screenshots.");
                return;
            }
            try
            {
                Scene opened = EditorSceneManager.OpenScene(GameKitRuneCascadeBuilder.ScenePath, OpenSceneMode.Single);
                RuneCascadeGame[] games = opened.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RuneCascadeGame>(true)).ToArray();
                if (games.Length != 1 || !games[0].IsConfigured)
                    throw new InvalidOperationException("The Rune Cascade scene must contain one configured RuneCascadeGame.");
                SaveSystem save = games[0].GetComponent<SaveSystem>();
                SerializedObject saveObject = new SerializedObject(save);
                saveObject.FindProperty("defaultSlot").intValue = TestSlot;
                saveObject.ApplyModifiedPropertiesWithoutUndo();
                save.DeleteSlot(TestSlot);

                var state = new RunState
                {
                    previous = setup.Select(entry => new SceneEntry
                        { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray(),
                    deadline = DateTime.UtcNow.AddSeconds(150).Ticks
                };
                runner = null;
                Store(state);
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Debug.LogError("[GameKit][RuneCascadeVisual] " + exception.Message);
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
                state.error = "Timed out waiting for Rune Cascade screenshot capture.";
                BeginLeave(state);
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (state.phase == 0)
            {
                RuneCascadeGame[] games = UnityEngine.Object.FindObjectsByType<RuneCascadeGame>(FindObjectsSortMode.None);
                if (games.Length != 1 || !games[0].IsReady || !games[0].IsRunning) return;
                var runnerObject = new GameObject("RuneCascadeVisualRunner");
                runnerObject.hideFlags = HideFlags.HideAndDontSave;
                runner = runnerObject.AddComponent<RuneCascadeVisualRunner>();
                runner.Begin(games[0]);
                state.phase = 1;
                state.deadline = DateTime.UtcNow.AddSeconds(150).Ticks;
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
                foreach (string pattern in new[] { "gamekit_slot_79.json", "gamekit_slot_79.json.*" })
                {
                    foreach (string file in Directory.GetFiles(Application.persistentDataPath, pattern))
                    {
                        try { File.Delete(file); } catch (Exception) { }
                    }
                }
                AssetDatabase.Refresh();
                Debug.Log("[GameKit][RuneCascadeVisual] status=" + state.status
                    + (string.IsNullOrEmpty(state.error) ? "" : " error=" + state.error));
            }
        }

        private static void Store(RunState state)
        {
            global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }
    }

    internal sealed class RuneCascadeVisualRunner : MonoBehaviour
    {
        public bool Done { get; private set; }
        public string Error { get; private set; }

        public void Begin(RuneCascadeGame game)
        {
            StartCoroutine(GuardRun(game));
        }

        private IEnumerator GuardRun(RuneCascadeGame game)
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

        private static IEnumerator Run(RuneCascadeGame game)
        {
            var serialized = new SerializedObject(game);
            int size = serialized.FindProperty("size").intValue;
            IEnumerator captureRoutine;

            yield return new WaitForSeconds(0.6f);
            captureRoutine = Capture(game, "01_board_start.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Natural pop: find a connected group and capture the pop effect mid-animation.
            int pickCol = -1, pickRow = -1;
            for (int col = 0; col < size && pickCol < 0; col++)
            {
                for (int row = 0; row < size; row++)
                {
                    if (game.GroupSizeAt(col, row) >= 2) { pickCol = col; pickRow = row; break; }
                }
            }
            if (pickCol >= 0)
            {
                game.TryPop(pickCol, pickRow);
                yield return new WaitForSeconds(0.10f);
                captureRoutine = Capture(game, "02_pop_effect.png");
                while (captureRoutine.MoveNext()) yield return captureRoutine.Current;
            }
            yield return WaitIdle(game, 20f);

            // Scripted cascade: pop the pair, the 4-stack above drops and auto-pops as combo x2.
            int[] cascadeBoard = Checkerboard(size);
            cascadeBoard[0 * size + 3] = 2;
            cascadeBoard[1 * size + 3] = 2;
            cascadeBoard[2 * size + 3] = 2;
            cascadeBoard[3 * size + 3] = 2;
            cascadeBoard[5 * size + 3] = 3;
            cascadeBoard[6 * size + 3] = 3;
            if (game.SetBoard(cascadeBoard))
            {
                game.TryPop(3, 5);
                // pop phase (~0.22s) + fall phase (~0.44s) brings wave 2 on screen.
                yield return new WaitForSeconds(0.74f);
                captureRoutine = Capture(game, "03_cascade_combo.png");
                while (captureRoutine.MoveNext()) yield return captureRoutine.Current;
            }
            yield return WaitIdle(game, 25f);

            // Win round: six scripted 4-rune pops fill the mission and reach the target.
            serialized.Update();
            serialized.FindProperty("startingMoves").intValue = 6;
            serialized.FindProperty("targetScore").intValue = 150;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            game.Restart();
            yield return new WaitForSeconds(0.3f);
            for (int move = 0; move < 6; move++)
            {
                if (!game.IsRunning) break;
                int[] board = Checkerboard(size);
                for (int col = 0; col < 4; col++) board[col] = 4;
                if (!game.SetBoard(board)) break;
                game.TryPop(0, 0);
                yield return WaitIdle(game, 15f);
            }
            yield return new WaitForSeconds(0.35f);
            captureRoutine = Capture(game, "04_result_win.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Claim mission reward: coin blast on the claim button.
            game.ClaimMission();
            yield return new WaitForSeconds(0.22f);
            captureRoutine = Capture(game, "05_mission_claimed.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Loss round: one move against an unreachable target.
            serialized.Update();
            serialized.FindProperty("startingMoves").intValue = 1;
            serialized.FindProperty("targetScore").intValue = 100000;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            game.Restart();
            yield return new WaitForSeconds(0.25f);
            int[] lossBoard = Checkerboard(size);
            for (int col = 0; col < 4; col++) lossBoard[col] = 3;
            if (game.SetBoard(lossBoard))
            {
                game.TryPop(0, 0);
                yield return WaitIdle(game, 15f);
            }
            yield return new WaitForSeconds(0.35f);
            captureRoutine = Capture(game, "06_result_out_of_moves.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;

            // Restart after loss: clean board for the next run.
            game.Restart();
            yield return new WaitForSeconds(0.5f);
            captureRoutine = Capture(game, "07_board_restarted.png");
            while (captureRoutine.MoveNext()) yield return captureRoutine.Current;
        }

        private static int[] Checkerboard(int size)
        {
            int[] board = new int[size * size];
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                    board[row * size + col] = (row + col) % 2;
            return board;
        }

        private static IEnumerator WaitIdle(RuneCascadeGame game, float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (game.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
            if (game.IsBusy) throw new InvalidOperationException("Rune Cascade did not finish resolving within " + timeout + "s.");
        }

        private static IEnumerator Capture(RuneCascadeGame game, string fileName)
        {
            yield return new WaitForEndOfFrame();
            Canvas canvas = game.GetComponentInChildren<Canvas>(true);
            if (canvas == null) throw new InvalidOperationException("Canvas not found.");
            const int width = 1080;
            const int height = 1920;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var cameraObject = new GameObject("RuneCascadeShotCamera");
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
            Directory.CreateDirectory(GameKitRuneCascadeVisualCheck.ShotFolder);
            File.WriteAllBytes(GameKitRuneCascadeVisualCheck.ShotFolder + "/" + fileName, texture.EncodeToPNG());
            Destroy(texture);
            yield return null;
        }
    }
}
#endif
