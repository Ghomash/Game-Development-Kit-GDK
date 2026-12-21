#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Play Mode checks for the Rune Cascade mini-game.
    /// Uses test save slot 79 and deletes it afterwards. Main save slot 0 is never touched.
    /// Run from Ghomash/GameKit/Checks/Run Rune Cascade Checks.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitRuneCascadeChecks
    {
        private const string StateKey = "GDK.RuneCascadeChecks";
        internal const string ReportPath = "Assets/GameKit/AI/RuneCascadeChecksReport.json";
        internal const int TestSlot = 79;

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        public sealed class RuneCascadeCheck
        {
            public string name;
            public bool passed;
            public string detail;
        }

        [Serializable]
        private sealed class RunState
        {
            public string status = "running";
            public SceneEntry[] previous;
            public int phase;
            public bool leavingPlay;
            public long deadline;
            public string mainSlotBefore = "missing";
            public bool mainSlotExistedBefore;
            public List<RuneCascadeCheck> checks = new List<RuneCascadeCheck>();
        }

        [Serializable]
        private sealed class Report
        {
            public string generatedAtUtc;
            public string scene;
            public string status;
            public int passed;
            public int failed;
            public string mainSlot0Before;
            public string mainSlot0After;
            public string[] results;
        }

        private static RuneCascadeCheckRunner runner;

        static GameKitRuneCascadeChecks()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Samples/Run Rune Cascade Checks")]
        public static void StartChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before running Rune Cascade checks.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameKitRuneCascadeBuilder.ScenePath) == null)
            {
                Debug.LogError("Missing Rune Cascade scene. Build it from Ghomash/GameKit/Mini Game/Build Rune Cascade first.");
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
                if (save == null) throw new InvalidOperationException("The Rune Cascade scene has no SaveSystem.");
                SerializedObject saveObject = new SerializedObject(save);
                saveObject.FindProperty("defaultSlot").intValue = TestSlot;
                saveObject.ApplyModifiedPropertiesWithoutUndo();
                save.DeleteSlot(TestSlot);

                var state = new RunState
                {
                    previous = setup.Select(entry => new SceneEntry
                        { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray()
                };
                string mainPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
                state.mainSlotExistedBefore = File.Exists(mainPath);
                state.mainSlotBefore = state.mainSlotExistedBefore ? HashFile(mainPath) : "missing";
                state.deadline = DateTime.UtcNow.AddSeconds(120).Ticks;
                runner = null;
                Store(state);
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Debug.LogError("[GameKit][RuneCascadeChecks] " + exception.Message);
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
                state.checks.Add(new RuneCascadeCheck
                {
                    name = "timeout",
                    passed = false,
                    detail = "Timed out waiting for the Rune Cascade Play Mode check."
                });
                BeginLeave(state);
                return;
            }
            if (!EditorApplication.isPlaying) return;

            if (state.phase == 0)
            {
                RuneCascadeGame[] games = UnityEngine.Object.FindObjectsByType<RuneCascadeGame>(FindObjectsSortMode.None);
                if (games.Length != 1 || !games[0].IsReady || !games[0].IsRunning) return;
                var runnerObject = new GameObject("RuneCascadeCheckRunner");
                runnerObject.hideFlags = HideFlags.HideAndDontSave;
                runner = runnerObject.AddComponent<RuneCascadeCheckRunner>();
                runner.Begin(games[0]);
                state.phase = 1;
                state.deadline = DateTime.UtcNow.AddSeconds(120).Ticks;
                Store(state);
                return;
            }

            if (runner == null || !runner.Done) return;
            state.checks.AddRange(runner.checks);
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

                string mainPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
                bool mainExists = File.Exists(mainPath);
                string mainAfter = mainExists ? HashFile(mainPath) : "missing";
                bool mainUnchanged = state.mainSlotExistedBefore == mainExists
                    && (state.mainSlotBefore == mainAfter || state.mainSlotBefore == "missing");
                state.checks.Add(new RuneCascadeCheck
                {
                    name = "main_slot_0_untouched",
                    passed = mainUnchanged,
                    detail = "slot 0 before=" + state.mainSlotBefore + " after=" + mainAfter
                });

                var report = new Report
                {
                    generatedAtUtc = DateTime.UtcNow.ToString("O"),
                    scene = GameKitRuneCascadeBuilder.ScenePath,
                    passed = state.checks.Count(c => c.passed),
                    failed = state.checks.Count(c => !c.passed),
                    status = state.checks.Count > 0 && state.checks.All(c => c.passed) ? "passed_play_mode" : "failed",
                    mainSlot0Before = state.mainSlotBefore,
                    mainSlot0After = mainAfter,
                    results = state.checks.Select(c => (c.passed ? "PASS " : "FAIL ") + c.name + " | " + c.detail).ToArray()
                };
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(ReportPath);
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath));
                Debug.Log("[GameKit][RuneCascadeChecks] status=" + report.status + " passed=" + report.passed
                    + " failed=" + report.failed + " report=" + ReportPath);
            }
        }

        private static void Store(RunState state)
        {
            global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }

        private static string HashFile(string path)
        {
            using (SHA1 sha = SHA1.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }

    internal sealed class RuneCascadeCheckRunner : MonoBehaviour
    {
        public bool Done { get; private set; }
        public readonly List<GameKitRuneCascadeChecks.RuneCascadeCheck> checks = new List<GameKitRuneCascadeChecks.RuneCascadeCheck>();

        private int popEvents;
        private int cascadeEvents;
        private int missEvents;
        private int winEvents;
        private AudioManager audio;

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
                    Check("scenario_exception", false, exception.Message);
                    break;
                }
                if (!moved) break;
                yield return current;
            }
            if (audio != null) audio.SfxPlayed -= OnSound;
            Done = true;
        }

        private void Check(string name, bool passed, string detail)
        {
            checks.Add(new GameKitRuneCascadeChecks.RuneCascadeCheck { name = name, passed = passed, detail = detail });
        }

        private void Need(bool condition, string name, string detail)
        {
            Check(name, condition, detail);
            if (!condition) throw new InvalidOperationException(name + " failed: " + detail);
        }

        private void OnSound(AudioCue cue)
        {
            if (cue == null) return;
            if (cue.id == RuneCascadeGame.PopCueId) popEvents++;
            else if (cue.id == RuneCascadeGame.CascadeCueId) cascadeEvents++;
            else if (cue.id == RuneCascadeGame.MissCueId) missEvents++;
            else if (cue.id == RuneCascadeGame.WinCueId) winEvents++;
        }

        private static int CountEffectRoots(string effectName)
        {
            string cloneName = effectName + "(Clone)";
            return SceneManager.GetActiveScene().GetRootGameObjects().Count(root => root.name == cloneName && root.activeInHierarchy);
        }

        private static HashSet<GameObject> EffectRootIds(string effectName)
        {
            string cloneName = effectName + "(Clone)";
            return new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects()
                .Where(root => root.name == cloneName && root.activeInHierarchy));
        }

        private static bool HasNewEffectRoot(string effectName, HashSet<GameObject> existing)
        {
            string cloneName = effectName + "(Clone)";
            return SceneManager.GetActiveScene().GetRootGameObjects()
                .Any(root => root.name == cloneName && root.activeInHierarchy && !existing.Contains(root));
        }

        /// <summary>
        /// Clicks a rune through the real EventSystem raycast so the tile's raycast target and
        /// IPointerClickHandler forwarding are exercised, not just the game API.
        /// Returns true when the EventSystem raycast hit that rune.
        /// </summary>
        private static bool ClickRune(RuneCascadeGame game, Canvas canvas, int col, int row)
        {
            RuneCascadeRune rune = game.RuneAt(col, row);
            if (rune == null || EventSystem.current == null) return false;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(cam, rune.transform.position)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                if (hits[i].gameObject.GetComponentInParent<RuneCascadeRune>() == rune)
                {
                    ExecuteEvents.ExecuteHierarchy(hits[i].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    return true;
                }
            }
            // Fallback still exercises the tile's IPointerClickHandler even if the raycast misses.
            ExecuteEvents.ExecuteHierarchy(rune.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            return false;
        }

        private bool BoardConsistent(RuneCascadeGame game, Sprite[] sprites)
        {
            for (int row = 0; row < game.Size; row++)
            {
                for (int col = 0; col < game.Size; col++)
                {
                    int type = game.TypeAt(col, row);
                    if (type < 0 || type >= sprites.Length) return false;
                    RuneCascadeRune rune = game.RuneAt(col, row);
                    if (rune == null || rune.Column != col || rune.Row != row) return false;
                    if (rune.Type != type || rune.RuneSprite != sprites[type]) return false;
                    if (rune.RuneImage == null || !rune.RuneImage.enabled || rune.RuneImage.sprite != sprites[type]) return false;
                    if (rune.TileImage == null || !rune.TileImage.enabled) return false;
                }
            }
            return true;
        }

        private static int[] Checkerboard(int size)
        {
            int[] board = new int[size * size];
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                    board[row * size + col] = (row + col) % 2;
            return board;
        }

        private static int[] FourGroupBoard(int size, int groupType)
        {
            int[] board = Checkerboard(size);
            for (int col = 0; col < 4; col++) board[col] = groupType;
            return board;
        }

        private IEnumerator WaitIdle(RuneCascadeGame game, float timeout, string label)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (game.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
            Need(!game.IsBusy, label + "_settled", "IsBusy=" + game.IsBusy + " timeout=" + timeout + " running=" + game.IsRunning);
        }

        private IEnumerator Run(RuneCascadeGame game)
        {
            bool subscribed = false;
            try
            {
                SaveSystem save = game.Save;
                CurrencySystem currency = game.Currency;
                RewardGrantService grants = game.RewardGrants;
                MissionSystem missions = game.Missions;
                AchievementSystem achievements = game.Achievements;
                AnalyticsService analytics = game.Analytics;
                audio = game.GetComponent<AudioManager>();
                var serialized = new SerializedObject(game);
                TMP_Text coinText = serialized.FindProperty("coinText").objectReferenceValue as TMP_Text;
                TMP_Text scoreText = serialized.FindProperty("scoreText").objectReferenceValue as TMP_Text;
                TMP_Text movesText = serialized.FindProperty("movesText").objectReferenceValue as TMP_Text;
                TMP_Text bestText = serialized.FindProperty("bestText").objectReferenceValue as TMP_Text;
                TMP_Text targetText = serialized.FindProperty("targetText").objectReferenceValue as TMP_Text;
                TMP_Text missionText = serialized.FindProperty("missionText").objectReferenceValue as TMP_Text;
                TMP_Text statusText = serialized.FindProperty("statusText").objectReferenceValue as TMP_Text;
                GameObject resultPanel = serialized.FindProperty("resultPanel").objectReferenceValue as GameObject;
                TMP_Text resultTitleText = serialized.FindProperty("resultTitleText").objectReferenceValue as TMP_Text;
                TMP_Text resultText = serialized.FindProperty("resultText").objectReferenceValue as TMP_Text;
                TMP_Text rewardText = serialized.FindProperty("rewardText").objectReferenceValue as TMP_Text;
                UnityEngine.UI.Button claimButton = serialized.FindProperty("claimButton").objectReferenceValue as UnityEngine.UI.Button;
                TMP_Text claimButtonLabel = serialized.FindProperty("claimButtonLabel").objectReferenceValue as TMP_Text;
                GameObject popEffect = serialized.FindProperty("popEffect").objectReferenceValue as GameObject;
                GameObject cascadeEffect = serialized.FindProperty("cascadeEffect").objectReferenceValue as GameObject;
                GameObject winEffect = serialized.FindProperty("winEffect").objectReferenceValue as GameObject;
                GameObject winCoinsEffect = serialized.FindProperty("winCoinsEffect").objectReferenceValue as GameObject;
                GameObject claimEffect = serialized.FindProperty("claimEffect").objectReferenceValue as GameObject;
                int size = serialized.FindProperty("size").intValue;
                int defaultMoves = serialized.FindProperty("startingMoves").intValue;
                int defaultTarget = serialized.FindProperty("targetScore").intValue;
                int defaultReward = serialized.FindProperty("winReward").intValue;
                SerializedProperty spritesProperty = serialized.FindProperty("runeSprites");
                Sprite[] sprites = new Sprite[spritesProperty.arraySize];
                for (int i = 0; i < sprites.Length; i++)
                    sprites[i] = spritesProperty.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                UnityEngine.Canvas canvas = game.GetComponentInChildren<UnityEngine.Canvas>(true);

                yield return new WaitForSeconds(0.4f);

                Need(save != null && currency != null && grants != null && missions != null && achievements != null && analytics != null && audio != null,
                    "required_services", "Save=" + (save != null) + " Currency=" + (currency != null) + " RewardGrants=" + (grants != null)
                    + " Missions=" + (missions != null) + " Achievements=" + (achievements != null) + " Analytics=" + (analytics != null) + " Audio=" + (audio != null));
                Need(save.ActiveSlot == GameKitRuneCascadeChecks.TestSlot, "test_slot_isolation",
                    "ActiveSlot=" + save.ActiveSlot + " path=" + save.GetPath(save.ActiveSlot));
                Need(coinText != null && scoreText != null && movesText != null && bestText != null && targetText != null
                    && missionText != null && statusText != null && resultPanel != null && resultTitleText != null && resultText != null
                    && rewardText != null && claimButton != null && claimButtonLabel != null,
                    "ui_references_wired", "All HUD and result panel text references are assigned.");
                Need(popEffect != null && cascadeEffect != null && winEffect != null && winCoinsEffect != null && claimEffect != null,
                    "effects_wired", "pop=" + (popEffect == null ? "null" : popEffect.name) + " cascade=" + (cascadeEffect == null ? "null" : cascadeEffect.name)
                    + " win=" + (winEffect == null ? "null" : winEffect.name) + " winCoins=" + (winCoinsEffect == null ? "null" : winCoinsEffect.name)
                    + " claim=" + (claimEffect == null ? "null" : claimEffect.name));
                Need(canvas != null && canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceCamera && canvas.worldCamera != null && canvas.planeDistance > 0f,
                    "canvas_camera_for_effects", "canvas=" + (canvas == null ? "null" : canvas.name) + " mode=" + (canvas == null ? "null" : canvas.renderMode.ToString())
                    + " camera=" + (canvas == null || canvas.worldCamera == null ? "null" : canvas.worldCamera.name) + " planeDistance=" + (canvas == null ? 0f : canvas.planeDistance));
                Need(size == 7 && game.Size == 7 && game.TypeCount == 5 && sprites.Length == 5 && sprites.All(sprite => sprite != null),
                    "board_configuration", "size=" + game.Size + " types=" + game.TypeCount + " sprites=" + string.Join(",", sprites.Select(s => s == null ? "null" : s.name).ToArray()));
                Need(game.StartingMoves == 15 && defaultMoves == 15 && game.TargetScore == 300 && defaultTarget == 300 && defaultReward == 40,
                    "rules_configuration", "moves=" + defaultMoves + " target=" + defaultTarget + " winReward=" + defaultReward);

                bool visualSetup = true;
                for (int row = 0; row < size; row++)
                {
                    for (int col = 0; col < size; col++)
                    {
                        RuneCascadeRune rune = game.RuneAt(col, row);
                        if (rune == null || rune.TileImage == null || rune.RuneImage == null) { visualSetup = false; continue; }
                        if (!rune.TileImage.raycastTarget || !rune.TileImage.enabled || rune.RuneImage.raycastTarget) visualSetup = false;
                    }
                }
                Check("runes_wired_for_input", visualSetup, "49 runes have a raycast tile and a non-raycast rune image.");
                Check("board_consistent_at_start", BoardConsistent(game, sprites) && game.HasPlayableGroup(),
                    "49 cells have matching logical type, rune component and sprite; playableGroup=" + game.HasPlayableGroup());
                Check("hud_start_state", coinText.text == "0" && scoreText.text == "Score 0" && movesText.text == "Moves 15"
                    && targetText.text == "Target 300" && bestText.text == "Best -" && missionText.text.Contains("(0/30)")
                    && statusText.text == "Tap a matching rune group" && !resultPanel.activeSelf && game.MovesLeft == 15 && game.Score == 0
                    && game.CoinBalance == 0,
                    "coins='" + coinText.text + "' score='" + scoreText.text + "' moves='" + movesText.text + "' target='" + targetText.text
                    + "' best='" + bestText.text + "' mission='" + missionText.text + "' status='" + statusText.text
                    + "' panelHidden=" + !resultPanel.activeSelf);

                Check("set_board_validation", !game.SetBoard(new int[3]) && !game.SetBoard(Enumerable.Repeat(-1, size * size).ToArray())
                    && !game.SetBoard(Enumerable.Repeat(99, size * size).ToArray()) && game.SetBoard(Checkerboard(size)),
                    "Rejected wrong length, negative types and out-of-range types; accepted a 7x7 checkerboard.");

                audio.SfxPlayed += OnSound;
                subscribed = true;

                // ---- Invalid tap: isolated rune (checkerboard has no connected groups) ----
                bool missRaycastHit = ClickRune(game, canvas, 0, 0);
                bool outOfBoundsRejected = !game.TryPop(-1, 0);
                yield return null;
                Check("invalid_tap_rejected", outOfBoundsRejected && game.MovesLeft == 15 && game.Score == 0 && missEvents == 1
                    && game.StatusMessage == "Need 2 or more connected runes" && statusText.text == "Need 2 or more connected runes"
                    && !game.TryPop(0, 0) && missEvents == 2 && game.MovesLeft == 15,
                    "pointerRaycast=" + missRaycastHit + " outOfBoundsRejected=" + outOfBoundsRejected
                    + " moves=" + game.MovesLeft + " score=" + game.Score + " missEvents=" + missEvents
                    + " status='" + game.StatusMessage + "'");

                // ---- Natural random board move ----
                game.Restart();
                yield return new WaitForSeconds(0.25f);
                int pickCol = -1, pickRow = -1, groupSize = 0;
                for (int col = 0; col < size && pickCol < 0; col++)
                {
                    for (int row = 0; row < size; row++)
                    {
                        int group = game.GroupSizeAt(col, row);
                        if (group >= 2) { pickCol = col; pickRow = row; groupSize = group; break; }
                    }
                }
                Need(pickCol >= 0 && groupSize >= 2, "random_board_playable", "Found connected group at col=" + pickCol + " row=" + pickRow + " size=" + groupSize);
                int popsBefore = popEvents;
                int popRootsBefore = CountEffectRoots(popEffect.name);
                float missionBefore = missions.GetProgress(RuneCascadeGame.MissionId).value;
                bool popRaycastHit = ClickRune(game, canvas, pickCol, pickRow);
                Need(game.IsBusy && game.MovesLeft == 14, "natural_pop_accepted",
                    "PointerClick raycast=" + popRaycastHit + " at (" + pickCol + "," + pickRow + ") group=" + groupSize
                    + " busy=" + game.IsBusy + " moves=" + game.MovesLeft);
                int popRootsAfter = CountEffectRoots(popEffect.name);
                bool lockedWhileBusy = game.IsBusy && !game.TryPop(0, 0) && game.MovesLeft == 14;
                Check("pop_locks_board_and_spends_move", lockedWhileBusy, "busy=" + game.IsBusy + " moves=" + game.MovesLeft);
                Check("pop_feedback_and_effects", popEvents - popsBefore == 1 && popRootsAfter - popRootsBefore >= groupSize
                    && game.Score >= groupSize * 10 && game.StatusMessage == "Pop!" && scoreText.text == "Score " + game.Score,
                    "popEvents=+" + (popEvents - popsBefore) + " popEffectRoots=+" + (popRootsAfter - popRootsBefore) + " score=" + game.Score
                    + " status='" + game.StatusMessage + "' scoreText='" + scoreText.text + "'");
                yield return WaitIdle(game, 20f, "natural_pop");
                MissionProgress naturalProgress = missions.GetProgress(RuneCascadeGame.MissionId);
                float missionAfterNatural = naturalProgress == null ? 0f : naturalProgress.value;
                Check("natural_pop_resolves_and_refills", BoardConsistent(game, sprites) && game.IsRunning && game.MovesLeft == 14
                    && game.Score == int.Parse(scoreText.text.Replace("Score ", "")) && game.ClearedThisRound >= groupSize
                    && Mathf.Min(30f, missionBefore + game.ClearedThisRound) == missionAfterNatural
                    && !resultPanel.activeSelf && game.StatusMessage == "Tap a matching rune group",
                    "consistent=" + BoardConsistent(game, sprites) + " running=" + game.IsRunning + " moves=" + game.MovesLeft
                    + " score=" + game.Score + " cleared=" + game.ClearedThisRound + " mission=" + missionAfterNatural
                    + " status='" + game.StatusMessage + "'");

                // ---- Deterministic cascade: a pair pops, gravity lines up a 4-stack, combo x2 ----
                game.Restart();
                yield return new WaitForSeconds(0.25f);
                int[] cascadeBoard = Checkerboard(size);
                // A 4-stack of type 2 sits on rows 0..3 of column 3.
                cascadeBoard[0 * size + 3] = 2;
                cascadeBoard[1 * size + 3] = 2;
                cascadeBoard[2 * size + 3] = 2;
                cascadeBoard[3 * size + 3] = 2;
                // A type 3 pair sits below it at rows 5..6. Popping the pair drops the stack and triggers the cascade.
                cascadeBoard[5 * size + 3] = 3;
                cascadeBoard[6 * size + 3] = 3;
                Need(game.SetBoard(cascadeBoard), "cascade_board_loaded", "Scripted 7x7 cascade board accepted.");
                Need(game.GroupSizeAt(3, 5) == 2 && game.GroupSizeAt(3, 0) == 4,
                    "cascade_board_shape", "pair=" + game.GroupSizeAt(3, 5) + " stack=" + game.GroupSizeAt(3, 0));
                float missionBeforeCascade = missions.GetProgress(RuneCascadeGame.MissionId).value;
                int cascadesBefore = game.TotalCascades;
                int cascadeEventsBefore = cascadeEvents;
                HashSet<GameObject> cascadeRootsBeforeIds = EffectRootIds(cascadeEffect.name);
                int cascadeRootsBefore = cascadeRootsBeforeIds.Count;
                Need(game.TryPop(3, 5), "cascade_seed_pop", "TryPop(3,5) on the scripted pair.");
                bool cascadeRootSpawned = false;
                int cascadeRootPeak = 0;
                float cascadeWaitDeadline = Time.realtimeSinceStartup + 25f;
                while (game.IsBusy && Time.realtimeSinceStartup < cascadeWaitDeadline)
                {
                    if (HasNewEffectRoot(cascadeEffect.name, cascadeRootsBeforeIds)) cascadeRootSpawned = true;
                    cascadeRootPeak = Mathf.Max(cascadeRootPeak, CountEffectRoots(cascadeEffect.name));
                    yield return null;
                }
                Need(!game.IsBusy, "cascade_pop_settled", "IsBusy=" + game.IsBusy + " running=" + game.IsRunning);
                if (HasNewEffectRoot(cascadeEffect.name, cascadeRootsBeforeIds)) cascadeRootSpawned = true;
                float missionAfterCascade = missions.GetProgress(RuneCascadeGame.MissionId).value;
                int cascadeRootsAfter = CountEffectRoots(cascadeEffect.name);
                Check("cascade_combo_and_score", game.LastCascadeDepth >= 2 && game.MaxCombo >= 2 && game.TotalCascades >= cascadesBefore + 1
                    && game.ClearedThisRound >= 6 && game.Score >= 100 && game.Combo == 0,
                    "depth=" + game.LastCascadeDepth + " maxCombo=" + game.MaxCombo + " totalCascades=" + game.TotalCascades
                    + " cleared=" + game.ClearedThisRound + " score=" + game.Score + " combo=" + game.Combo);
                Check("cascade_feedback_and_effects", cascadeEvents - cascadeEventsBefore >= 1 && cascadeRootSpawned
                    && missionAfterCascade == Mathf.Min(30f, missionBeforeCascade + game.ClearedThisRound),
                    "cascadeEvents=+" + (cascadeEvents - cascadeEventsBefore) + " newCascadeEffect=" + cascadeRootSpawned
                    + " roots existing=" + cascadeRootsBefore + " peak=" + cascadeRootPeak + " atSettle=" + cascadeRootsAfter
                    + " mission " + missionBeforeCascade + "->" + missionAfterCascade + " cleared=" + game.ClearedThisRound);
                Check("cascade_board_consistent", BoardConsistent(game, sprites) && game.IsRunning && game.MovesLeft == 14
                    && game.StatusMessage == "Tap a matching rune group",
                    "consistent=" + BoardConsistent(game, sprites) + " running=" + game.IsRunning + " moves=" + game.MovesLeft
                    + " status='" + game.StatusMessage + "'");

                // ---- Win round with 6 scripted moves (4-rune groups) ----
                var live = new SerializedObject(game);
                live.FindProperty("startingMoves").intValue = 6;
                live.FindProperty("targetScore").intValue = 150;
                live.ApplyModifiedPropertiesWithoutUndo();
                game.Restart();
                yield return new WaitForSeconds(0.25f);
                Need(game.MovesLeft == 6 && game.TargetScore == 150 && targetText.text == "Target 150" && movesText.text == "Moves 6"
                    && statusText.text == "Tap a matching rune group" && !resultPanel.activeSelf,
                    "win_round_start", "moves=" + game.MovesLeft + " target=" + game.TargetScore + " targetText='" + targetText.text
                    + "' movesText='" + movesText.text + "' status='" + statusText.text + "'");

                float missionBeforeWinRound = missions.GetProgress(RuneCascadeGame.MissionId).value;
                for (int move = 0; move < 6; move++)
                {
                    Need(game.IsRunning && !game.IsBusy, "win_move_" + move + "_ready", "running=" + game.IsRunning + " busy=" + game.IsBusy);
                    Need(game.SetBoard(FourGroupBoard(size, 4)) && game.GroupSizeAt(0, 0) == 4,
                        "win_move_" + move + "_board", "4-rune group loaded at top row, groupSize=" + game.GroupSizeAt(0, 0));
                    int scoreBefore = game.Score;
                    Need(game.TryPop(0, 0), "win_move_" + move + "_pop", "TryPop(0,0) accepted.");
                    yield return WaitIdle(game, 15f, "win_move_" + move);
                    bool gainOk = game.Score >= scoreBefore + 40;
                    Check("win_move_" + move + "_score", gainOk, "score " + scoreBefore + " -> " + game.Score + " movesLeft=" + game.MovesLeft);
                }

                int winScore = game.Score;
                bool won = !game.IsRunning && game.LastRoundWon && game.LastRewardGranted && game.Wins == 1
                    && game.BestScore == winScore && winScore >= 240 && game.ClearedThisRound >= 24;
                Check("win_state", won, "running=" + game.IsRunning + " won=" + game.LastRoundWon + " rewardGranted=" + game.LastRewardGranted
                    + " wins=" + game.Wins + " best=" + game.BestScore + " score=" + winScore + " cleared=" + game.ClearedThisRound);
                Check("win_result_panel", resultPanel.activeSelf && resultTitleText.text == "Cascade Complete!"
                    && resultText.text.Contains("Score: " + winScore) && resultText.text.Contains("Target: 150")
                    && resultText.text.Contains("Best cascade:") && rewardText.text == "+40 Rune Coins"
                    && statusText.text == "Target reached!",
                    "title='" + resultTitleText.text + "' result='" + resultText.text.Replace("\n", " | ") + "' reward='"
                    + rewardText.text + "' status='" + statusText.text + "'");
                float missionAfterWin = missions.GetProgress(RuneCascadeGame.MissionId).value;
                Check("win_rewards_and_achievement", currency.Get(RuneCascadeGame.CurrencyId) == 60 && coinText.text == "60"
                    && achievements.IsUnlocked(RuneCascadeGame.AchievementId) && winEvents == 1 && game.IsMissionClaimable
                    && claimButton.interactable && claimButtonLabel.text == "Claim +50"
                    && missionAfterWin >= 30f && missionText.text.Contains("(30/30)") && missionText.text.Contains("Ready!"),
                    "coins=" + currency.Get(RuneCascadeGame.CurrencyId) + " coinText='" + coinText.text + "' achievement="
                    + achievements.IsUnlocked(RuneCascadeGame.AchievementId) + " winEvents=" + winEvents + " mission=" + missionAfterWin
                    + " claimable=" + game.IsMissionClaimable + " claimLabel='" + claimButtonLabel.text + "' missionText='" + missionText.text + "'");
                Check("win_hud_and_save", scoreText.text == "Score " + winScore && movesText.text == "Moves 0"
                    && bestText.text == "Best " + winScore && targetText.text == "Target 150" && save.HasSave(GameKitRuneCascadeChecks.TestSlot),
                    "score='" + scoreText.text + "' moves='" + movesText.text + "' best='" + bestText.text + "' target='" + targetText.text
                    + "' slot79Exists=" + save.HasSave(GameKitRuneCascadeChecks.TestSlot));
                Check("win_analytics", analytics.LocalEvents.Any(e => e.eventName == RuneCascadeGame.StartedAnalyticsEvent)
                    && analytics.LocalEvents.Any(e => e.eventName == RuneCascadeGame.WonAnalyticsEvent),
                    "localEvents=" + string.Join(",", analytics.LocalEvents.Select(e => e.eventName).ToArray()));
                int winEffectRoots = CountEffectRoots(winEffect.name);
                int winCoinsRoots = CountEffectRoots(winCoinsEffect.name);
                Check("win_effects_spawned", winEffectRoots > 0 && winCoinsRoots > 0,
                    "winEffect=" + winEffect.name + " instances=" + winEffectRoots + " winCoins=" + winCoinsEffect.name + " instances=" + winCoinsRoots);
                Check("win_mission_progress", Mathf.Min(30f, missionBeforeWinRound + game.ClearedThisRound) == missionAfterWin,
                    "mission before=" + missionBeforeWinRound + " cleared=" + game.ClearedThisRound + " after=" + missionAfterWin);

                bool duplicateBlocked = !grants.Grant(RuneCascadeGame.WinRewardTransactionPrefix + 1,
                    new Reward { type = RewardType.Currency, id = RuneCascadeGame.CurrencyId, amount = 40 })
                    && currency.Get(RuneCascadeGame.CurrencyId) == 60;
                Check("duplicate_win_reward_blocked", duplicateBlocked,
                    "Re-granting transaction 'rune_cascade:win:1' returned false; coins=" + currency.Get(RuneCascadeGame.CurrencyId));

                // ---- Mission claim ----
                int claimRootsBefore = CountEffectRoots(claimEffect.name);
                game.ClaimMission();
                int claimRootsAfter = CountEffectRoots(claimEffect.name);
                Check("claim_effect_spawned", claimRootsAfter - claimRootsBefore > 0,
                    "claimEffect=" + claimEffect.name + " instances=+" + (claimRootsAfter - claimRootsBefore));
                Check("mission_claim_grants_reward", currency.Get(RuneCascadeGame.CurrencyId) == 110 && coinText.text == "110" && game.IsMissionClaimed
                    && !claimButton.interactable && claimButtonLabel.text == "Claimed" && missionText.text.Contains("Claimed")
                    && statusText.text == "Mission reward claimed!"
                    && analytics.LocalEvents.Any(e => e.eventName == RuneCascadeGame.MissionClaimedAnalyticsEvent),
                    "coins=" + currency.Get(RuneCascadeGame.CurrencyId) + " coinText='" + coinText.text + "' claimed=" + game.IsMissionClaimed
                    + " claimInteractable=" + claimButton.interactable + " label='" + claimButtonLabel.text + "' missionText='"
                    + missionText.text + "' status='" + statusText.text + "'");
                game.ClaimMission();
                Check("mission_cannot_claim_twice", currency.Get(RuneCascadeGame.CurrencyId) == 110
                    && statusText.text == "Mission reward is not ready",
                    "Second ClaimMission() left coins=" + currency.Get(RuneCascadeGame.CurrencyId) + " status='" + statusText.text + "'");

                // ---- Save and reload ----
                int winsBefore = game.Wins;
                int bestBefore = game.BestScore;
                int clearedBefore = game.TotalRunesCleared;
                int cascadesBeforeSave = game.TotalCascades;
                save.Save();
                bool loaded = save.Load();
                bool reloadOk = loaded && game.Wins == winsBefore && game.BestScore == bestBefore
                    && game.TotalRunesCleared == clearedBefore && game.TotalCascades == cascadesBeforeSave
                    && currency.Get(RuneCascadeGame.CurrencyId) == 110 && game.IsMissionClaimed
                    && achievements.IsUnlocked(RuneCascadeGame.AchievementId)
                    && !grants.Grant(RuneCascadeGame.WinRewardTransactionPrefix + 1,
                        new Reward { type = RewardType.Currency, id = RuneCascadeGame.CurrencyId, amount = 40 });
                Check("reload_restores_state", reloadOk,
                    "loaded=" + loaded + " wins=" + game.Wins + " best=" + game.BestScore + " cleared=" + game.TotalRunesCleared
                    + " cascades=" + game.TotalCascades + " coins=" + currency.Get(RuneCascadeGame.CurrencyId)
                    + " claimed=" + game.IsMissionClaimed + " achievement=" + achievements.IsUnlocked(RuneCascadeGame.AchievementId));

                // ---- Restart after reload: board resets, meta progress stays ----
                game.Restart();
                yield return new WaitForSeconds(0.25f);
                Check("restart_resets_round_keeps_meta", game.IsRunning && !game.IsBusy && game.Score == 0 && game.MovesLeft == 6
                    && game.TargetScore == 150 && game.Wins == 1 && game.BestScore == bestBefore
                    && currency.Get(RuneCascadeGame.CurrencyId) == 110 && !resultPanel.activeSelf
                    && BoardConsistent(game, sprites) && game.HasPlayableGroup()
                    && scoreText.text == "Score 0" && movesText.text == "Moves 6" && bestText.text == "Best " + bestBefore
                    && coinText.text == "110" && missionText.text.Contains("Claimed") && statusText.text == "Tap a matching rune group",
                    "running=" + game.IsRunning + " score=" + game.Score + " moves=" + game.MovesLeft + " wins=" + game.Wins
                    + " best=" + game.BestScore + " coins=" + currency.Get(RuneCascadeGame.CurrencyId)
                    + " panelHidden=" + !resultPanel.activeSelf + " bestText='" + bestText.text + "' missionText='" + missionText.text + "'");

                // ---- Loss round: last move falls short of an unreachable target ----
                var lossSetup = new SerializedObject(game);
                lossSetup.FindProperty("startingMoves").intValue = 1;
                lossSetup.FindProperty("targetScore").intValue = 100000;
                lossSetup.ApplyModifiedPropertiesWithoutUndo();
                game.Restart();
                yield return new WaitForSeconds(0.2f);
                Need(game.MovesLeft == 1 && game.TargetScore == 100000 && targetText.text == "Target 100000" && movesText.text == "Moves 1"
                    && game.IsRunning && !resultPanel.activeSelf,
                    "loss_round_start", "moves=" + game.MovesLeft + " target=" + game.TargetScore + " targetText='" + targetText.text
                    + "' movesText='" + movesText.text + "' panelHidden=" + !resultPanel.activeSelf);
                int winEventsBeforeLoss = winEvents;
                Need(game.SetBoard(FourGroupBoard(size, 3)) && game.TryPop(0, 0), "loss_round_pop", "Pop the scripted 4-group on the only move.");
                yield return WaitIdle(game, 15f, "loss_round");
                Check("loss_state", !game.IsRunning && !game.LastRoundWon && !game.LastRewardGranted && winEvents == winEventsBeforeLoss
                    && currency.Get(RuneCascadeGame.CurrencyId) == 110 && game.Wins == 1
                    && game.BestScore == Mathf.Max(bestBefore, game.Score)
                    && analytics.LocalEvents.Any(e => e.eventName == RuneCascadeGame.LostAnalyticsEvent),
                    "running=" + game.IsRunning + " won=" + game.LastRoundWon + " rewardGranted=" + game.LastRewardGranted
                    + " winEvents=+" + (winEvents - winEventsBeforeLoss) + " coins=" + currency.Get(RuneCascadeGame.CurrencyId)
                    + " wins=" + game.Wins + " best=" + game.BestScore);
                Check("loss_result_panel", resultPanel.activeSelf && resultTitleText.text == "Out of Moves!"
                    && resultText.text.Contains("Score: " + game.Score) && resultText.text.Contains("Target: 100000")
                    && rewardText.text == "No reward this time" && statusText.text == "Out of moves!"
                    && scoreText.text == "Score " + game.Score && movesText.text == "Moves 0" && bestText.text == "Best " + game.BestScore,
                    "title='" + resultTitleText.text + "' result='" + resultText.text.Replace("\n", " | ") + "' reward='"
                    + rewardText.text + "' status='" + statusText.text + "' bestText='" + bestText.text + "'");

                game.Restart();
                yield return new WaitForSeconds(0.2f);
                Check("restart_after_loss", game.IsRunning && !game.IsBusy && game.Score == 0 && game.MovesLeft == 1
                    && game.TargetScore == 100000 && !resultPanel.activeSelf && game.Wins == 1
                    && currency.Get(RuneCascadeGame.CurrencyId) == 110 && BoardConsistent(game, sprites),
                    "running=" + game.IsRunning + " score=" + game.Score + " moves=" + game.MovesLeft + " panelHidden="
                    + !resultPanel.activeSelf + " coins=" + currency.Get(RuneCascadeGame.CurrencyId));

                Check("clip_and_cue_ids", serialized.FindProperty("popClip").objectReferenceValue != null
                    && serialized.FindProperty("cascadeClip").objectReferenceValue != null
                    && serialized.FindProperty("missClip").objectReferenceValue != null
                    && serialized.FindProperty("winClip").objectReferenceValue != null
                    && popEvents >= 8 && cascadeEvents >= 1 && missEvents == 2 && winEvents == 1,
                    "clips wired; popEvents=" + popEvents + " cascadeEvents=" + cascadeEvents + " missEvents=" + missEvents + " winEvents=" + winEvents);
            }
            finally
            {
                if (subscribed && audio != null) audio.SfxPlayed -= OnSound;
            }
        }
    }
}
#endif
