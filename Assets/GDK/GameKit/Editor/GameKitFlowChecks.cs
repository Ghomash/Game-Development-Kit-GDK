#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Play Mode check for the runtime core. Open a scene with GameKitRoot, enter Play Mode, then call Run().</summary>
    public static class GameKitFlowChecks
    {
        private const string ReportPath = "Assets/GameKit/AI/FlowChecksReport.json";
        private const int TestSlot = 92;

        [Serializable]
        public sealed class Report
        {
            public string generatedAtUtc;
            public int passed;
            public int failed;
            public int testSlot;
            public string mainSlotBefore;
            public string mainSlotAfter;
            public bool mainSlotUntouched;
            public string[] results;
        }

        public static void RunMenu()
        {
            Report report = Run();
            Debug.Log("[GameKit][FlowChecks] passed=" + report.passed + " failed=" + report.failed);
        }

        public static Report Run()
        {
            var results = new System.Collections.Generic.List<string>();
            int passed = 0;
            int failed = 0;
            string mainSlotPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
            string mainSlotBefore = HashFile(mainSlotPath);
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (ok) passed++; else failed++;
                results.Add((ok ? "PASS " : "FAIL ") + name + " | " + detail);
            };

            check("play_mode_active", EditorApplication.isPlaying, "isPlaying=" + EditorApplication.isPlaying);

            GameKitRuntime[] runtimes = UnityEngine.Object.FindObjectsByType<GameKitRuntime>(FindObjectsSortMode.None);
            check("one_runtime", runtimes.Length == 1, "count=" + runtimes.Length);
            if (runtimes.Length != 1) return Finish(passed, failed, results, mainSlotBefore, HashFile(mainSlotPath));

            GameKitRuntime runtime = runtimes[0];
            AudioManager audio = runtime.Get<AudioManager>();
            FeedbackManager feedback = runtime.Get<FeedbackManager>();
            GameStateManager state = runtime.Get<GameStateManager>();
            UIFlowManager flow = runtime.Get<UIFlowManager>();
            SaveSystem save = runtime.Get<SaveSystem>();
            check("audio_service", audio != null && audio.IsInitialized, audio == null ? "missing" : "initialized=" + audio.IsInitialized);
            check("feedback_service", feedback != null && feedback.IsInitialized, feedback == null ? "missing" : "initialized=" + feedback.IsInitialized);
            check("game_state_service", state != null && state.IsInitialized, state == null ? "missing" : "initialized=" + state.IsInitialized);
            check("ui_flow_service", flow != null && flow.IsInitialized, flow == null ? "missing" : "initialized=" + flow.IsInitialized);
            check("save_service", save != null && save.IsInitialized, save == null ? "missing" : "initialized=" + save.IsInitialized);

            // Pause / resume through the existing state API.
            if (state != null)
            {
                if (state.Current == GameState.Paused) state.SetState(GameState.Playing);
                state.SetPaused(true);
                bool paused = Time.timeScale == 0f && state.Current == GameState.Paused;
                state.SetPaused(false);
                bool resumed = Time.timeScale == 1f && state.Current == GameState.Playing;
                check("pause_resume", paused && resumed, "paused=" + paused + " resumed=" + resumed);
            }

            // Simulate a scene reload re-scan: services must not register twice.
            int registeredEvents = 0;
            int participantsBefore = runtime.SaveParticipants.Count;
            Action<GameKitServiceRegistered> handler = delegate(GameKitServiceRegistered e) { registeredEvents++; };
            runtime.Events.Subscribe(handler);
            try
            {
                runtime.ResetSceneServiceInitialization();
                runtime.InitializeSceneServices();
            }
            finally { runtime.Events.Unsubscribe(handler); }
            int participantsAfter = runtime.SaveParticipants.Count;
            check("no_duplicate_registration", registeredEvents == 0 && participantsAfter == participantsBefore,
                "registeredEvents=" + registeredEvents + " participants=" + participantsBefore + "->" + participantsAfter);

            // Audio and feedback calls complete without exceptions.
            bool audioOk = false;
            bool feedbackOk = false;
            try
            {
                if (audio != null) { audio.PlaySfx("ui_click"); audioOk = true; }
                if (feedback != null) { feedback.Play(FeedbackType.Click, Vector3.zero); feedbackOk = true; }
            }
            catch (Exception exception) { results.Add("INFO audio_feedback | " + exception.Message); }
            check("audio_feedback_play", audioOk && feedbackOk, "audio=" + audioOk + " feedback=" + feedbackOk);

            // Save round trip through the live service, isolated to a temporary test slot.
            if (save != null)
            {
                int originalSlot = save.ActiveSlot;
                try
                {
                    save.DeleteSlot(TestSlot);
                    save.SetActiveSlot(TestSlot);
                    int before = (int)runtime.Get<CurrencySystem>().Get("coin");
                    runtime.Get<CurrencySystem>().Add("coin", 7);
                    save.Save();
                    runtime.Get<CurrencySystem>().Set("coin", 0);
                    bool loaded = save.Load();
                    int after = (int)runtime.Get<CurrencySystem>().Get("coin");
                    check("save_round_trip", loaded && after == before + 7 && save.ActiveSlot == TestSlot,
                        "loaded=" + loaded + " slot=" + save.ActiveSlot + " coin=" + after + " outcome=" + save.LastLoadOutcome);
                    runtime.Get<CurrencySystem>().Set("coin", before);
                    save.Save();
                }
                finally
                {
                    save.SetActiveSlot(originalSlot);
                    save.DeleteSlot(TestSlot);
                }
            }

            string mainSlotAfter = HashFile(mainSlotPath);
            check("main_slot_untouched", mainSlotBefore == mainSlotAfter,
                "slot0 hash " + mainSlotBefore + " -> " + mainSlotAfter + "; test slot " + TestSlot + " deleted");
            return Finish(passed, failed, results, mainSlotBefore, mainSlotAfter);
        }

        private static Report Finish(int passed, int failed, System.Collections.Generic.List<string> results, string mainSlotBefore, string mainSlotAfter)
        {
            Report report = new Report
            {
                generatedAtUtc = DateTime.UtcNow.ToString("O"),
                passed = passed,
                failed = failed,
                testSlot = TestSlot,
                mainSlotBefore = mainSlotBefore,
                mainSlotAfter = mainSlotAfter,
                mainSlotUntouched = mainSlotBefore == mainSlotAfter,
                results = results.ToArray()
            };
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/AI")) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), Encoding.UTF8);
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][FlowChecks] Could not write report: " + exception.Message); }
            return report;
        }

        private static string HashFile(string path)
        {
            if (!File.Exists(path)) return "missing";
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = sha.ComputeHash(stream);
                StringBuilder builder = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
#endif
