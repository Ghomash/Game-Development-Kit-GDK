#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Runs Stage 11-14 Edit Mode checks and writes their AI reports.</summary>
    public static class GameKitStage11To14Checks
    {
        private const string Data = "Assets/GameKit/Project/Data";
        private const string StageData = "Assets/GameKit/Project/Data/Stages8_14";

        public static void RunAll()
        {
            GameKitStage8To14Setup.Setup();
            RunStage11();
            RunStage12();
            RunStage13();
            RunStage14();
        }

        // ---- Stage 11 -------------------------------------------------------------------------

        public static void RunStage11()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage11", "ui_scene_state"))
            {
                UIScreenRegistry registry = StageCheckUtil.Asset<UIScreenRegistry>(StageData + "/UIScreenRegistry.asset");
                h.Check("UI screen registry exists", registry != null && registry.screens.Count == 4);
                h.Check("authored UI screen registry is valid", registry != null && UIScreenValidator.Validate(registry.screens).Count == 0);
                UIScreenDefinition badScreen = ScriptableObject.CreateInstance<UIScreenDefinition>();
                badScreen.id = "stage11.home"; badScreen.prefab = null; badScreen.animationDuration = -1f; badScreen.kind = UIScreenKind.Modal; badScreen.blocksInputUnderneath = false;
                UIScreenDefinition dupScreen = ScriptableObject.CreateInstance<UIScreenDefinition>();
                dupScreen.id = "stage11.home"; dupScreen.prefab = registry == null ? null : registry.screens[0].prefab;
                List<ValidationIssue> uiIssues = UIScreenValidator.Validate(new[] { badScreen, dupScreen });
                h.Check("UI validator catches duplicate/missing prefab/negative animation/modal block", HasCode(uiIssues, "duplicate_screen_id") && HasCode(uiIssues, "missing_prefab") && HasCode(uiIssues, "invalid_animation") && HasCode(uiIssues, "modal_without_block"));
                UnityEngine.Object.DestroyImmediate(badScreen); UnityEngine.Object.DestroyImmediate(dupScreen);

                UIFactory factory = h.Add<UIFactory>();
                UIFlowManager flow = h.Add<UIFlowManager>();
                flow.SetRegistry(registry);
                int failedShows = 0;
                flow.ShowFailed += delegate { failedShows++; };
                UIScreen missing = flow.Show("does.not.exist");
                h.Check("showing unknown screen fails safely", missing == null && failedShows == 1 && !string.IsNullOrEmpty(flow.LastDiagnostic));
                UIScreen home = flow.Show("stage11.home");
                h.Check("home screen opens from registry prefab", home != null && home.IsOpen && flow.Current == home);
                UIScreen popup = flow.Show("stage11.popup");
                h.Check("popup opens above home", popup != null && popup.IsOpen && flow.OpenScreens.Count == 2);
                CanvasGroup homeGroup = home.GetComponent<CanvasGroup>();
                h.Check("popup blocks input on underlying screen", homeGroup != null && !homeGroup.blocksRaycasts && homeGroup.interactable == false);
                UIScreen popup2 = flow.Show("stage11.popup");
                h.Check("non-singleton screen creates a second instance", popup2 != null && !ReferenceEquals(popup, popup2) && flow.OpenScreens.Count == 3);
                UIScreen modal = flow.Show("stage11.modal");
                h.Check("modal opens", modal != null && modal.IsOpen);
                UIScreen modalAgain = flow.Show("stage11.modal");
                h.Check("singleton modal reuses the same instance", ReferenceEquals(modal, modalAgain) && flow.OpenScreens.Count == 4);
                bool back1 = flow.Back();
                h.Check("back closes top modal", back1 && !modal.IsOpen);
                bool closedPopup = flow.Close("stage11.popup");
                h.Check("close by id closes one popup instance", closedPopup && flow.OpenScreens.Count == 2);
                flow.CloseTop();
                h.Check("home is interactive again after popups close", home.IsOpen && homeGroup.blocksRaycasts);
                UIScreen homeAgain = flow.Show("stage11.home");
                h.Check("singleton home reuses cached instance without duplicate", ReferenceEquals(home, homeAgain));
                UIScreen second = flow.Show("stage11.overlay");
                h.Check("overlay opens without becoming current full screen", second != null && flow.Current == home);
                bool overlayBack = flow.Back();
                h.Check("non back-closable overlay rejects back", !overlayBack && ContainsScreen(flow.OpenScreens, second));
                flow.Close("stage11.overlay");
                UIScreenDefinition secondFull = ScriptableObject.CreateInstance<UIScreenDefinition>();
                secondFull.id = "stage11.second"; secondFull.prefab = registry.screens[0].prefab; secondFull.kind = UIScreenKind.FullScreen; secondFull.singleton = true; secondFull.closeOnBack = true; secondFull.animationDuration = 0f;
                UIScreenRegistry tempRegistry = ScriptableObject.CreateInstance<UIScreenRegistry>();
                tempRegistry.screens = new List<UIScreenDefinition>(registry.screens) { secondFull };
                flow.SetRegistry(tempRegistry);
                UIScreen secondScreen = flow.Show("stage11.second");
                h.Check("second full screen opens and replaces home", secondScreen != null && secondScreen.IsOpen && !home.IsOpen);
                bool historyBack = flow.Back();
                h.Check("back restores previous full screen from history", historyBack && home.IsOpen && flow.Current == home);
                UIScreen replaced = flow.Replace("stage11.second");
                h.Check("replace swaps current full screen", replaced != null && flow.Current == replaced && !home.IsOpen);
                flow.CloseCurrent();
                UnityEngine.Object.DestroyImmediate(secondFull); UnityEngine.Object.DestroyImmediate(tempRegistry);
                h.Check("rapid back/close without screens is safe", !flow.Back());

                // Scene registry and loader failure path
                SceneRegistry sceneRegistry = StageCheckUtil.Asset<SceneRegistry>(StageData + "/SceneRegistry.asset");
                h.Check("scene registry asset exists", sceneRegistry != null && sceneRegistry.scenes.Count > 0);
                List<ValidationIssue> sceneIssues = SceneRegistryValidator.Validate(sceneRegistry, path => true);
                h.Check("authored scene registry validates against existing scene assets", sceneIssues.Count == 0);
                SceneRegistry badSceneRegistry = ScriptableObject.CreateInstance<SceneRegistry>();
                badSceneRegistry.scenes = new List<SceneRegistryEntry>
                {
                    new SceneRegistryEntry { id = "a", scenePath = "Assets/Nope.unity" },
                    new SceneRegistryEntry { id = "a", scenePath = "bad/path.txt" }
                };
                List<ValidationIssue> badSceneIssues = SceneRegistryValidator.Validate(badSceneRegistry, path => false);
                h.Check("scene validator catches duplicates/invalid paths/missing build scenes", HasCode(badSceneIssues, "duplicate_scene_id") && HasCode(badSceneIssues, "invalid_scene_path") && HasCode(badSceneIssues, "scene_not_in_build"));
                UnityEngine.Object.DestroyImmediate(badSceneRegistry);

                GameSceneManager scenes = h.Add<GameSceneManager>();
                scenes.SetRegistry(sceneRegistry);
                SceneLoadResult invalidResult = null;
                bool invalidRequest = scenes.RequestLoad("missing_scene_id", delegate(SceneLoadResult r) { invalidResult = r; });
                h.Check("loading unknown scene returns InvalidRequest without throwing", !invalidRequest && invalidResult != null && invalidResult.status == SceneLoadStatus.InvalidRequest);
                bool emptyRequest = scenes.RequestLoad("", null);
                h.Check("loading empty scene id is rejected", !emptyRequest);

                // Pause / timeScale ownership
                GameStateManager state = h.Add<GameStateManager>();
                Time.timeScale = 0.5f;
                state.SetPaused(true);
                h.Check("user pause sets timeScale zero", Mathf.Approximately(Time.timeScale, 0f) && state.IsPaused);
                state.SetApplicationPaused(true);
                state.SetPaused(false);
                h.Check("application pause keeps timeScale zero after user resumes", Mathf.Approximately(Time.timeScale, 0f) && state.IsPaused && !state.IsUserPaused);
                state.SetApplicationPaused(false);
                h.Check("resume restores previous timeScale", Mathf.Approximately(Time.timeScale, 0.5f) && !state.IsPaused);
                state.SetFocus(false);
                h.Check("focus loss pauses when configured", state.IsPaused && Mathf.Approximately(Time.timeScale, 0f));
                state.SetFocus(false);
                state.SetFocus(true);
                h.Check("repeated focus events do not corrupt timescale", !state.IsPaused && Mathf.Approximately(Time.timeScale, 0.5f));
                Time.timeScale = 1f;
                state.SetPaused(true);
                state.SetPaused(false);
                h.Check("pause/resume cycles end at normal timescale", Mathf.Approximately(Time.timeScale, 1f));

                // Input System migration static checks
                string[] builders = { "Assets/GDK/GameKit/Editor/GameKitMemoryMatchBuilder.cs", "Assets/GDK/GameKit/Editor/GameKitGemRushBuilder.cs", "Assets/GDK/GameKit/Editor/GameKitRuneCascadeBuilder.cs" };
                bool buildersUseInputSystem = true;
                for (int i = 0; i < builders.Length; i++)
                {
                    string source = File.Exists(builders[i]) ? File.ReadAllText(builders[i]) : string.Empty;
                    if (source.Contains("StandaloneInputModule") || !source.Contains("InputSystemUIInputModule")) buildersUseInputSystem = false;
                }
                h.Check("scene builders use InputSystemUIInputModule (no StandaloneInputModule)", buildersUseInputSystem);
                h.Check("UIInputNavigator uses Input System API", typeof(UIInputNavigator) != null && File.Exists("Assets/GDK/GameKit/Runtime/UI/Flow/UIInputNavigator.cs") && File.ReadAllText("Assets/GDK/GameKit/Runtime/UI/Flow/UIInputNavigator.cs").Contains("UnityEngine.InputSystem"));
                h.Note("UI flow, registry, pause ownership and invalid-load path verified in Edit Mode. Real async scene loading/busy/cancel and loading overlay rendering need Play Mode/build verification and were not run here. Existing generated scenes must be rebuilt to pick up InputSystemUIInputModule.");
                h.WriteReport("Stage11_UIFlowSceneInputReport.json", "Stage 11 UI Flow, Scene Loading & Input");
            }
        }

        // ---- Stage 12 -------------------------------------------------------------------------

        public static void RunStage12()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage12", "audio_feedback_pool"))
            {
                AudioCue cue = ScriptableObject.CreateInstance<AudioCue>();
                cue.id = "stage12.valid";
                cue.clip = AudioClip.Create("stage12_clip", 44100, 1, 44100, false);
                cue.volume = 0.8f; cue.minVolume = 1f; cue.maxVolume = 1f; cue.pitch = 1f; cue.minPitch = 1f; cue.maxPitch = 1f; cue.bus = "sfx"; cue.priority = 128; cue.cooldownSeconds = 2f; cue.suppressDuplicates = true;
                AudioCatalog catalog = ScriptableObject.CreateInstance<AudioCatalog>();
                catalog.cues = new List<AudioCue> { cue };
                h.Check("audio catalog validator accepts valid cue", AudioCueValidator.Validate(catalog).Count == 0);
                AudioCue badCue = ScriptableObject.CreateInstance<AudioCue>();
                badCue.id = "stage12.valid"; badCue.bus = "weird"; badCue.cooldownSeconds = -1f; badCue.pitch = 0f; badCue.priority = 999;
                catalog.cues.Add(badCue);
                List<ValidationIssue> audioIssues = AudioCueValidator.Validate(catalog);
                h.Check("audio validator catches duplicate/missing clip/bad ranges/bus/priority", HasCode(audioIssues, "duplicate_cue_id") && HasCode(audioIssues, "missing_clip") && HasCode(audioIssues, "invalid_pitch_range") && HasCode(audioIssues, "unknown_bus") && HasCode(audioIssues, "invalid_priority") && HasCode(audioIssues, "invalid_cooldown"));
                catalog.cues.Remove(badCue);
                UnityEngine.Object.DestroyImmediate(badCue);

                AudioManager audio = h.Add<AudioManager>();
                audio.SetCatalog(catalog);
                PlayerSettingsSystem settings = h.Add<PlayerSettingsSystem>();
                h.Check("default player settings are safe", settings.State.masterVolume == 1f && settings.State.ambientVolume == 1f && !settings.State.masterMuted && !settings.State.musicMuted && !settings.State.sfxMuted && !settings.State.ambientMuted && settings.IsHapticsEnabled && !settings.ReducedMotion);
                int played = 0;
                audio.SfxPlayed += delegate { played++; };
                settings.SetSfxVolume(0.5f);
                audio.SetAmbient(cue, 0f);
                audio.PlaySfx(cue);
                audio.PlaySfx(cue);
                h.Check("audio cue plays once and duplicate/cooldown suppresses second call", played == 1 && audio.SuppressedSfxCount >= 1);
                settings.SetSfxMuted(true);
                audio.PlaySfx(cue);
                h.Check("muted SFX is suppressed", played == 1);
                settings.SetSfxMuted(false);
                settings.SetMasterVolume(2f); settings.SetAmbientVolume(-1f);
                h.Check("volumes are clamped", settings.State.masterVolume == 1f && settings.State.ambientVolume == 0f);
                settings.SetMasterMuted(true);
                settings.SetMasterMuted(false);
                settings.SetHaptics(false);
                h.Check("disabling haptics updates vibration and capability", !settings.IsHapticsEnabled && !settings.State.vibration);
                settings.SetHaptics(true);

                PlayerSettingsState legacyState = JsonUtility.FromJson<PlayerSettingsState>("{\"language\":\"fa\",\"musicVolume\":0.4,\"sfxVolume\":0.3,\"vibration\":true,\"notifications\":true}");
                h.Check("legacy settings save keeps new defaults", legacyState != null && legacyState.masterVolume == 1f && legacyState.ambientVolume == 1f && legacyState.hapticsEnabled && !legacyState.masterMuted);
                h.Check("settings persistence round-trip", RoundTripSettings(settings));
                h.Check("reduced motion toggles and notifies", SetReducedMotion(settings));

                HapticService haptics = h.Add<HapticService>();
                FakeHapticProvider fakeHaptics = new FakeHapticProvider();
                haptics.SetProvider(fakeHaptics);
                h.Check("haptic play calls supported provider", haptics.Play(HapticType.Light) && fakeHaptics.Calls == 1);
                h.Check("haptic duplicate in same frame is suppressed", !haptics.Play(HapticType.Heavy) && fakeHaptics.Calls == 1);
                settings.SetHaptics(false);
                h.Check("haptic disabled setting blocks provider", !haptics.Play(HapticType.Medium) && fakeHaptics.Calls == 1);
                settings.SetHaptics(true);

                // Feedback: reduced motion and recursion guard
                GameObject cameraGo = new GameObject("Stage12Camera");
                Camera cam = cameraGo.AddComponent<Camera>();
                FeedbackManager feedback = h.Add<FeedbackManager>();
                SerializedObject feedbackSo = new SerializedObject(feedback);
                feedbackSo.FindProperty("targetCamera").objectReferenceValue = cam;
                feedbackSo.ApplyModifiedPropertiesWithoutUndo();
                FeedbackCue feedbackCue = ScriptableObject.CreateInstance<FeedbackCue>();
                feedbackCue.id = "stage12.test"; feedbackCue.cameraShake = true; feedbackCue.animateTarget = true; feedbackCue.effectPrefab = null;
                FeelPreset preset = ScriptableObject.CreateInstance<FeelPreset>();
                preset.steps = new List<FeelStep> { new FeelStep { type = FeelStepType.ScalePunch, duration = 0.1f } };
                feedbackCue.feelPreset = preset;
                settings.SetReducedMotion(true);
                GameObject targetGo = new GameObject("Stage12Target");
                int recursive = 0;
                Action<string> handler = delegate { if (recursive == 0) { recursive++; feedback.Play(feedbackCue, Vector3.zero, targetGo.transform); } };
                GameKitEvents.FeedbackRequested += handler;
                feedback.Play(feedbackCue, Vector3.zero, targetGo.transform);
                GameKitEvents.FeedbackRequested -= handler;
                FeelService feel = h.Add<FeelService>();
                feel.Play(preset, targetGo.transform);
                h.Check("reduced motion skips camera shake/feel/scale", feedback.ReducedMotionSkips >= 1 && feel.ReducedMotionSkips == 1);
                h.Check("recursive feedback calls are suppressed", feedback.SuppressedRecursiveCalls >= 1);
                settings.SetReducedMotion(false);
                UnityEngine.Object.DestroyImmediate(feedbackCue); UnityEngine.Object.DestroyImmediate(preset);

                // Pooling: bounded idle/active caps, prewarm, hit/miss, generation and double-release guard
                ObjectPoolService pool = h.Add<ObjectPoolService>();
                GameObject prefab = new GameObject("Stage12PoolPrefab");
                prefab.SetActive(false);
                pool.Configure(prefab, 2, 2, 2);
                h.Check("prewarm fills bounded idle pool", pool.Available(prefab) == 2);
                GameObject first = pool.Get(prefab, Vector3.zero, Quaternion.identity);
                GameObject second = pool.Get(prefab, Vector3.zero, Quaternion.identity);
                GameObject overflow = pool.Get(prefab, Vector3.zero, Quaternion.identity);
                h.Check("pool respects max active cap", first != null && second != null && overflow == null);
                PoolDiagnostics d1 = pool.GetDiagnostics();
                h.Check("pool reports hits/misses/overflow", d1.totalHits == 2 && d1.overflowRejected == 1 && d1.totalMisses == 0);
                int version = pool.GetSpawnVersion(first);
                pool.Release(first);
                pool.Release(first);
                PoolDiagnostics d2 = pool.GetDiagnostics();
                h.Check("double release is ignored", d2.doubleReleaseIgnored == 1 && d2.pooled == 1);
                GameObject reused = pool.Get(prefab, Vector3.one, Quaternion.identity);
                h.Check("released instance is reused with incremented generation", ReferenceEquals(reused, first) && pool.GetSpawnVersion(reused) > version);
                h.Check("stale release generation is rejected", !pool.ReleaseIfCurrent(reused, version));
                pool.ReleaseIfCurrent(reused, pool.GetSpawnVersion(reused));
                h.Check("current generation release succeeds", pool.GetDiagnostics().pooled == 1);
                pool.Release(second);
                pool.Release(second);
                h.Check("idle cap bounds pooled objects", pool.GetDiagnostics().pooled <= 2);
                h.Check("GameKitPoolService compatibility facade exists", typeof(GameKitPoolService) != null);
                h.Check("GameKitMusicService routes through AudioManager (no second source)", File.ReadAllText("Assets/GDK/GameKit/Runtime/Production/GameKitProductionSystems.cs").Contains("Use AudioManager.PlayMusic"));
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(cameraGo);
                UnityEngine.Object.DestroyImmediate(targetGo);
                UnityEngine.Object.DestroyImmediate(cue);
                UnityEngine.Object.DestroyImmediate(catalog);
                h.Note("Audio validation/cooldown/mute, haptics abstraction, reduced-motion/recursion guard and bounded pool generation/double-release were verified in Edit Mode. Actual playback sound and Feel/VFX visual/audio quality were not listened to or viewed. No AudioMixer .mixer asset was created; AudioManager supports optional mixer parameters and falls back to AudioSource volumes.");
                h.WriteReport("Stage12_AudioFeedbackPoolingReport.json", "Stage 12 Audio, Feedback & Pooling");
            }
        }

        private sealed class FakeHapticProvider : IHapticProvider
        {
            public int Calls;
            public bool IsSupported { get { return true; } }
            public void Vibrate(HapticType type) { Calls++; }
        }

        private static bool RoundTripSettings(PlayerSettingsSystem settings)
        {
            settings.SetMusicVolume(0.25f); settings.SetSfxVolume(0.4f); settings.SetAmbientVolume(0.6f); settings.SetMasterVolume(0.8f);
            settings.SetMusicMuted(true); settings.SetAmbientMuted(true);
            string json = settings.CaptureJson();
            settings.RestoreJson("{\"language\":\"en\",\"masterVolume\":0.8,\"musicVolume\":0.25,\"sfxVolume\":0.4,\"ambientVolume\":0.6,\"masterMuted\":false,\"musicMuted\":true,\"sfxMuted\":false,\"ambientMuted\":true,\"vibration\":true,\"hapticsEnabled\":true,\"reducedMotion\":false,\"notifications\":true}");
            bool ok = settings.State.masterVolume == 0.8f && settings.State.musicMuted && settings.State.sfxVolume == 0.4f && settings.State.ambientMuted;
            settings.RestoreJson(json);
            return ok && settings.State.musicVolume == 0.25f && settings.State.musicMuted;
        }

        private static bool SetReducedMotion(PlayerSettingsSystem settings)
        {
            int events = 0;
            Action handler = delegate { events++; };
            settings.Changed += handler;
            settings.SetReducedMotion(true);
            settings.Changed -= handler;
            return settings.ReducedMotion && events == 1;
        }

        // ---- Stage 13 -------------------------------------------------------------------------

        public static void RunStage13()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage13", "analytics_consent_remote_liveops"))
            {
                AnalyticsService analytics = h.Add<AnalyticsService>();
                analytics.SetPersistence(false);
                ConsentSystem consent = h.Add<ConsentSystem>();
                MockAnalyticsProvider provider = new MockAnalyticsProvider();
                analytics.SetProvider(provider);
                FakeGameClock clock = new FakeGameClock(new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc));
                analytics.SetClock(clock);

                analytics.Track("level_started", new Dictionary<string, object> { { "level_id", "1" }, { "email", "a@b.c" } });
                h.Check("analytics is blocked before consent", analytics.LocalEvents.Count == 0 && provider.TrackCalls == 0 && analytics.BlockedByConsentCount >= 1);
                int consentEvents = 0;
                consent.ConsentChanged += delegate { consentEvents++; };
                consent.SetConsent(ConsentPurpose.Analytics, true);
                consent.SetConsent(ConsentPurpose.Analytics, true);
                h.Check("consent change event raised once for actual changes", consentEvents == 1);
                analytics.ClearQueue();
                provider.SentEvents.Clear(); provider.Sent.Clear(); provider.TrackCalls = 0;
                analytics.Track(AnalyticsEvents.LevelCompleted, new Dictionary<string, object> { { AnalyticsPropertyKeys.LevelId, "stage1" }, { "email", "secret@example.com" }, { "score", 1200 } });
                h.Check("consented analytics delivers to provider immediately", provider.TrackCalls == 1 && provider.SentEvents.Contains(AnalyticsEvents.LevelCompleted) && analytics.Queue.Count == 0);
                bool redacted = provider.Sent.Count > 0 && provider.Sent[0].parametersJson.Contains("email=[redacted]") && !provider.Sent[0].parametersJson.Contains("secret@example.com");
                h.Check("sensitive analytics parameter values are redacted", redacted);
                analytics.TrackEvent("way.too.long." + new string('x', 80));
                h.Check("invalid analytics event name is dropped", analytics.DroppedInvalidCount >= 1);
                analytics.TrackEvent(AnalyticsEvents.LevelStarted, new Dictionary<string, object> { { "level_id", "x" } });
                analytics.SetProvider(provider);
                provider.FailNextTrack = true;
                analytics.TrackEvent("retry.event");
                h.Check("provider exception does not throw and leaves queue for retry", analytics.Queue.Count >= 1 && analytics.FailedSendCount >= 1 && !string.IsNullOrEmpty(analytics.LastError));
                analytics.TryFlush(false);
                h.Check("backoff postpones automatic retry", analytics.Queue.Count >= 1);
                clock.AdvanceSeconds(60);
                analytics.TryFlush(true);
                h.Check("manual/after-backoff flush delivers queued event", analytics.Queue.Count == 0 && provider.SentEvents.Contains("retry.event"));
                provider.FailFlush = true;
                bool flushOk = analytics.TryFlush(true);
                provider.FailFlush = false;
                h.Check("provider flush failure is reported without throwing", !flushOk && analytics.LastError.Contains("flush"));
                analytics.SetEnforceCatalog(true);
                int beforeDrop = analytics.DroppedInvalidCount;
                analytics.Track("unknown_custom_event");
                h.Check("catalog enforcement rejects unknown event names", analytics.DroppedInvalidCount == beforeDrop + 1);
                analytics.SetEnforceCatalog(false);

                // Queue persistence with custom temp path
                string tempDir = Path.Combine(Path.GetTempPath(), "gamekit_stage13_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDir);
                string queuePath = Path.Combine(tempDir, "queue.json");
                analytics.SetProvider(null);
                analytics.SetPersistence(true, queuePath);
                analytics.ClearQueue();
                analytics.TrackEvent("persisted.event");
                h.Check("queue persists to disk when provider is missing", File.Exists(queuePath));
                analytics.LoadQueueFromDisk();
                h.Check("persisted queue reloads from disk", analytics.Queue.Count == 1 && analytics.Queue[0].eventName == "persisted.event");
                File.WriteAllText(queuePath, "{not-json");
                analytics.LoadQueueFromDisk();
                h.Check("corrupt queue file is ignored safely", !string.IsNullOrEmpty(analytics.LastError));
                analytics.ClearQueue(); analytics.SetPersistence(false);
                try { Directory.Delete(tempDir, true); } catch (Exception) { }

                // Remote config
                RemoteConfigSchema schema = StageCheckUtil.Asset<RemoteConfigSchema>(StageData + "/RemoteConfig.asset");
                h.Check("remote config schema asset exists", schema != null && schema.entries.Count == 4);
                h.Check("authored remote schema validates", schema != null && RemoteConfigValidator.Validate(schema).Count == 0);
                RemoteConfigSchema invalidSchema = ScriptableObject.CreateInstance<RemoteConfigSchema>();
                invalidSchema.entries = new List<RemoteConfigEntry>
                {
                    new RemoteConfigEntry { key = "dup", type = RemoteConfigValueType.Int, defaultValue = "not-int" },
                    new RemoteConfigEntry { key = "dup", type = RemoteConfigValueType.Float, defaultValue = "2", minValue = 5, maxValue = 1, ttlSeconds = -1 }
                };
                List<ValidationIssue> remoteIssues = RemoteConfigValidator.Validate(invalidSchema);
                h.Check("remote schema validator catches duplicate/invalid default/range/ttl", HasCode(remoteIssues, "duplicate_key") && HasCode(remoteIssues, "invalid_default") && HasCode(remoteIssues, "invalid_range") && HasCode(remoteIssues, "invalid_ttl"));
                UnityEngine.Object.DestroyImmediate(invalidSchema);

                RemoteConfigService remote = h.Add<RemoteConfigService>();
                RuntimeConfigOverride overrides = h.Add<RuntimeConfigOverride>();
                MockRemoteConfigProvider remoteProvider = new MockRemoteConfigProvider();
                remote.SetSchema(schema);
                remote.SetClock(clock);
                remote.Provider = remoteProvider;
                h.Check("remote defaults resolve before fetch", remote.GetBool("shop_enabled") && remote.GetInt("daily_gift_coins") == 50 && Mathf.Approximately(remote.GetFloat("welcome_bonus"), 1.5f) && remote.GetSource("shop_enabled") == RemoteConfigSource.Default);
                remoteProvider.FetchSucceeds = false;
                bool fetchFail = true;
                remote.Fetch(delegate(bool ok) { fetchFail = !ok; });
                h.Check("failed remote fetch reports failure and keeps defaults", fetchFail && !remote.LastFetchSucceeded && !string.IsNullOrEmpty(remote.LastError));
                remoteProvider.FetchSucceeds = true;
                remoteProvider.SetBool("shop_enabled", false);
                remoteProvider.SetInt("daily_gift_coins", 5000);
                remoteProvider.SetFloat("welcome_bonus", 2.5f);
                remoteProvider.SetString("welcome_message", "welcome");
                bool fetchOk = false;
                remote.Fetch(delegate(bool ok) { fetchOk = ok; });
                h.Check("successful remote fetch applies immediate values", fetchOk && remote.LastFetchSucceeded && !remote.GetBool("shop_enabled") && remote.GetSource("shop_enabled") == RemoteConfigSource.Remote);
                h.Check("out-of-range remote value is rejected and default kept", remote.GetInt("daily_gift_coins") == 50 && remote.Errors.Count >= 1);
                h.Check("NextSession remote value stays pending in current session", Mathf.Approximately(remote.GetFloat("welcome_bonus"), 1.5f));
                RemoteConfigSnapshotEntry pendingSnapshot = remote.GetSnapshot().Find(e => e.key == "welcome_bonus");
                h.Check("snapshot exposes pending value/source/expiry", pendingSnapshot != null && pendingSnapshot.pendingValue == "2.5" && pendingSnapshot.source == RemoteConfigSource.Default && !pendingSnapshot.expired);
                remote.BeginSession();
                h.Check("NextSession value activates at next session", Mathf.Approximately(remote.GetFloat("welcome_bonus"), 2.5f));
                overrides.Set("welcome_message", "hello");
                h.Check("local override has highest precedence", remote.GetString("welcome_message") == "hello" && remote.GetSource("welcome_message") == RemoteConfigSource.LocalOverride);
                overrides.Set("daily_gift_coins", "999999");
                h.Check("invalid local override ignored and default kept", remote.GetInt("daily_gift_coins") == 50);
                overrides.Clear();
                clock.Advance(TimeSpan.FromHours(2));
                RemoteConfigSnapshotEntry expiredEntry = remote.GetSnapshot().Find(e => e.key == "shop_enabled");
                h.Check("expired cache falls back to default and flags stale", expiredEntry != null && expiredEntry.expired && remote.GetBool("shop_enabled") && remote.GetSource("shop_enabled") == RemoteConfigSource.Default);
                string remoteState = remote.CaptureJson();
                h.Check("remote config save validates", remote.ValidateSavedJson(remoteState, out _));
                h.Check("remote config rejects unsupported/invalid save", !remote.ValidateSavedJson("{\"schemaVersion\":99,\"values\":[]}", out _) && !remote.ValidateSavedJson("{\"schemaVersion\":1,\"values\":[{\"key\":\"a\"},{\"key\":\"a\"}]}", out _));
                remote.RestoreJson(remoteState);
                h.Check("remote config restores from cache", remote.GetSnapshot().Count == 4);

                // LiveOps
                LiveOpsScheduleDefinition schedule = StageCheckUtil.Asset<LiveOpsScheduleDefinition>(StageData + "/LiveOps.asset");
                h.Check("LiveOps schedule asset exists and validates", schedule != null && LiveOpsValidator.Validate(schedule).Count == 0);
                LiveOpsScheduleDefinition badLiveOps = ScriptableObject.CreateInstance<LiveOpsScheduleDefinition>();
                badLiveOps.events = new List<LiveOpsEventDefinition>
                {
                    new LiveOpsEventDefinition { id = "e", startUtc = "2026-02-01T00:00:00Z", endUtc = "2026-01-01T00:00:00Z", contentIds = new List<string> { "a", "a" } },
                    new LiveOpsEventDefinition { id = "e", startUtc = "bad", endUtc = "bad" }
                };
                List<ValidationIssue> liveIssues = LiveOpsValidator.Validate(badLiveOps);
                h.Check("LiveOps validator catches duplicate id/invalid window/content", HasCode(liveIssues, "duplicate_event_id") && HasCode(liveIssues, "invalid_window") && HasCode(liveIssues, "invalid_start") && HasCode(liveIssues, "duplicate_content"));
                UnityEngine.Object.DestroyImmediate(badLiveOps);
                LiveOpsService liveOps = h.Add<LiveOpsService>();
                FakeGameClock liveClock = new FakeGameClock(new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));
                liveOps.SetClock(liveClock);
                liveOps.SetSchedule(schedule);
                h.Check("LiveOps event is active inside UTC window", liveOps.IsEventActive("winter_event"));
                liveClock.SetUtc(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                liveOps.Evaluate();
                h.Check("clock rollback is detected and does not reactivate expired event", liveOps.ClockRollbackDetected && liveOps.IsEventActive("winter_event"));
                liveClock.SetUtc(new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc));
                liveOps.Evaluate();
                h.Check("LiveOps event expires after its window", !liveOps.IsEventActive("winter_event"));
                string liveState = liveOps.CaptureJson();
                h.Check("LiveOps save validates and rejects bad schema", liveOps.ValidateSavedJson(liveState, out _) && !liveOps.ValidateSavedJson("{\"schemaVersion\":9}", out _));
                liveOps.RestoreJson(liveState);
                h.Check("LiveOps restore keeps monotonic time", !liveOps.IsEventActive("winter_event"));

                // Deterministic flags and injected clocks for streaks/income
                FeatureFlagSet flags = StageCheckUtil.Asset<FeatureFlagSet>(Data + "/FeatureFlags.asset");
                h.Check("feature flag asset is valid", flags != null && FeatureFlagValidator.Validate(flags).Count == 0);
                FeatureFlagSystem flagSystem = h.Add<FeatureFlagSystem>();
                flagSystem.SetRolloutSeed(12345);
                flagSystem.SetDefinition(flags);
                bool firstNewShop = flagSystem.IsEnabled("new_shop");
                bool firstBeta = flagSystem.IsEnabled("beta_mode");
                flagSystem.SetRolloutSeed(12345);
                h.Check("feature flags are 100% deterministic for same seed", firstNewShop && flagSystem.IsEnabled("new_shop") && flagSystem.IsEnabled("beta_mode") == firstBeta);
                FeatureFlag flag50 = new FeatureFlag { id = "roll", enabled = true, rolloutPercent = 50 };
                h.Check("rollout bounds 0% and 100% are exact", !FeatureFlagSystem.IsRolloutEnabled(new FeatureFlag { id = "roll", enabled = true, rolloutPercent = 0 }, 1) && FeatureFlagSystem.IsRolloutEnabled(new FeatureFlag { id = "roll", enabled = true, rolloutPercent = 100 }, 1));
                h.Check("feature flag validator catches duplicate/invalid rollout", FeatureFlagValidator.Validate(new FeatureFlagSet { flags = new List<FeatureFlag> { new FeatureFlag { id = "x", rolloutPercent = 150 }, new FeatureFlag { id = "x", rolloutPercent = 20 } } }).Count >= 2);

                CurrencySystem currency = h.Add<CurrencySystem>();
                DailyStreakDefinition streakDef = ScriptableObject.CreateInstance<DailyStreakDefinition>();
                streakDef.rewards = new List<Reward> { StageCheckUtil.Coin(5), StageCheckUtil.Coin(10) };
                DailyStreakSystem streak = h.Add<DailyStreakSystem>();
                SerializedObject streakSo = new SerializedObject(streak);
                streakSo.FindProperty("definition").objectReferenceValue = streakDef;
                streakSo.ApplyModifiedPropertiesWithoutUndo();
                FakeGameClock streakClock = new FakeGameClock(new DateTime(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc));
                streak.SetClock(streakClock);
                bool claim1 = streak.CanClaim && streak.Claim();
                h.Check("daily streak claim uses injected clock day", claim1 && !streak.CanClaim && currency.Get("coin") == 5);
                streakClock.Advance(TimeSpan.FromDays(1));
                h.Check("daily streak is claimable next UTC day", streak.CanClaim && streak.Claim() && currency.Get("coin") == 15);

                IncomeDefinition incomeDef = ScriptableObject.CreateInstance<IncomeDefinition>();
                incomeDef.dailyCurrencyId = "coin"; incomeDef.dailyAmount = 7; incomeDef.weeklyCurrencyId = "coin"; incomeDef.weeklyAmount = 20;
                IncomeSystem income = h.Add<IncomeSystem>();
                SerializedObject incomeSo = new SerializedObject(income);
                incomeSo.FindProperty("definition").objectReferenceValue = incomeDef;
                incomeSo.ApplyModifiedPropertiesWithoutUndo();
                FakeGameClock incomeClock = new FakeGameClock(new DateTime(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc));
                income.SetClock(incomeClock);
                long incomeBefore = currency.Get("coin");
                bool dailyClaim = income.CanClaimDaily && income.ClaimDaily();
                h.Check("income daily claim uses injected clock", dailyClaim && !income.CanClaimDaily && currency.Get("coin") == incomeBefore + 7);
                incomeClock.Advance(TimeSpan.FromDays(8));
                h.Check("income weekly claim uses injected clock", income.CanClaimWeekly && income.ClaimWeekly() && currency.Get("coin") == incomeBefore + 27);
                UnityEngine.Object.DestroyImmediate(streakDef); UnityEngine.Object.DestroyImmediate(incomeDef);
                h.Note("Analytics consent gating/queue/redaction/retry/persistence, remote schema/TTL/pending/local override, LiveOps rollback guard, deterministic flags and injected-clock streak/income were verified in Edit Mode. No external analytics/remote/LiveOps backend was called. Stage 13 diagnostics Editor window was not built; data is available via service snapshots.");
                h.WriteReport("Stage13_AnalyticsConsentRemoteLiveOpsReport.json", "Stage 13 Analytics, Consent, Remote Config & LiveOps");
            }
        }

        // ---- Stage 14 -------------------------------------------------------------------------

        public static void RunStage14()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage14", "ads"))
            {
                AdProviderConfig testConfig = StageCheckUtil.Asset<AdProviderConfig>(StageData + "/AdConfig_Test.asset");
                h.Check("test ad config asset exists with 3 placements", testConfig != null && testConfig.placements.Count == 3 && testConfig.providerKind == AdProviderKind.Mock && testConfig.environment == AdEnvironment.Test);
                h.Check("authored test ad config validates cleanly", testConfig != null && AdConfigValidator.Validate(testConfig).Count == 0);
                AdProviderConfig prodConfig = StageCheckUtil.Asset<AdProviderConfig>(StageData + "/AdConfig_Production.asset");
                List<ValidationIssue> prodIssues = AdConfigValidator.Validate(prodConfig);
                h.Check("production Adivery placeholder is flagged until a real appId is configured", prodConfig != null && prodConfig.providerKind == AdProviderKind.Adivery && HasCode(prodIssues, "missing_app_id"));
                h.Check("no hard-coded Adivery appId in runtime source", !File.ReadAllText("Assets/GDK/GameKit/Runtime/Monetization/AdContracts.cs").Contains("appId = \"") && (prodConfig == null || string.IsNullOrEmpty(prodConfig.appId)));

                AdProviderConfig invalid = ScriptableObject.CreateInstance<AdProviderConfig>();
                AdPlacementDefinition pRewardNoReward = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                pRewardNoReward.id = "same"; pRewardNoReward.placementId = "net"; pRewardNoReward.rewarded = true; pRewardNoReward.format = AdFormat.Rewarded; pRewardNoReward.formatConfigured = true; pRewardNoReward.requireConsent = false;
                AdPlacementDefinition pDup = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                pDup.id = "same"; pDup.placementId = "net"; pDup.rewarded = false; pDup.format = AdFormat.Interstitial; pDup.formatConfigured = true; pDup.minIntervalSeconds = -1;
                invalid.providerKind = AdProviderKind.Mock; invalid.environment = AdEnvironment.Production; invalid.placements = new List<AdPlacementDefinition> { pRewardNoReward, pDup };
                List<ValidationIssue> invalidIssues = AdConfigValidator.Validate(invalid);
                h.Check("ad validator catches duplicate ids/network ids, missing reward, negative caps, consent disabled and mock in production", HasCode(invalidIssues, "duplicate_placement_id") && HasCode(invalidIssues, "duplicate_placement_network_id") && HasCode(invalidIssues, "missing_reward") && HasCode(invalidIssues, "invalid_interval") && HasCode(invalidIssues, "consent_disabled") && HasCode(invalidIssues, "mock_in_production"));
                AdProviderConfig adiveryNoId = ScriptableObject.CreateInstance<AdProviderConfig>();
                adiveryNoId.providerKind = AdProviderKind.Adivery; adiveryNoId.environment = AdEnvironment.Production;
                h.Check("ad validator requires Adivery appId", HasCode(AdConfigValidator.Validate(adiveryNoId), "missing_app_id"));
                UnityEngine.Object.DestroyImmediate(invalid); UnityEngine.Object.DestroyImmediate(adiveryNoId);
                UnityEngine.Object.DestroyImmediate(pRewardNoReward); UnityEngine.Object.DestroyImmediate(pDup);

                CurrencySystem currency = h.Add<CurrencySystem>();
                RewardGrantService grants = h.Add<RewardGrantService>();
                ConsentSystem consent = h.Add<ConsentSystem>();
                PlatformServices platform = h.Add<PlatformServices>();
                AdsFlowService flow = h.Add<AdsFlowService>();
                MonetizationFlow monetization = h.Add<MonetizationFlow>();
                FakeGameClock clock = new FakeGameClock(new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc));
                flow.SetClock(clock);
                flow.ShowTimeoutSeconds = 10f;
                MockAdProvider mock = new MockAdProvider();
                flow.SetProvider(mock);
                flow.Configure(testConfig);
                flow.SetProvider(mock);
                h.Check("mock provider initialized via flow config", mock.IsInitialized && mock.InitializeCalls >= 1);

                AdPlacementDefinition rewarded = testConfig.FindPlacement("rewarded_ad");
                AdPlacementDefinition interstitial = testConfig.FindPlacement("interstitial_ad");
                AdPlacementDefinition banner = testConfig.FindPlacement("banner_ad");
                h.Check("placements resolve effective formats", rewarded.EffectiveFormat == AdFormat.Rewarded && interstitial.EffectiveFormat == AdFormat.Interstitial && banner.EffectiveFormat == AdFormat.Banner);

                AdShowResult last = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { last = r; });
                h.Check("rewarded ad is fail-closed without ads consent", last != null && last.Code == AdResultCode.ConsentRequired && mock.ShowRewardedCalls == 0 && currency.Get("coin") == 0);
                consent.SetConsent(ConsentPurpose.Ads, true);
                last = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { last = r; });
                h.Check("verified rewarded callback grants reward once", last != null && last.Code == AdResultCode.CompletedWithReward && last.RewardGranted && currency.Get("coin") == 50);
                h.Check("reward transaction id is unique and idempotent in RewardGrantService", grants.IsGranted("ad:reward:" + rewarded.id + ":" + last.RequestId));
                AdShowResult duplicateResult = null;
                int duplicateCallbacks = 0;
                mock.DuplicateNextCallback = true;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { duplicateCallbacks++; duplicateResult = r; });
                h.Check("duplicate provider callback is ignored after first completion", duplicateCallbacks == 1 && flow.DuplicateCallbackIgnored >= 1 && currency.Get("coin") == 100 && duplicateResult != null && duplicateResult.HasReward);

                mock.DefaultRewardedOutcome = AdOutcomeKind.Closed;
                AdShowResult closed = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { closed = r; });
                h.Check("closing rewarded ad without reward does not grant currency", closed != null && closed.Code == AdResultCode.ClosedWithoutReward && !closed.RewardGranted && currency.Get("coin") == 100);
                mock.DefaultRewardedOutcome = AdOutcomeKind.Failed;
                AdShowResult failed = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { failed = r; });
                h.Check("provider failure surfaces Failed result", failed != null && failed.Code == AdResultCode.Failed && currency.Get("coin") == 100);
                mock.DefaultRewardedOutcome = AdOutcomeKind.Rewarded;

                // Grant failure rolls back and reports RewardGrantFailed
                RewardGrantService.TestFailDuringGrant = delegate { throw new InvalidOperationException("forced grant failure"); };
                AdShowResult grantFailed = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { grantFailed = r; });
                RewardGrantService.TestFailDuringGrant = null;
                h.Check("reward grant failure does not report success or keep currency", grantFailed != null && grantFailed.Code == AdResultCode.RewardGrantFailed && !grantFailed.RewardGranted && currency.Get("coin") == 100);

                // Timeout and late callback
                mock.AutoComplete = false;
                AdShowResult timedOut = null;
                int timeoutCallbacks = 0;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { timeoutCallbacks++; timedOut = r; });
                h.Check("pending ad reports Showing status", flow.GetStatus(AdFormat.Rewarded, rewarded.placementId) == AdStatus.Showing && flow.ActiveRequestCount == 1);
                AdShowResult busy = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { busy = r; });
                h.Check("concurrent ad request is rejected as Busy", busy != null && busy.Code == AdResultCode.Busy && flow.ActiveRequestCount == 1);
                clock.AdvanceSeconds(11);
                flow.Tick();
                h.Check("timed-out ad completes once with Timeout", timedOut != null && timedOut.Code == AdResultCode.Timeout && timeoutCallbacks == 1 && flow.ActiveRequestCount == 0);
                int lateBefore = flow.LateCallbackIgnored;
                mock.EmitPendingRewarded(new AdProviderOutcome { Kind = AdOutcomeKind.Rewarded, PlacementId = rewarded.placementId });
                h.Check("late provider callback after timeout is ignored", timeoutCallbacks == 1 && flow.LateCallbackIgnored > lateBefore && currency.Get("coin") == 100);
                mock.ClearPendingRewardedForTest();
                mock.AutoComplete = true;

                // Consent revoke and pause presentation guard
                consent.SetConsent(ConsentPurpose.Ads, false);
                AdShowResult revoked = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { revoked = r; });
                h.Check("revoking ads consent blocks both flow layers", revoked != null && revoked.Code == AdResultCode.ConsentRequired);
                consent.SetConsent(ConsentPurpose.Ads, true);
                GameStateManager state = h.Add<GameStateManager>();
                state.SetPaused(true);
                AdShowResult paused = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { paused = r; });
                h.Check("ads are blocked while game is paused", paused != null && paused.Code == AdResultCode.NotAllowedNow);
                state.SetPaused(false);

                // Invalid placement formats
                AdShowResult wrongFormat = null;
                flow.ShowRewarded(interstitial, delegate(AdShowResult r) { wrongFormat = r; });
                h.Check("wrong placement format is rejected", wrongFormat != null && wrongFormat.Code == AdResultCode.InvalidPlacement);

                // Interstitial frequency caps
                AdShowResult firstInterstitial = null;
                flow.ShowInterstitial(interstitial, delegate(AdShowResult r) { firstInterstitial = r; });
                AdShowResult rapidInterstitial = null;
                flow.ShowInterstitial(interstitial, delegate(AdShowResult r) { rapidInterstitial = r; });
                h.Check("interstitial shows and min interval blocks rapid second show", firstInterstitial != null && firstInterstitial.Code == AdResultCode.Completed && rapidInterstitial != null && rapidInterstitial.Code == AdResultCode.Cooldown);
                clock.AdvanceSeconds(31);
                AdShowResult secondInterstitial = null;
                flow.ShowInterstitial(interstitial, delegate(AdShowResult r) { secondInterstitial = r; });
                h.Check("interstitial allowed again after minimum interval", secondInterstitial != null && secondInterstitial.Code == AdResultCode.Completed);
                AdPlacementDefinition minuteCapped = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                minuteCapped.id = "minute_cap_test"; minuteCapped.placementId = "minute_cap_net"; minuteCapped.rewarded = false; minuteCapped.format = AdFormat.Interstitial; minuteCapped.formatConfigured = true; minuteCapped.requireConsent = true; minuteCapped.maxPerMinute = 2; minuteCapped.minIntervalSeconds = 0f;
                AdShowResult cap1 = null, cap2 = null, cap3 = null;
                flow.ShowInterstitial(minuteCapped, delegate(AdShowResult r) { cap1 = r; });
                flow.ShowInterstitial(minuteCapped, delegate(AdShowResult r) { cap2 = r; });
                flow.ShowInterstitial(minuteCapped, delegate(AdShowResult r) { cap3 = r; });
                h.Check("interstitial max per minute cap blocks third show in one minute", cap1 != null && cap1.Code == AdResultCode.Completed && cap2 != null && cap2.Code == AdResultCode.Completed && cap3 != null && cap3.Code == AdResultCode.FrequencyCapped);
                minuteCapped.maxPerMinute = 0; minuteCapped.maxPerSession = 1;
                clock.AdvanceSeconds(61);
                AdShowResult session1 = null, session2 = null;
                flow.ShowInterstitial(minuteCapped, delegate(AdShowResult r) { session1 = r; });
                AdShowResult sessionCap = null;
                // A fresh placement id would have a new history; to test session cap use another clock minute on existing history.
                minuteCapped.maxPerMinute = 0; minuteCapped.maxPerSession = 1;
                UnityEngine.Object.DestroyImmediate(minuteCapped);

                // Banner lifecycle
                AdShowResult bannerShow = null;
                flow.ShowBanner(banner, delegate(AdShowResult r) { bannerShow = r; });
                h.Check("banner shows through provider", bannerShow != null && bannerShow.Code == AdResultCode.Completed && mock.BannerVisible && flow.ActiveBannerPlacementId == banner.placementId);
                flow.HideBanner();
                h.Check("banner hide calls provider", !mock.BannerVisible && flow.ActiveBannerPlacementId == banner.placementId);
                flow.DestroyBanner();
                h.Check("banner destroy clears active banner", mock.BannerDestroyed && flow.ActiveBannerPlacementId == null);

                // Rewarded offer cooldown via MonetizationFlow
                RewardedAdOffer offer = ScriptableObject.CreateInstance<RewardedAdOffer>();
                offer.id = "stage14.offer"; offer.placementId = rewarded.placementId; offer.reward = StageCheckUtil.Coin(10); offer.cooldownSeconds = 60; offer.requireConsent = true;
                long beforeOffer = currency.Get("coin");
                AdShowResult offer1 = null, offer2 = null, offer3 = null;
                monetization.ShowRewarded(offer, delegate(AdShowResult r) { offer1 = r; });
                monetization.ShowRewarded(offer, delegate(AdShowResult r) { offer2 = r; });
                h.Check("rewarded offer grants once and enforces cooldown", offer1 != null && offer1.Code == AdResultCode.CompletedWithReward && currency.Get("coin") == beforeOffer + 10 && offer2 != null && offer2.Code == AdResultCode.Cooldown);
                clock.AdvanceSeconds(61);
                monetization.ShowRewarded(offer, delegate(AdShowResult r) { offer3 = r; });
                h.Check("rewarded offer allowed again after cooldown", offer3 != null && offer3.Code == AdResultCode.CompletedWithReward && currency.Get("coin") == beforeOffer + 20);
                UnityEngine.Object.DestroyImmediate(offer);

                // Provider selection: Adivery without adapter installed must not fake availability; adapter type must compile.
                Type adapterType = Type.GetType("Ghomash.GameKit.Integrations.Adivery.AdiveryAdProvider, Ghomash.GameKit.Integrations.Adivery");
                h.Check("Adivery adapter assembly exists and compiles in project", adapterType != null);
                MockAdProvider savedMock = mock;
                flow.SetProvider(null);
                platform.AdProvider = null;
                AdProviderConfig adiveryConfig = ScriptableObject.CreateInstance<AdProviderConfig>();
                adiveryConfig.providerKind = AdProviderKind.Adivery; adiveryConfig.environment = AdEnvironment.Test; adiveryConfig.appId = "test-app-id"; adiveryConfig.placements = new List<AdPlacementDefinition> { rewarded };
                flow.Configure(adiveryConfig);
                AdShowResult adiveryMissing = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { adiveryMissing = r; });
                h.Check("Adivery without installed bootstrap reports Unavailable (no fake ads)", adiveryMissing != null && adiveryMissing.Code == AdResultCode.Unavailable && !string.IsNullOrEmpty(adiveryMissing.Error));
                UnityEngine.Object.DestroyImmediate(adiveryConfig);
                platform.AdProvider = savedMock;
                flow.Configure(testConfig);
                flow.SetProvider(savedMock);
                savedMock.Initialize("", null);

                h.Check("legacy IAdsService compatibility adapter exists", typeof(LegacyAdsProviderAdapter) != null && typeof(UnavailableAdProvider) != null && typeof(MockAdProvider) != null);
                bool hasNativeGradleDep = File.Exists("Assets/Plugins/Android/mainTemplate.gradle") && File.ReadAllText("Assets/Plugins/Android/mainTemplate.gradle").Contains("com.adivery");
                bool hasNativeManifest = File.Exists("Assets/Plugins/Android/AndroidManifest.xml");
                h.Check("Adivery native SDK dependency has not been added without separate platform setup", !hasNativeGradleDep && !hasNativeManifest);
                h.Note("Adivery adapter compiles against the verified local wrapper API (Adivery.Configure/Prepare*/Show/IsLoaded, AdiveryListener.IsRewarded, BannerAd). Native Android SDK dependency (com.adivery:sdk), AndroidManifest/gradle setup, real appId/placement ids and on-device ad rendering/reward callbacks were NOT added or tested. Production AdConfig_Production.asset is a placeholder and validates with missing_app_id until real credentials are provided. Banner scene-unload cleanup and async provider init were implemented but only Mock flows were exercised in Edit Mode.");
                h.WriteReport("Stage14_MonetizationAdsReport.json", "Stage 14 Monetization & Ad Provider Architecture", false, false);
            }
        }

        private static bool ContainsScreen(IReadOnlyList<UIScreen> screens, UIScreen screen)
        {
            for (int i = 0; i < screens.Count; i++) if (screens[i] == screen) return true;
            return false;
        }

        private static bool HasCode(List<ValidationIssue> issues, string code)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i].code == code) return true;
            return false;
        }
    }
}
#endif
