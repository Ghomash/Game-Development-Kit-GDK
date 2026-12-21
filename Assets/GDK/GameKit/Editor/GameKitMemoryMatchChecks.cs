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
using UnityEngine.SceneManagement;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Play Mode checks for the Gem Memory mini-game (Gem Match / Memory Match).
    /// Uses test save slot 78 and deletes it afterwards. Main save slot 0 is never touched.
    /// Run from Ghomash/GameKit/Checks/Run Memory Match Checks.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitMemoryMatchChecks
    {
        private const string StateKey = "GDK.MemoryMatchChecks";
        private const string ReportPath = "Assets/GameKit/AI/MemoryMatchChecksReport.json";
        private const int TestSlot = 78;

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        public sealed class MemoryMatchCheck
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
            public List<MemoryMatchCheck> checks = new List<MemoryMatchCheck>();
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

        private static MemoryMatchCheckRunner runner;

        static GameKitMemoryMatchChecks()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Samples/Run Memory Match Checks")]
        public static void StartChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before running Memory Match checks.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameKitMemoryMatchBuilder.ScenePath) == null)
            {
                Debug.LogError("Missing Gem Memory scene. Build it from Ghomash/GameKit/Mini Game/Build Memory Match first.");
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
                if (save == null) throw new InvalidOperationException("The Gem Memory scene has no SaveSystem.");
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
                state.deadline = DateTime.UtcNow.AddSeconds(60).Ticks;
                runner = null;
                Store(state);
                EditorApplication.update += Tick;
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                Debug.LogError("[GameKit][MemoryMatchChecks] " + exception.Message);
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
                state.checks.Add(new MemoryMatchCheck
                {
                    name = "timeout",
                    passed = false,
                    detail = "Timed out waiting for the Gem Memory Play Mode check."
                });
                BeginLeave(state);
                return;
            }
            if (!EditorApplication.isPlaying) return;

            if (state.phase == 0)
            {
                MemoryMatchGame[] games = UnityEngine.Object.FindObjectsByType<MemoryMatchGame>(FindObjectsSortMode.None);
                if (games.Length != 1 || !games[0].IsReady || !games[0].IsRunning) return;
                var runnerObject = new GameObject("MemoryMatchCheckRunner");
                runnerObject.hideFlags = HideFlags.HideAndDontSave;
                runner = runnerObject.AddComponent<MemoryMatchCheckRunner>();
                runner.Begin(games[0]);
                state.phase = 1;
                state.deadline = DateTime.UtcNow.AddSeconds(60).Ticks;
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
                foreach (string pattern in new[] { "gamekit_slot_78.json", "gamekit_slot_78.json.*" })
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
                state.checks.Add(new MemoryMatchCheck
                {
                    name = "main_slot_0_untouched",
                    passed = mainUnchanged,
                    detail = "slot 0 before=" + state.mainSlotBefore + " after=" + mainAfter
                });

                var report = new Report
                {
                    generatedAtUtc = DateTime.UtcNow.ToString("O"),
                    scene = GameKitMemoryMatchBuilder.ScenePath,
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
                Debug.Log("[GameKit][MemoryMatchChecks] status=" + report.status + " passed=" + report.passed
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

    internal sealed class MemoryMatchCheckRunner : MonoBehaviour
    {
        public bool Done { get; private set; }
        public readonly List<GameKitMemoryMatchChecks.MemoryMatchCheck> checks = new List<GameKitMemoryMatchChecks.MemoryMatchCheck>();

        private int flipEvents;
        private int matchEvents;
        private int missEvents;
        private int winEvents;
        private AudioClip matchClip;
        private AudioManager audio;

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
            checks.Add(new GameKitMemoryMatchChecks.MemoryMatchCheck { name = name, passed = passed, detail = detail });
        }

        private void Need(bool condition, string name, string detail)
        {
            Check(name, condition, detail);
            if (!condition) throw new InvalidOperationException(name + " failed: " + detail);
        }

        private void OnSound(AudioCue cue)
        {
            if (cue == null) return;
            if (cue.id == MemoryMatchGame.FlipCueId) flipEvents++;
            if (cue.id == MemoryMatchGame.MatchCueId) matchEvents++;
            if (cue.id == MemoryMatchGame.MissCueId) missEvents++;
            if (cue.id == MemoryMatchGame.WinCueId) winEvents++;
        }

        private IEnumerator Run(MemoryMatchGame game)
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
                matchClip = serialized.FindProperty("matchClip").objectReferenceValue as AudioClip;
                GameObject matchEffect = serialized.FindProperty("matchEffect").objectReferenceValue as GameObject;
                GameObject flipEffect = serialized.FindProperty("flipEffect").objectReferenceValue as GameObject;
                GameObject winEffect = serialized.FindProperty("winEffect").objectReferenceValue as GameObject;
                GameObject winCoinsEffect = serialized.FindProperty("winCoinsEffect").objectReferenceValue as GameObject;
                GameObject claimEffect = serialized.FindProperty("claimEffect").objectReferenceValue as GameObject;
                UnityEngine.Canvas canvas = game.GetComponentInChildren<UnityEngine.Canvas>(true);
                TMP_Text coinText = serialized.FindProperty("coinText").objectReferenceValue as TMP_Text;
                TMP_Text pairsText = serialized.FindProperty("pairsText").objectReferenceValue as TMP_Text;
                TMP_Text movesText = serialized.FindProperty("movesText").objectReferenceValue as TMP_Text;
                TMP_Text bestText = serialized.FindProperty("bestText").objectReferenceValue as TMP_Text;
                TMP_Text timerText = serialized.FindProperty("timerText").objectReferenceValue as TMP_Text;
                TMP_Text missionText = serialized.FindProperty("missionText").objectReferenceValue as TMP_Text;
                TMP_Text statusText = serialized.FindProperty("statusText").objectReferenceValue as TMP_Text;
                GameObject resultPanel = serialized.FindProperty("resultPanel").objectReferenceValue as GameObject;
                TMP_Text resultTitleText = serialized.FindProperty("resultTitleText").objectReferenceValue as TMP_Text;
                TMP_Text resultText = serialized.FindProperty("resultText").objectReferenceValue as TMP_Text;
                TMP_Text rewardText = serialized.FindProperty("rewardText").objectReferenceValue as TMP_Text;
                UnityEngine.UI.Button claimButton = serialized.FindProperty("claimButton").objectReferenceValue as UnityEngine.UI.Button;
                TMP_Text claimButtonLabel = serialized.FindProperty("claimButtonLabel").objectReferenceValue as TMP_Text;
                float mismatchDelay = serialized.FindProperty("mismatchDelay").floatValue;
                Sprite[] faces = new Sprite[game.Pairs];
                SerializedProperty facesProperty = serialized.FindProperty("cardFaces");
                for (int i = 0; i < faces.Length; i++)
                    faces[i] = facesProperty.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;

                Need(save != null && currency != null && grants != null && missions != null && achievements != null && analytics != null && audio != null,
                    "required_services", "Save=" + (save != null) + " Currency=" + (currency != null) + " RewardGrants=" + (grants != null)
                    + " Missions=" + (missions != null) + " Achievements=" + (achievements != null) + " Analytics=" + (analytics != null) + " Audio=" + (audio != null));
                Need(save.ActiveSlot == 78, "test_slot_isolation", "ActiveSlot=" + save.ActiveSlot + " path=" + save.GetPath(save.ActiveSlot));
                Need(coinText != null && pairsText != null && movesText != null && bestText != null && timerText != null && missionText != null
                    && statusText != null && resultPanel != null && resultTitleText != null && resultText != null && rewardText != null
                    && claimButton != null && claimButtonLabel != null,
                    "ui_references_wired", "All HUD and result panel text references are assigned.");
                Need(matchClip != null && matchEffect != null, "feedback_assets_wired", "matchClip=" + (matchClip == null ? "null" : matchClip.name)
                    + " matchEffect=" + (matchEffect == null ? "null" : matchEffect.name));
                Need(flipEffect != null && winEffect != null && winCoinsEffect != null && claimEffect != null, "effects_wired",
                    "flip=" + (flipEffect == null ? "null" : flipEffect.name) + " win=" + (winEffect == null ? "null" : winEffect.name)
                    + " winCoins=" + (winCoinsEffect == null ? "null" : winCoinsEffect.name) + " claim=" + (claimEffect == null ? "null" : claimEffect.name));
                Need(canvas != null && canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceCamera && canvas.worldCamera != null && canvas.planeDistance > 0f,
                    "canvas_camera_for_effects", "canvas=" + (canvas == null ? "null" : canvas.name) + " mode=" + (canvas == null ? "null" : canvas.renderMode.ToString())
                    + " camera=" + (canvas == null || canvas.worldCamera == null ? "null" : canvas.worldCamera.name) + " planeDistance=" + (canvas == null ? 0f : canvas.planeDistance));
                Need(game.CardCount == 12 && game.Pairs == 6, "board_dimensions", "cards=" + game.CardCount + " pairs=" + game.Pairs);
                Need(faces.All(face => face != null), "card_faces_loaded", string.Join(", ", faces.Select(face => face == null ? "null" : face.name).ToArray()));

                // Deck has each pair exactly twice, and every card is face down at round start.
                var faceCounts = new Dictionary<Sprite, int>();
                bool cardsHidden = true;
                bool visualsOk = true;
                for (int i = 0; i < game.CardCount; i++)
                {
                    MemoryMatchCard card = game.CardAt(i);
                    if (card == null) { cardsHidden = false; continue; }
                    if (card.State != MemoryMatchCardState.Hidden) cardsHidden = false;
                    if (card.BackImage == null || !card.BackImage.enabled || card.BackImage.sprite == null) visualsOk = false;
                    if (card.BackEmblem == null || !card.BackEmblem.enabled) visualsOk = false;
                    if (card.FaceImage == null || card.FaceImage.enabled || card.FaceImage.sprite == null) visualsOk = false;
                    if (card.FrontImage == null) visualsOk = false;
                    Sprite face = card.FaceSprite;
                    int count;
                    faceCounts.TryGetValue(face, out count);
                    faceCounts[face] = count + 1;
                }
                bool pairsTwice = faceCounts.Count == game.Pairs && faceCounts.Values.All(value => value == 2);
                Check("deck_has_two_of_each_face", pairsTwice, "distinctFaces=" + faceCounts.Count + " counts=" + string.Join(",", faceCounts.Values.Select(v => v.ToString()).ToArray()));
                Check("cards_start_face_down", cardsHidden && visualsOk && !resultPanel.activeSelf,
                    "allHidden=" + cardsHidden + " backVisibleFrontHidden=" + visualsOk + " resultPanelHidden=" + !resultPanel.activeSelf);
                Check("hud_start_state", coinText.text == "0" && pairsText.text == "Pairs 0/6" && movesText.text == "Moves 0"
                    && bestText.text == "Best -" && missionText.text.Contains("(0/10)") && timerText.text.EndsWith("s")
                    && currency.Get(MemoryMatchGame.CurrencyId) == 0 && game.TimeLeft > 70f,
                    "coins='" + coinText.text + "' pairs='" + pairsText.text + "' moves='" + movesText.text + "' best='" + bestText.text
                    + "' timer='" + timerText.text + "' mission='" + missionText.text + "' status='" + statusText.text + "'");

                audio.SfxPlayed += OnSound;
                subscribed = true;

                // ---- First pair: match ----
                int firstA = -1, firstB = -1;
                for (int i = 0; i < game.CardCount && firstA < 0; i++)
                    for (int j = i + 1; j < game.CardCount; j++)
                        if (game.FaceIndexOf(i) == game.FaceIndexOf(j)) { firstA = i; firstB = j; break; }

                int effectsBefore = CountEffectRoots(matchEffect.name);
                Need(game.SelectCard(firstA), "first_card_flip", "SelectCard(" + firstA + ") accepted.");
                int flipEffectsAfter = CountEffectRoots(flipEffect.name);
                Check("flip_effect_spawned", flipEffectsAfter > 0, "flipEffect=" + flipEffect.name + " instances=" + flipEffectsAfter);
                MemoryMatchCard cardA = game.CardAt(firstA);
                MemoryMatchCard cardB = game.CardAt(firstB);
                Check("first_card_revealed", cardA.State == MemoryMatchCardState.Revealed && cardA.FaceImage.enabled && !cardA.BackImage.enabled
                    && cardA.BackEmblem != null && !cardA.BackEmblem.enabled
                    && cardA.FaceImage.sprite == cardA.FaceSprite && game.Matches == 0 && game.Attempts == 0 && flipEvents == 1
                    && !game.SelectCard(firstA), "state=" + cardA.State + " faceEnabled=" + cardA.FaceImage.enabled
                    + " flipEvents=" + flipEvents + " reselectRejected=" + !game.SelectCard(firstA));

                Need(game.SelectCard(firstB), "second_card_flip", "SelectCard(" + firstB + ") accepted.");
                bool matched = cardA.State == MemoryMatchCardState.Matched && cardB.State == MemoryMatchCardState.Matched
                    && cardA.FaceImage.enabled && cardB.FaceImage.enabled
                    && cardA.BackEmblem != null && !cardA.BackEmblem.enabled && cardB.BackEmblem != null && !cardB.BackEmblem.enabled;
                int effectsAfterMatch = CountEffectRoots(matchEffect.name);
                Check("match_resolves_pair", matched && game.Matches == 1 && game.Attempts == 1 && game.IsRunning
                    && pairsText.text == "Pairs 1/6" && movesText.text == "Moves 1",
                    "states=" + cardA.State + "/" + cardB.State + " matches=" + game.Matches + " attempts=" + game.Attempts
                    + " pairsText='" + pairsText.text + "' movesText='" + movesText.text + "'");
                // Flip and match share the StarPoof prefab: 2 flip instances + 2 match instances expected after a match.
                int expectedNewEffects = flipEffect.name == matchEffect.name ? 4 : 2;
                Check("match_feedback", flipEvents == 2 && matchEvents == 1 && effectsAfterMatch - effectsBefore >= expectedNewEffects && game.StatusMessage == "Match!",
                    "flipEvents=" + flipEvents + " matchEvents=" + matchEvents + " newEffects=" + (effectsAfterMatch - effectsBefore)
                    + " status='" + game.StatusMessage + "'");
                MissionProgress progress = missions.GetProgress(MemoryMatchGame.MissionId);
                Check("match_reports_mission", progress != null && Mathf.Approximately(progress.value, 1f) && currency.Get(MemoryMatchGame.CurrencyId) == 0,
                    "missionProgress=" + (progress == null ? "null" : progress.value.ToString()) + " coins=" + currency.Get(MemoryMatchGame.CurrencyId));

                // ---- Mismatch pair ----
                int missA = -1, missB = -1;
                for (int i = 0; i < game.CardCount && missA < 0; i++)
                {
                    if (game.CardAt(i).State != MemoryMatchCardState.Hidden) continue;
                    for (int j = i + 1; j < game.CardCount; j++)
                    {
                        if (game.CardAt(j).State != MemoryMatchCardState.Hidden) continue;
                        if (game.FaceIndexOf(i) != game.FaceIndexOf(j)) { missA = i; missB = j; break; }
                    }
                }
                Need(missA >= 0 && missB >= 0, "mismatch_pair_found", "missA=" + missA + " missB=" + missB);
                Need(game.SelectCard(missA) && game.SelectCard(missB), "mismatch_cards_selected", "Both mismatch cards were accepted.");
                bool mismatchBusy = game.IsBusy && game.Attempts == 2 && game.Matches == 1 && missEvents == 1
                    && game.CardAt(missA).State == MemoryMatchCardState.Revealed && game.CardAt(missB).State == MemoryMatchCardState.Revealed
                    && !game.SelectCard(missA);
                Check("mismatch_locks_board", mismatchBusy, "busy=" + game.IsBusy + " attempts=" + game.Attempts + " missEvents=" + missEvents
                    + " status='" + game.StatusMessage + "'");
                yield return new WaitForSeconds(mismatchDelay + 0.45f);
                bool mismatchHidden = !game.IsBusy && game.CardAt(missA).State == MemoryMatchCardState.Hidden && game.CardAt(missB).State == MemoryMatchCardState.Hidden
                    && game.CardAt(missA).BackImage.enabled && game.CardAt(missA).BackEmblem != null && game.CardAt(missA).BackEmblem.enabled
                    && !game.CardAt(missA).FaceImage.enabled && game.Matches == 1 && game.Attempts == 2;
                Check("mismatch_flips_back", mismatchHidden, "busy=" + game.IsBusy + " states=" + game.CardAt(missA).State + "/" + game.CardAt(missB).State
                    + " matches=" + game.Matches + " attempts=" + game.Attempts + " status='" + game.StatusMessage + "'");

                // ---- Finish the round: solve every remaining pair ----
                int guard = 0;
                while (game.IsRunning && guard++ < 20)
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
                    Need(game.SelectCard(a) && game.SelectCard(b), "solve_pair_" + guard, "Solved hidden pair " + a + "/" + b);
                }

                bool won = !game.IsRunning && game.LastRoundWon && game.LastRewardGranted && game.Matches == 6 && game.Attempts == 7;
                Check("win_state", won, "running=" + game.IsRunning + " won=" + game.LastRoundWon + " rewardGranted=" + game.LastRewardGranted
                    + " matches=" + game.Matches + " attempts=" + game.Attempts + " wins=" + game.Wins + " bestMoves=" + game.BestMoves);
                Check("win_result_panel", resultPanel.activeSelf && resultTitleText.text == "You Win!"
                    && resultText.text.Contains("Moves: 7") && resultText.text.Contains("Pairs: 6/6") && rewardText.text.Contains("+25")
                    && statusText.text == "All pairs found!",
                    "title='" + resultTitleText.text + "' result='" + resultText.text.Replace("\n", " | ") + "' reward='" + rewardText.text + "' status='" + statusText.text + "'");
                Check("win_rewards", currency.Get(MemoryMatchGame.CurrencyId) == 50 && coinText.text == "50"
                    && achievements.IsUnlocked(MemoryMatchGame.AchievementId) && winEvents == 1,
                    "coins=" + currency.Get(MemoryMatchGame.CurrencyId) + " coinText='" + coinText.text + "' achievement="
                    + achievements.IsUnlocked(MemoryMatchGame.AchievementId) + " winEvents=" + winEvents + " (win 25 + first win achievement 25)");
                Check("win_hud_and_save", pairsText.text == "Pairs 6/6" && movesText.text == "Moves 7" && bestText.text == "Best 7 moves"
                    && missionText.text.Contains("(6/10)") && !claimButton.interactable && save.HasSave(78),
                    "pairs='" + pairsText.text + "' moves='" + movesText.text + "' best='" + bestText.text + "' mission='" + missionText.text
                    + "' claimInteractable=" + claimButton.interactable + " slot78Exists=" + save.HasSave(78));
                Check("win_analytics", analytics.LocalEvents.Any(e => e.eventName == MemoryMatchGame.WonAnalyticsEvent),
                    "localEvents=" + string.Join(",", analytics.LocalEvents.Select(e => e.eventName).ToArray()));
                int winEffects = CountEffectRoots(winEffect.name);
                int winCoinsEffects = CountEffectRoots(winCoinsEffect.name);
                Check("win_effects_spawned", winEffects > 0 && winCoinsEffects > 0,
                    "winEffect=" + winEffect.name + " instances=" + winEffects + " winCoins=" + winCoinsEffect.name + " instances=" + winCoinsEffects);

                bool duplicateBlocked = !grants.Grant(MemoryMatchGame.WinRewardTransactionPrefix + 1,
                    new Reward { type = RewardType.Currency, id = MemoryMatchGame.CurrencyId, amount = 25 })
                    && currency.Get(MemoryMatchGame.CurrencyId) == 50;
                Check("duplicate_win_reward_blocked", duplicateBlocked, "Re-granting transaction 'memory_match:win:1' returned false; coins=" + currency.Get(MemoryMatchGame.CurrencyId));

                // ---- Play again and win a second round ----
                game.Restart();
                Check("restart_resets_board", game.IsRunning && game.Matches == 0 && game.Attempts == 0 && !resultPanel.activeSelf
                    && game.Wins == 1 && game.BestMoves == 7 && currency.Get(MemoryMatchGame.CurrencyId) == 50
                    && pairsText.text == "Pairs 0/6" && movesText.text == "Moves 0"
                    && Enumerable.Range(0, game.CardCount).All(i => game.CardAt(i).State == MemoryMatchCardState.Hidden),
                    "running=" + game.IsRunning + " matches=" + game.Matches + " attempts=" + game.Attempts + " panelHidden=" + !resultPanel.activeSelf
                    + " wins=" + game.Wins + " bestMoves=" + game.BestMoves + " coins=" + currency.Get(MemoryMatchGame.CurrencyId));

                guard = 0;
                while (game.IsRunning && guard++ < 20)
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
                    Need(game.SelectCard(a) && game.SelectCard(b), "solve_second_round_pair_" + guard, "Solved hidden pair " + a + "/" + b);
                }

                MissionProgress afterSecond = missions.GetProgress(MemoryMatchGame.MissionId);
                Check("second_win_and_mission_ready", !game.IsRunning && game.LastRoundWon && game.Wins == 2 && game.BestMoves == 6
                    && currency.Get(MemoryMatchGame.CurrencyId) == 75 && afterSecond != null && Mathf.Approximately(afterSecond.value, 10f)
                    && game.IsMissionClaimable && claimButton.interactable && claimButtonLabel.text == "Claim +50" && missionText.text.Contains("Ready"),
                    "wins=" + game.Wins + " bestMoves=" + game.BestMoves + " coins=" + currency.Get(MemoryMatchGame.CurrencyId)
                    + " mission=" + (afterSecond == null ? "null" : afterSecond.value.ToString()) + " claimable=" + game.IsMissionClaimable
                    + " claimInteractable=" + claimButton.interactable + " label='" + claimButtonLabel.text + "' missionText='" + missionText.text + "'");

                game.ClaimMission();
                int claimEffects = CountEffectRoots(claimEffect.name);
                Check("claim_effect_spawned", claimEffects > 0, "claimEffect=" + claimEffect.name + " instances=" + claimEffects);
                Check("mission_claim_grants_reward", currency.Get(MemoryMatchGame.CurrencyId) == 125 && game.IsMissionClaimed
                    && !claimButton.interactable && claimButtonLabel.text == "Claimed" && missionText.text.Contains("Claimed")
                    && analytics.LocalEvents.Any(e => e.eventName == MemoryMatchGame.MissionClaimedAnalyticsEvent),
                    "coins=" + currency.Get(MemoryMatchGame.CurrencyId) + " claimed=" + game.IsMissionClaimed
                    + " claimInteractable=" + claimButton.interactable + " label='" + claimButtonLabel.text + "' missionText='" + missionText.text + "'");
                game.ClaimMission();
                Check("mission_cannot_claim_twice", currency.Get(MemoryMatchGame.CurrencyId) == 125,
                    "Second ClaimMission() call left coins=" + currency.Get(MemoryMatchGame.CurrencyId));

                // ---- Save and reload ----
                int winsBefore = game.Wins;
                int bestBefore = game.BestMoves;
                int bestSecondsBefore = game.BestSeconds;
                int totalBefore = game.TotalPairsMatched;
                save.Save();
                bool loaded = save.Load();
                Check("reload_restores_state", loaded && game.Wins == winsBefore && game.BestMoves == bestBefore
                    && game.BestSeconds == bestSecondsBefore && game.TotalPairsMatched == totalBefore
                    && currency.Get(MemoryMatchGame.CurrencyId) == 125 && game.IsMissionClaimed
                    && achievements.IsUnlocked(MemoryMatchGame.AchievementId)
                    && !grants.Grant(MemoryMatchGame.WinRewardTransactionPrefix + 2,
                        new Reward { type = RewardType.Currency, id = MemoryMatchGame.CurrencyId, amount = 25 }),
                    "loaded=" + loaded + " wins=" + game.Wins + " bestMoves=" + game.BestMoves + " bestSeconds=" + game.BestSeconds
                    + " totalPairs=" + game.TotalPairsMatched + " coins=" + currency.Get(MemoryMatchGame.CurrencyId)
                    + " claimed=" + game.IsMissionClaimed + " achievement=" + achievements.IsUnlocked(MemoryMatchGame.AchievementId));

                // ---- Timeout round ----
                SerializedObject live = new SerializedObject(game);
                live.FindProperty("roundSeconds").floatValue = 0.3f;
                live.ApplyModifiedPropertiesWithoutUndo();
                game.Restart();
                Check("hud_after_reload", bestText.text == "Best 6 moves" && coinText.text == "125" && missionText.text.Contains("Claimed"),
                    "best='" + bestText.text + "' coins='" + coinText.text + "' mission='" + missionText.text + "'");
                yield return new WaitForSeconds(0.8f);
                Check("timeout_ends_round_without_reward", !game.IsRunning && !game.LastRoundWon && !game.LastRewardGranted
                    && currency.Get(MemoryMatchGame.CurrencyId) == 125 && game.Wins == 2 && resultPanel.activeSelf
                    && resultTitleText.text == "Time's Up!" && rewardText.text == "No reward this time"
                    && statusText.text == "Time's up!" && analytics.LocalEvents.Any(e => e.eventName == MemoryMatchGame.LostAnalyticsEvent),
                    "running=" + game.IsRunning + " won=" + game.LastRoundWon + " coins=" + currency.Get(MemoryMatchGame.CurrencyId)
                    + " wins=" + game.Wins + " title='" + resultTitleText.text + "' reward='" + rewardText.text
                    + "' status='" + statusText.text + "' panelVisible=" + resultPanel.activeSelf);

                game.Restart();
                Check("restart_after_timeout", game.IsRunning && game.TimeLeft > 0f && game.Matches == 0 && game.Attempts == 0 && !resultPanel.activeSelf,
                    "running=" + game.IsRunning + " timeLeft=" + game.TimeLeft + " matches=" + game.Matches + " attempts=" + game.Attempts);
            }
            finally
            {
                if (subscribed && audio != null) audio.SfxPlayed -= OnSound;
            }
        }

        private static int CountEffectRoots(string effectName)
        {
            string cloneName = effectName + "(Clone)";
            return SceneManager.GetActiveScene().GetRootGameObjects().Count(root => root.name == cloneName && root.activeInHierarchy);
        }
    }
}
#endif
