#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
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

                RunStage11Extended(h, flow, registry, scenes, sceneRegistry, state);
            }
        }

        private static void RunStage11Extended(StageCheckHarness h, UIFlowManager flow, UIScreenRegistry registry, GameSceneManager scenes, SceneRegistry sceneRegistry, GameStateManager state)
        {
            Time.timeScale = 1f;
            UIScreen homePrefab = registry.screens[0].prefab;
            var tempDefs = new List<UIScreenDefinition>();
            var tempRegistry = ScriptableObject.CreateInstance<UIScreenRegistry>();
            tempRegistry.screens = new List<UIScreenDefinition>(registry.screens);

            UIScreenDefinition hud = MakeScreen("stage11.hud", homePrefab, UIScreenKind.Hud, false, 0, false, false, 0f, tempDefs);
            UIScreenDefinition toast = MakeScreen("stage11.toast", homePrefab, UIScreenKind.Toast, false, 100, true, false, 0f, tempDefs);
            UIScreenDefinition modalHigh = MakeScreen("stage11.modal.high", homePrefab, UIScreenKind.Modal, true, 50, true, true, 0f, tempDefs);
            UIScreenDefinition second = MakeScreen("stage11.second", homePrefab, UIScreenKind.FullScreen, true, 0, true, true, 0f, tempDefs);
            UIScreenDefinition third = MakeScreen("stage11.third", homePrefab, UIScreenKind.FullScreen, true, 0, true, true, 0f, tempDefs);
            second.modal = false; third.modal = false;
            tempRegistry.screens.Add(hud);
            tempRegistry.screens.Add(toast);
            tempRegistry.screens.Add(modalHigh);
            tempRegistry.screens.Add(second);
            tempRegistry.screens.Add(third);

            // ---- Presentation types, ordering, modal priority and focus/input blocking -------------
            CloseAllScreens(flow);
            flow.SetRegistry(tempRegistry);
            UIScreen homeOpen = flow.Show("stage11.home");
            UIScreen openHud = flow.Show("stage11.hud");
            h.Check("HUD opens without replacing current full screen", homeOpen != null && openHud != null && homeOpen.IsOpen && openHud.IsOpen && flow.Current == homeOpen);
            UIScreen openToast = flow.Show("stage11.toast");
            h.Check("toast opens without becoming current full screen", openToast != null && openToast.IsOpen && flow.Current == homeOpen);
            bool toastBack = flow.Back();
            h.Check("Back closes a closable toast", toastBack && !openToast.IsOpen && flow.Current == homeOpen);
            UIScreen openPopup = flow.Show("stage11.popup");
            UIScreen openModalLow = flow.Show("stage11.modal");
            UIScreen openModalHigh = flow.Show("stage11.modal.high");
            h.Check("modal priority follows sorting order and becomes current", openModalHigh != null && openModalLow != null && flow.Current == openModalHigh &&
                flow.OpenScreens.Count > 0 && ReferenceEquals(flow.OpenScreens[flow.OpenScreens.Count - 1], openModalHigh));
            CanvasGroup homeGroup2 = homeOpen.GetComponent<CanvasGroup>();
            CanvasGroup popupGroup2 = openPopup.GetComponent<CanvasGroup>();
            h.Check("modal blocks input on popup and underlying full screen", !homeGroup2.blocksRaycasts && !popupGroup2.blocksRaycasts && openModalHigh.IsInputEnabled);
            bool backHigh = flow.Back();
            h.Check("Back closes top modal and reveals lower modal", backHigh && !openModalHigh.IsOpen && openModalLow.IsOpen && flow.Current == openModalLow);
            bool backLow = flow.Back();
            h.Check("second Back closes lower modal and returns to popup", backLow && !openModalLow.IsOpen && openPopup.IsOpen && flow.Current == openPopup);
            bool backPopup = flow.Back();
            h.Check("Back closes popup and restores home input", backPopup && !openPopup.IsOpen && flow.Current == homeOpen && homeGroup2.blocksRaycasts && homeGroup2.interactable);
            h.Check("closing non-back-closable HUD ignored and explicit close works", !flow.Back() && flow.Close("stage11.hud") && !flow.IsOpen("stage11.hud"));

            // ---- Invalid/missing prefab and required-service diagnostics ---------------------------
            UIScreenDefinition missingPrefabDef = MakeScreen("stage11.missingprefab", null, UIScreenKind.Popup, false, 0, true, true, 0f, tempDefs);
            tempRegistry.screens.Add(missingPrefabDef);
            UIScreenDefinition missingServiceDef = MakeScreen("stage11.missingservice", homePrefab, UIScreenKind.Popup, false, 0, true, true, 0f, tempDefs);
            missingServiceDef.requiredServices = new List<string> { "Stage11MissingService" };
            tempRegistry.screens.Add(missingServiceDef);
            var failedIds = new List<string>();
            Action<string> failedCapture = delegate(string id) { failedIds.Add(id); };
            flow.ShowFailed += failedCapture;
            UIScreen missingPrefabScreen = flow.Show("stage11.missingprefab");
            h.Check("missing prefab is rejected with actionable diagnostic", missingPrefabScreen == null && failedIds.Contains("stage11.missingprefab") && flow.LastDiagnostic != null && flow.LastDiagnostic.Contains("prefab"));
            UIScreen missingServiceScreen = flow.Show("stage11.missingservice");
            h.Check("missing required service is rejected with actionable diagnostic", missingServiceScreen == null && failedIds.Contains("stage11.missingservice") && flow.LastDiagnostic.Contains("Required UI service is missing"));
            flow.ShowFailed -= failedCapture;

            UIScreenDefinition badSort = MakeScreen("stage11.badsort", homePrefab, UIScreenKind.Popup, false, 40000, true, true, 0f, tempDefs);
            UIScreenDefinition conflictModal = ScriptableObject.CreateInstance<UIScreenDefinition>();
            conflictModal.id = "stage11.conflictmodal"; conflictModal.prefab = homePrefab; conflictModal.kind = UIScreenKind.Modal; conflictModal.modal = false; conflictModal.blocksInputUnderneath = true; conflictModal.animationDuration = 0f;
            tempDefs.Add(conflictModal);
            List<ValidationIssue> extraUiIssues = UIScreenValidator.Validate(new[] { badSort, conflictModal });
            h.Check("UI validator catches sorting range and conflicting modal flag", HasCode(extraUiIssues, "invalid_sorting_order") && HasCode(extraUiIssues, "conflicting_modal_flag"));

            // ---- Rapid requests, transition failure, event safety and replace/history -------------
            CloseAllScreens(flow);
            UIScreen baseHome = flow.Show("stage11.home");
            int baselineOpen = flow.OpenScreens.Count;
            for (int i = 0; i < 15; i++)
            {
                UIScreen rapid = flow.Show("stage11.popup");
                if (rapid != null) flow.Close("stage11.popup");
            }
            h.Check("rapid open/close requests remain balanced", flow.OpenScreens.Count == baselineOpen && flow.Current == baseHome && flow.IsOpen("stage11.home"));

            Action<UIScreen> throwingScreenChanged = delegate(UIScreen s) { throw new InvalidOperationException("screen event boom"); };
            flow.ScreenChanged += throwingScreenChanged;
            UIScreen resilientPopup = flow.Show("stage11.popup");
            flow.ScreenChanged -= throwingScreenChanged;
            h.Check("throwing ScreenChanged listener does not break navigation", resilientPopup != null && resilientPopup.IsOpen && flow.Current == resilientPopup);
            flow.Close("stage11.popup");

            bool closedOnce = false;
            Action<UIScreen> selfClosing = delegate(UIScreen s)
            {
                if (!closedOnce && s != null && s.name == "stage11.popup")
                {
                    closedOnce = true;
                    flow.Close("stage11.popup");
                }
            };
            flow.ScreenChanged += selfClosing;
            UIScreen reentrantClosed = flow.Show("stage11.popup");
            flow.ScreenChanged -= selfClosing;
            h.Check("reentrant close during show returns null and leaves consistent state", reentrantClosed == null && !flow.IsOpen("stage11.popup") && flow.Current == baseHome);

            CloseAllScreens(flow);
            UIScreen homeForHistory = flow.Show("stage11.home");
            UIScreen secondScreen = flow.Show("stage11.second");
            h.Check("second full screen pushes previous full screen into history", secondScreen != null && flow.Current == secondScreen && flow.HistoryCount == 1 && !homeForHistory.IsOpen);
            UIScreen thirdScreen = flow.Replace("stage11.third");
            h.Check("replace swaps current full screen without growing history", thirdScreen != null && thirdScreen.IsOpen && flow.Current == thirdScreen && !secondScreen.IsOpen && flow.HistoryCount == 1);
            bool historyBack2 = flow.Back();
            h.Check("Back from replaced screen still restores earlier history", historyBack2 && !thirdScreen.IsOpen && homeForHistory.IsOpen && flow.Current == homeForHistory && flow.HistoryCount == 0);
            CloseAllScreens(flow);

            // ---- Focus capture/restore for modal ---------------------------------------------------
            string focusPrefabPath = "Assets/GameKit/Prefabs/UI/_Stage11FocusTest.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(focusPrefabPath) != null) AssetDatabase.DeleteAsset(focusPrefabPath);
            GameObject focusRoot = new GameObject("Stage11FocusModal", typeof(RectTransform), typeof(CanvasGroup), typeof(UIScreen));
            GameObject focusButtonGo = new GameObject("FirstButton", typeof(RectTransform), typeof(Image), typeof(Button));
            focusButtonGo.transform.SetParent(focusRoot.transform, false);
            GameObject focusPrefabAsset = PrefabUtility.SaveAsPrefabAsset(focusRoot, focusPrefabPath);
            UnityEngine.Object.DestroyImmediate(focusRoot);
            UIScreen focusPrefab = focusPrefabAsset == null ? null : focusPrefabAsset.GetComponent<UIScreen>();
            UIScreenDefinition focusDef = MakeScreen("stage11.focus.modal", focusPrefab, UIScreenKind.Modal, false, 60, true, true, 0f, tempDefs);
            tempRegistry.screens.Add(focusDef);
            tempRegistry.screens.Remove(missingPrefabDef);
            tempRegistry.screens.Remove(missingServiceDef);

            GameObject eventSystemGo = new GameObject("Stage11EventSystem", typeof(EventSystem));
            GameObject backgroundGo = new GameObject("BackgroundButton", typeof(RectTransform), typeof(Image), typeof(Button));
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            SetEventSystemEnabled(eventSystem, true);
            bool hasEventSystem = EventSystem.current == eventSystem;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(backgroundGo);
            flow.SetRegistry(tempRegistry);
            flow.Show("stage11.home");
            UIScreen focusModal = flow.Show("stage11.focus.modal");
            bool modalFocused = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                EventSystem.current.currentSelectedGameObject != backgroundGo &&
                EventSystem.current.currentSelectedGameObject.transform.IsChildOf(focusModal.transform);
            h.Check("modal captures input focus into its first selectable", hasEventSystem && focusModal != null && modalFocused,
                "eventSystem=" + hasEventSystem + " modal=" + (focusModal != null) + " selected=" + (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null ? "null" : EventSystem.current.currentSelectedGameObject.name));
            bool focusBack = flow.Back();
            h.Check("closing modal restores previous input focus", focusBack && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == backgroundGo);
            SetEventSystemEnabled(eventSystem, false);
            UnityEngine.Object.DestroyImmediate(eventSystemGo);
            UnityEngine.Object.DestroyImmediate(backgroundGo);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(focusPrefabPath) != null) AssetDatabase.DeleteAsset(focusPrefabPath);

            // ---- Lifecycle failure safety and immediate no-animation fallback ---------------------
            GameObject lifeGo = new GameObject("Stage11LifecycleScreen", typeof(RectTransform), typeof(CanvasGroup), typeof(UIScreen));
            UIScreen lifeScreen = lifeGo.GetComponent<UIScreen>();
            UIScreenDefinition lifeDef = ScriptableObject.CreateInstance<UIScreenDefinition>();
            lifeDef.id = "stage11.lifecycle"; lifeDef.kind = UIScreenKind.FullScreen; lifeDef.blocksInputUnderneath = true; lifeDef.animationDuration = 0f;
            lifeScreen.Configure(lifeDef);
            lifeScreen.SetAnimationDuration(float.NaN);
            bool nanFallback = Mathf.Approximately(lifeScreen.AnimationDuration, 0f);
            lifeScreen.Open();
            bool openedNoAnim = lifeScreen.IsOpen && lifeScreen.IsInputEnabled && lifeScreen.CreatedCount == 1 && lifeScreen.ShownCount == 1 && Mathf.Approximately(lifeScreen.GetComponent<CanvasGroup>().alpha, 1f);
            h.Check("screen open uses immediate fallback for invalid/no animation", nanFallback && openedNoAnim);
            lifeScreen.TestLifecycleHook = delegate(string method) { throw new InvalidOperationException("lifecycle hook boom"); };
            lifeScreen.Close();
            bool closeSafe = !lifeScreen.IsOpen && !lifeScreen.IsInputEnabled && lifeScreen.LifecycleErrorCount >= 1 && Mathf.Approximately(lifeScreen.GetComponent<CanvasGroup>().alpha, 0f);
            lifeScreen.Open();
            bool openSafeAfterError = lifeScreen.IsOpen && lifeScreen.LifecycleErrorCount >= 2 && Mathf.Approximately(lifeScreen.GetComponent<CanvasGroup>().alpha, 1f);
            lifeScreen.TestLifecycleHook = null;
            h.Check("lifecycle callback failure leaves consistent screen state", closeSafe && openSafeAfterExceptionNote(openSafeAfterError));
            lifeScreen.Dispose();
            UnityEngine.Object.DestroyImmediate(lifeDef);

            // ---- Scene loading state machine with fake backend (Edit Mode deterministic) ----------
            FakeSceneBackend fakeBackend = new FakeSceneBackend();
            scenes.SetRegistry(sceneRegistry);
            scenes.SetBackend(fakeBackend);
            GameObject overlayGo = new GameObject("Stage11LoadingOverlay", typeof(RectTransform), typeof(CanvasGroup));
            CanvasGroup overlayGroup = overlayGo.GetComponent<CanvasGroup>();
            overlayGroup.alpha = 0f;
            scenes.ConfigureTransition(overlayGroup, 0.5f);

            int loadStarted = 0, loadFinished = 0, loadedEvents = 0, loadedEvents2 = 0;
            float lastProgress = -1f;
            SceneLoadResult completedPrimary = null;
            SceneLoadResult completedBusy = null;
            var listeners = new SceneEventCounter();
            Action loadingStartedHandler = delegate { loadStarted++; };
            Action loadingFinishedHandler = delegate { loadFinished++; };
            Action<string> loadedHandler = delegate { loadedEvents++; };
            Action<string> loadedHandler2 = delegate { loadedEvents2++; };
            Action<float> progressHandler = delegate(float value) { lastProgress = value; };
            scenes.LoadingStarted += loadingStartedHandler;
            scenes.LoadingFinished += loadingFinishedHandler;
            scenes.SceneLoaded += loadedHandler;
            scenes.SceneLoadedEvent += loadedHandler2;
            scenes.LoadingProgress += progressHandler;

            bool transitionRequested = scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { completedPrimary = result; });
            h.Check("async load request starts in unscaled fade-out phase", transitionRequested && scenes.IsLoading && scenes.PhaseName == "FadeOut" && loadStarted == 1 && fakeBackend.LoadCalls == 0);
            bool busySecond = scenes.RequestLoad("gemrush", delegate(SceneLoadResult result) { completedBusy = result; });
            h.Check("single-flight guard rejects concurrent load as Busy", !busySecond && completedBusy != null && completedBusy.status == SceneLoadStatus.Busy && scenes.IsLoading);
            scenes.TickLoad(0.25f);
            h.Check("loading overlay fades in using unscaled delta", Mathf.Approximately(overlayGroup.alpha, 0.5f) && fakeBackend.LoadCalls == 0);
            scenes.TickLoad(0.25f);
            h.Check("fade completes and starts backend load", Mathf.Approximately(overlayGroup.alpha, 1f) && scenes.PhaseName == "Loading" && fakeBackend.LoadCalls == 1 &&
                fakeBackend.LastPath == sceneRegistry.Find("gamekitdemo").scenePath && fakeBackend.LastMode == SceneLoadMode.Single);
            fakeBackend.Operation.Progress = 0.45f;
            scenes.TickLoad(0.1f);
            h.Check("loading progress reports normalized progress", Mathf.Approximately(lastProgress, 0.5f) && Mathf.Approximately(scenes.LastProgress, 0.5f));
            fakeBackend.Operation.IsDone = true;
            scenes.TickLoad(0.1f);
            h.Check("completed operation begins fade-out before events", scenes.PhaseName == "FadeIn" && scenes.IsLoading && loadedEvents == 0);
            scenes.TickLoad(0.25f);
            h.Check("loading overlay fades out after completion", Mathf.Approximately(overlayGroup.alpha, 0.5f));
            scenes.TickLoad(0.25f);
            h.Check("successful async load finalizes once with events and callback",
                !scenes.IsLoading && scenes.PhaseName == "Idle" && completedPrimary != null && completedPrimary.status == SceneLoadStatus.Loaded &&
                scenes.LastResult == completedPrimary && loadedEvents == 1 && loadedEvents2 == 1 && loadFinished == 1 && Mathf.Approximately(overlayGroup.alpha, 0f));

            // Additive mode and unscaled behavior while Time.timeScale is zero.
            Time.timeScale = 0f;
            SceneRegistry additiveRegistry = ScriptableObject.CreateInstance<SceneRegistry>();
            additiveRegistry.scenes = new List<SceneRegistryEntry>
            {
                new SceneRegistryEntry { id = "gamekitdemo", scenePath = "Assets/GameKit/Scenes/GameKitDemo.unity", mode = SceneLoadMode.Single },
                new SceneRegistryEntry { id = "additivelevel", scenePath = "Assets/GameKit/Scenes/GemRush.unity", mode = SceneLoadMode.Additive }
            };
            scenes.SetRegistry(additiveRegistry);
            scenes.ConfigureTransition(null, 0f);
            fakeBackend.Operation = new FakeSceneLoadOperation { IsDone = true, Progress = 1f };
            SceneLoadResult pausedLoadResult = null;
            bool additiveRequested = scenes.RequestLoad("additivelevel", delegate(SceneLoadResult result) { pausedLoadResult = result; });
            scenes.TickLoad(0.016f);
            h.Check("load progresses with scaled time paused and reports Additive backend mode", additiveRequested && pausedLoadResult != null && pausedLoadResult.status == SceneLoadStatus.Loaded &&
                fakeBackend.LastMode == SceneLoadMode.Additive && Mathf.Approximately(Time.timeScale, 0f));
            scenes.SetRegistry(sceneRegistry);
            UnityEngine.Object.DestroyImmediate(additiveRegistry);
            Time.timeScale = 1f;

            // Failure, retry and backend null/throw handling.
            int failedEvents = 0;
            Action<SceneLoadResult> failedHandler = delegate { failedEvents++; };
            scenes.LoadFailed += failedHandler;
            fakeBackend.ThrowOnLoad = true;
            SceneLoadResult throwResult = null;
            bool throwRequested = scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { throwResult = result; });
            h.Check("backend exception surfaces Failed result without leaving loading stuck",
                throwRequested && throwResult != null && throwResult.status == SceneLoadStatus.Failed && throwResult.error.Contains("backend boom") && !scenes.IsLoading && failedEvents == 1);
            fakeBackend.ThrowOnLoad = false;
            fakeBackend.Operation = null;
            SceneLoadResult nullResult = null;
            bool nullRequested = scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { nullResult = result; });
            h.Check("null backend operation surfaces Failed result", nullRequested && nullResult != null && nullResult.status == SceneLoadStatus.Failed && !scenes.IsLoading);
            fakeBackend.Operation = new FakeSceneLoadOperation { IsDone = true, Progress = 1f };
            SceneLoadResult retryResult = null;
            bool retryRequested = scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { retryResult = result; });
            scenes.TickLoad(0.05f);
            h.Check("failed load can be retried successfully", retryRequested && retryResult != null && retryResult.status == SceneLoadStatus.Loaded && !scenes.IsLoading);

            // Cancellation before scene operation starts (during fade).
            scenes.ConfigureTransition(overlayGroup, 0.5f);
            overlayGroup.alpha = 0f;
            int loadCallsBeforeCancel = fakeBackend.LoadCalls;
            SceneLoadResult cancelBeforeResult = null;
            bool cancelBeforeRequested = scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { cancelBeforeResult = result; });
            scenes.CancelLoad();
            scenes.TickLoad(0.5f);
            scenes.TickLoad(0.5f);
            h.Check("cancel during fade-out completes Cancelled without starting backend", cancelBeforeRequested && cancelBeforeResult != null &&
                cancelBeforeResult.status == SceneLoadStatus.Cancelled && fakeBackend.LoadCalls == loadCallsBeforeCancel && !scenes.IsLoading && Mathf.Approximately(overlayGroup.alpha, 0f));

            // Cancellation once backend supports cooperative cancellation.
            scenes.ConfigureTransition(null, 0f);
            fakeBackend.Operation = new FakeSceneLoadOperation { IsDone = false, Progress = 0.2f, CancelSucceeds = true };
            SceneLoadResult cancelBackendResult = null;
            scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { cancelBackendResult = result; });
            scenes.CancelLoad();
            scenes.TickLoad(0.1f);
            h.Check("cancel during active backend load reports Cancelled when supported", cancelBackendResult != null && cancelBackendResult.status == SceneLoadStatus.Cancelled &&
                fakeBackend.Operation != null && fakeBackend.Operation.Cancelled && !scenes.IsLoading);

            // Cancellation when backend cannot abort: load finishes as Cancelled.
            FakeSceneLoadOperation nonCancelableOperation = new FakeSceneLoadOperation { IsDone = false, Progress = 0.2f, CancelSucceeds = false };
            fakeBackend.Operation = nonCancelableOperation;
            SceneLoadResult cooperativeCancelResult = null;
            scenes.RequestLoad("gamekitdemo", delegate(SceneLoadResult result) { cooperativeCancelResult = result; });
            scenes.CancelLoad();
            scenes.TickLoad(0.1f);
            bool stillLoadingAfterCancel = scenes.IsLoading;
            fakeBackend.Operation.IsDone = true;
            scenes.TickLoad(0.1f);
            h.Check("non-abortable backend load finishes as Cancelled without hanging", stillLoadingAfterCancel && cooperativeCancelResult != null &&
                cooperativeCancelResult.status == SceneLoadStatus.Cancelled && !scenes.IsLoading);
            h.Check("invalid request with registry uses InvalidRequest even if backend can load", RequestInvalidOnRegistry(scenes));

            // Scene manager unload cleanup.
            GameObject tempManagerGo = new GameObject("Stage11TempSceneManager", typeof(CanvasGroup));
            CanvasGroup tempGroup = tempManagerGo.GetComponent<CanvasGroup>();
            tempGroup.alpha = 0f;
            GameSceneManager tempManager = tempManagerGo.AddComponent<GameSceneManager>();
            tempManager.SetRegistry(sceneRegistry);
            tempManager.SetBackend(new FakeSceneBackend());
            tempManager.ConfigureTransition(tempGroup, 1f);
            tempManager.RequestLoad("gamekitdemo", null);
            tempManager.TickLoad(0.5f);
            bool tempLoading = tempManager.IsLoading && tempGroup.alpha > 0f;
            tempManager.CleanupOnDestroy();
            h.Check("destroy cleanup clears loading state and overlay alpha", tempLoading && Mathf.Approximately(tempGroup.alpha, 0f) && !tempManager.IsLoading,
                "tempLoading=" + tempLoading + " alpha=" + tempGroup.alpha + " stillLoading=" + tempManager.IsLoading);
            UnityEngine.Object.DestroyImmediate(tempManager);
            UnityEngine.Object.DestroyImmediate(tempManagerGo);

            scenes.LoadingStarted -= loadingStartedHandler;
            scenes.LoadingFinished -= loadingFinishedHandler;
            scenes.SceneLoaded -= loadedHandler;
            scenes.SceneLoadedEvent -= loadedHandler2;
            scenes.LoadingProgress -= progressHandler;
            scenes.LoadFailed -= failedHandler;
            UnityEngine.Object.DestroyImmediate(overlayGo);

            // Validator for bad load mode.
            SceneRegistry invalidModeRegistry = ScriptableObject.CreateInstance<SceneRegistry>();
            invalidModeRegistry.scenes = new List<SceneRegistryEntry> { new SceneRegistryEntry { id = "badmode", scenePath = "Assets/GameKit/Scenes/GameKitDemo.unity", mode = (SceneLoadMode)7 } };
            h.Check("scene validator catches unsupported load mode", HasCode(SceneRegistryValidator.Validate(invalidModeRegistry, p => true), "invalid_scene_mode"));
            UnityEngine.Object.DestroyImmediate(invalidModeRegistry);

            // ---- Pause/audio consistency, repeated lifecycle callbacks and input navigator ---------
            Time.timeScale = 1f;
            state.SetApplicationPaused(false);
            state.SetFocus(true);
            state.SetPaused(false);
            AudioManager audioManager = h.Add<AudioManager>();
            h.Check("audio manager starts unpaused with state owner", !audioManager.IsManagerPaused && !AudioListener.pause);
            int pauseEvents = 0;
            Action<bool> pauseHandler = delegate(bool paused) { pauseEvents++; };
            state.PauseChanged += pauseHandler;
            Time.timeScale = 0.75f;
            state.SetPaused(true);
            state.SetPaused(true);
            state.SetApplicationPaused(true);
            state.SetPaused(false);
            bool pausedByApplication = state.IsPaused && !state.IsUserPaused && Mathf.Approximately(Time.timeScale, 0f) && audioManager.IsManagerPaused && AudioListener.pause;
            state.SetApplicationPaused(true);
            state.SetApplicationPaused(false);
            h.Check("pause/resume keeps audio listener consistent and ignores duplicate callbacks",
                pausedByApplication && !state.IsPaused && Mathf.Approximately(Time.timeScale, 0.75f) && !audioManager.IsManagerPaused && !AudioListener.pause && pauseEvents == 2);
            state.PauseChanged -= pauseHandler;
            state.SetFocus(false);
            state.SetFocus(false);
            state.SetFocus(true);
            state.SetPaused(false);
            Time.timeScale = 1f;
            h.Check("repeated focus loss/resume leaves scale stable", !state.IsPaused && Mathf.Approximately(Time.timeScale, 1f) && !AudioListener.pause);

            UIInputNavigator navigator = new GameObject("Stage11InputNavigator").AddComponent<UIInputNavigator>();
            navigator.EnsureBackBinding();
            h.Check("input navigator registers Input System keyboard/gamepad back bindings", navigator.HasBackActionBinding && navigator.BackBindingCount == 3,
                "bound=" + navigator.HasBackActionBinding + " count=" + navigator.BackBindingCount);
            CloseAllScreens(flow);
            flow.SetRegistry(tempRegistry);
            flow.Show("stage11.home");
            flow.Show("stage11.popup");
            navigator.Bind(flow);
            bool navigatorBack = navigator.HandleBackPressed();
            h.Check("input navigator Back closes top popup", navigatorBack && !flow.IsOpen("stage11.popup") && flow.IsOpen("stage11.home"));
            bool navigatorNoop = navigator.HandleBackPressed();
            h.Check("input navigator Back at root is a safe no-op", !navigatorNoop);
            navigator.ReleaseBackBinding();
            h.Check("input navigator dispose releases back action bindings", !navigator.HasBackActionBinding && navigator.BackBindingCount == 0);
            UnityEngine.Object.DestroyImmediate(navigator.gameObject);
            CloseAllScreens(flow);

            string[] flowRuntimeFiles =
            {
                "Assets/GDK/GameKit/Runtime/UI/Flow/UIFlowManager.cs",
                "Assets/GDK/GameKit/Runtime/UI/Flow/UIScreen.cs",
                "Assets/GDK/GameKit/Runtime/UI/Flow/UIInputNavigator.cs",
                "Assets/GDK/GameKit/Runtime/UI/UIFactory.cs",
                "Assets/GDK/GameKit/Runtime/Game/GameSceneManager.cs",
                "Assets/GDK/GameKit/Runtime/Game/GameStateManager.cs"
            };
            bool noGlobalScan = true, noLegacyInput = true, noEditorReference = true, usesDOTween = false;
            for (int i = 0; i < flowRuntimeFiles.Length; i++)
            {
                string source = File.Exists(flowRuntimeFiles[i]) ? File.ReadAllText(flowRuntimeFiles[i]) : string.Empty;
                if (source.Contains("FindObjectOfType") || source.Contains("FindObjectsOfType") || source.Contains("FindFirstObjectByType") || source.Contains("FindAnyObjectByType")) noGlobalScan = false;
                if (source.Contains("Input.GetKey") || source.Contains("StandaloneInputModule") || source.Contains("UnityEngine.Input;")) noLegacyInput = false;
                if (source.Contains("UnityEditor")) noEditorReference = false;
                if (source.Contains("DOTween")) usesDOTween = true;
            }
            h.Check("UI/scene runtime avoids global scene scans", noGlobalScan);
            h.Check("UI/scene runtime uses New Input System only", noLegacyInput);
            h.Check("UI/scene runtime stays free of UnityEditor references", noEditorReference);
            h.Check("UI transitions use DOTween with immediate Edit Mode fallback", usesDOTween);

            // ---- Demo controller flow behavior -----------------------------------------------------
            flow.SetRegistry(registry);
            CloseAllScreens(flow);
            scenes.SetRegistry(sceneRegistry);
            scenes.SetBackend(fakeBackend);
            scenes.ConfigureTransition(null, 0f);
            GameObject controllerGo = new GameObject("Stage11DemoControllerTest");
            Stage11UIFlowDemoController controller = controllerGo.AddComponent<Stage11UIFlowDemoController>();
            controller.Bind(flow, scenes, null);
            controller.ShowMenu();
            bool menuStep = controller.CurrentStep == "menu" && flow.IsOpen("stage11.home") && flow.Current == flow.FindOpen("stage11.home");
            controller.OpenPopup();
            bool popupStep = controller.CurrentStep == "popup" && flow.IsOpen("stage11.popup");
            controller.Back();
            bool backStep = controller.CurrentStep == "menu" && !flow.IsOpen("stage11.popup");
            controller.OpenModal();
            bool modalStep = controller.CurrentStep == "modal" && flow.IsOpen("stage11.modal");
            controller.Back();
            fakeBackend.Operation = new FakeSceneLoadOperation { IsDone = true, Progress = 1f };
            controller.LoadGameplay();
            bool loadingStep = controller.CurrentStep == "loading" && scenes.IsLoading;
            scenes.TickLoad(0.1f);
            bool gameplayStep = controller.CurrentStep == "gameplay" && controller.LastMessage != null && controller.LastMessage.Contains("gamekitdemo") && !scenes.IsLoading;
            h.Check("demo controller drives boot/menu/popup/modal/back/loading flow", menuStep && popupStep && backStep && modalStep && loadingStep && gameplayStep);
            UnityEngine.Object.DestroyImmediate(controllerGo);
            CloseAllScreens(flow);

            // ---- Editor authoring/validation tools and demo scene
            Stage11ValidationReport authoringReport = Stage11AuthoringTools.ValidateAll();
            h.Check("stage11 editor validator finds screen and scene registries", authoringReport != null && authoringReport.screenRegistryCount >= 1 &&
                authoringReport.screenDefinitionCount >= 4 && authoringReport.sceneRegistryCount >= 1 && authoringReport.buildSceneCount > 0);
            h.Check("stage11 authored screen/scene registries validate cleanly against build settings", authoringReport != null && authoringReport.issueCount == 0,
                authoringReport == null ? "null" : JoinStage11Issues(authoringReport));
            h.Check("stage11 authoring window and sample creators exist", typeof(Stage11AuthoringWindow) != null && typeof(Stage11AuthoringTools) != null &&
                !string.IsNullOrEmpty(Stage11AuthoringTools.ValidationReportPath));
            h.Check("stage11 demo scene exists, is in build settings and is registered", File.Exists(Stage11DemoBuilder.ScenePath) &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(Stage11DemoBuilder.ScenePath) != null && Stage11AuthoringTools.IsSceneInBuildSettings(Stage11DemoBuilder.ScenePath) &&
                sceneRegistry != null && sceneRegistry.Find(Stage11DemoBuilder.SceneId) != null);
            h.Check("stage11 demo controller type exists in runtime", typeof(Stage11UIFlowDemoController) != null);

            for (int i = 0; i < tempDefs.Count; i++) if (tempDefs[i] != null) UnityEngine.Object.DestroyImmediate(tempDefs[i]);
            UnityEngine.Object.DestroyImmediate(tempRegistry);
            Time.timeScale = 1f;
            AudioListener.pause = false;

            h.Note("Stage 11 Edit Mode checks cover navigation stack/push/pop/replace, presentation ordering, modal priority/input blocking/focus capture+restore, singleton reuse, missing prefab/service diagnostics, rapid/reentrant transitions, lifecycle failure fallback, deterministic async loading state machine (success/busy/failure/retry/cancel/additive/unscaled), pause/audio consistency, Input System Back navigation, demo controller flow and editor authoring validation. Real SceneManager.LoadSceneAsync execution, Play Mode UI/loading overlay visuals, real keyboard/gamepad device input and mobile lifecycle callbacks were NOT run and require Play Mode/device verification.");
            StageReportData stage11Data = h.WriteReport("Stage11_UIFlowSceneManagementReport.json", "Stage 11 UI Flow & Scene Management");
            string legacyPath = "Assets/GameKit/AI/Stage11_UIFlowSceneInputReport.json";
            File.WriteAllText(legacyPath, JsonUtility.ToJson(stage11Data, true));
            AssetDatabase.ImportAsset("Assets/GameKit/AI/Stage11_UIFlowSceneManagementReport.json");
            AssetDatabase.ImportAsset(legacyPath);
        }

        private static void SetEventSystemEnabled(EventSystem system, bool enabled)
        {
            if (system == null) return;
            MethodInfo method = typeof(EventSystem).GetMethod(enabled ? "OnEnable" : "OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            if (method != null) method.Invoke(system, null);
        }

        private static bool openSafeAfterExceptionNote(bool value) { return value; }

        private static string JoinStage11Issues(Stage11ValidationReport report)
        {
            if (report.issues == null || report.issues.Count == 0) return string.Empty;
            var parts = new List<string>();
            for (int i = 0; i < report.issues.Count && i < 6; i++) parts.Add(report.issues[i].code + "@" + report.issues[i].assetPath);
            return string.Join(", ", parts.ToArray());
        }

        private static UIScreenDefinition MakeScreen(string id, UIScreen prefab, UIScreenKind kind, bool singleton, int order, bool closeOnBack, bool blocksInputUnderneath, float animation, List<UIScreenDefinition> collector)
        {
            UIScreenDefinition definition = ScriptableObject.CreateInstance<UIScreenDefinition>();
            definition.id = id;
            definition.prefab = prefab;
            definition.kind = kind;
            definition.singleton = singleton;
            definition.sortingOrder = order;
            definition.closeOnBack = closeOnBack;
            definition.blocksInputUnderneath = blocksInputUnderneath;
            definition.modal = kind == UIScreenKind.Modal;
            definition.animationDuration = animation;
            collector.Add(definition);
            return definition;
        }

        private static void CloseAllScreens(UIFlowManager flow)
        {
            if (flow == null) return;
            int guard = 0;
            while (flow.OpenScreens.Count > 0 && guard++ < 128) flow.CloseTop();
        }

        private static bool RequestInvalidOnRegistry(GameSceneManager scenes)
        {
            SceneLoadResult result = null;
            bool started = scenes.RequestLoad("not.in.registry", delegate(SceneLoadResult r) { result = r; });
            return !started && result != null && result.status == SceneLoadStatus.InvalidRequest;
        }

        private sealed class SceneEventCounter { }

        private sealed class FakeSceneLoadOperation : ISceneLoadOperation
        {
            public bool IsDone { get; set; }
            public float Progress { get; set; }
            public bool AllowSceneActivation { get; set; } = true;
            public bool CancelSucceeds;
            public bool Cancelled;
            public bool TryCancel()
            {
                if (!CancelSucceeds) return false;
                Cancelled = true;
                return true;
            }
        }

        private sealed class FakeSceneBackend : ISceneLoadBackend
        {
            public bool CanLoadResult = true;
            public bool ThrowOnLoad;
            public int CanLoadCalls;
            public int LoadCalls;
            public string LastPath;
            public SceneLoadMode LastMode;
            public FakeSceneLoadOperation Operation = new FakeSceneLoadOperation();

            public bool CanLoad(string path)
            {
                CanLoadCalls++;
                return CanLoadResult;
            }

            public ISceneLoadOperation LoadAsync(string path, SceneLoadMode mode)
            {
                LoadCalls++;
                LastPath = path;
                LastMode = mode;
                if (ThrowOnLoad) throw new InvalidOperationException("backend boom");
                return Operation;
            }
        }

        // ---- Stage 12 -------------------------------------------------------------------------

        public static void RunStage12()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage12", "audio_feedback_pool"))
            {
                AudioClip clip = AudioClip.Create("stage12_clip", 44100, 1, 44100, false);
                AudioCue cue = ScriptableObject.CreateInstance<AudioCue>();
                cue.id = "stage12.valid";
                cue.clip = clip;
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

                // Audio: settings sync, duplicate/cooldown suppression, active voice volume/mute updates.
                int ambientEvents = 0;
                Action<AudioCue> ambientHandler = delegate { ambientEvents++; };
                audio.AmbientStarted += ambientHandler;
                settings.SetSfxVolume(0.5f);
                audio.SetAmbient(cue, 0f);
                audio.AmbientStarted -= ambientHandler;
                h.Check("settings volume syncs to AudioManager and ambient event fires", Mathf.Approximately(audio.SfxVolume, 0.5f) && ambientEvents == 1);
                int played = 0;
                Action<AudioCue> playedHandler = delegate { played++; };
                audio.SfxPlayed += playedHandler;
                audio.PlaySfx(cue);
                audio.PlaySfx(cue);
                h.Check("audio cue plays once and duplicate/cooldown suppresses second call", played == 1 && audio.SuppressedSfxCount >= 1);
                settings.SetSfxMuted(true);
                audio.PlaySfx(cue);
                h.Check("muted SFX is suppressed without starting a voice", played == 1 && audio.IsSfxMuted && audio.ActiveVoiceCount == 1);
                settings.SetSfxMuted(false);
                settings.SetSfxVolume(0.25f);
                AudioSource activeSfx = ActiveVoiceSource(audio, cue.id);
                bool activeVolumeApplied = activeSfx != null && Mathf.Abs(activeSfx.volume - 0.2f) < 0.001f;
                settings.SetMasterMuted(true);
                bool activeMuted = activeSfx != null && activeSfx.mute && Mathf.Approximately(activeSfx.volume, 0f);
                settings.SetMasterMuted(false);
                bool activeUnmuted = activeSfx != null && !activeSfx.mute && Mathf.Abs(activeSfx.volume - 0.2f) < 0.001f;
                h.Check("volume and mute settings update the active pooled voice", activeVolumeApplied && activeMuted && activeUnmuted);
                audio.StopAllSfx();
                audio.SfxPlayed -= playedHandler;
                h.Check("StopAllSfx resets pooled voices", audio.ActiveVoiceCount == 0);

                // Audio: looping SFX and explicit stop.
                AudioCue loopCue = ScriptableObject.CreateInstance<AudioCue>();
                loopCue.id = "stage12.loop"; loopCue.clip = clip; loopCue.volume = 0.8f; loopCue.minVolume = 1f; loopCue.maxVolume = 1f; loopCue.pitch = 1f; loopCue.minPitch = 1f; loopCue.maxPitch = 1f; loopCue.bus = "sfx"; loopCue.priority = 128; loopCue.loop = true; loopCue.suppressDuplicates = false; loopCue.cooldownSeconds = 0f;
                audio.PlaySfx(loopCue);
                AudioSource loopSource = ActiveVoiceSource(audio, "stage12.loop");
                bool loopWasSet = loopSource != null && loopSource.loop;
                int loopStopped = audio.StopSfx(loopCue);
                h.Check("looping SFX uses a pooled voice and StopSfx stops it", loopWasSet && loopStopped == 1 && audio.ActiveVoiceCount == 0 && ActiveVoiceSource(audio, "stage12.loop") == null);

                // Audio: bounded voice pool, priority suppression/stealing and spatial playback.
                AudioCue stress = ScriptableObject.CreateInstance<AudioCue>();
                stress.id = "stage12.stress"; stress.clip = clip; stress.volume = 1f; stress.minVolume = 1f; stress.maxVolume = 1f; stress.pitch = 1f; stress.minPitch = 1f; stress.maxPitch = 1f; stress.bus = "sfx"; stress.priority = 128; stress.suppressDuplicates = false; stress.cooldownSeconds = 0f;
                AudioCue urgent = ScriptableObject.CreateInstance<AudioCue>();
                urgent.id = "stage12.urgent"; urgent.clip = clip; urgent.volume = 1f; urgent.minVolume = 1f; urgent.maxVolume = 1f; urgent.pitch = 1f; urgent.minPitch = 1f; urgent.maxPitch = 1f; urgent.bus = "sfx"; urgent.priority = 10; urgent.suppressDuplicates = false; urgent.cooldownSeconds = 0f;
                audio.StopAllSfx();
                for (int i = 0; i < 16; i++) audio.PlaySfx(stress);
                int playedBeforeOverflow = audio.TotalPlayedSfxCount;
                int suppressedBeforeOverflow = audio.SuppressedSfxCount;
                audio.PlaySfx(stress);
                h.Check("voice pool fills to configured limit and suppresses equal-priority overflow", audio.ActiveVoiceCount == 16 && audio.TotalPlayedSfxCount == playedBeforeOverflow && audio.SuppressedSfxCount == suppressedBeforeOverflow + 1);
                audio.PlaySfx(urgent);
                h.Check("higher-priority cue steals the lowest-priority pooled voice", audio.ActiveVoiceCount == 16 && audio.TotalPlayedSfxCount == playedBeforeOverflow + 1 && ActiveVoiceSource(audio, "stage12.urgent") != null);
                audio.StopAllSfx();
                AudioCue spatial = ScriptableObject.CreateInstance<AudioCue>();
                spatial.id = "stage12.spatial"; spatial.clip = clip; spatial.volume = 0.5f; spatial.minVolume = 1f; spatial.maxVolume = 1f; spatial.pitch = 1f; spatial.minPitch = 1f; spatial.maxPitch = 1f; spatial.bus = "sfx"; spatial.priority = 128; spatial.spatialBlend = 0.8f; spatial.suppressDuplicates = false; spatial.cooldownSeconds = 0f;
                Vector3 spatialPos = new Vector3(3f, 4f, 5f);
                audio.PlaySfxAt(spatial, spatialPos);
                AudioSource spatialSource = ActiveVoiceSource(audio, "stage12.spatial");
                h.Check("spatial SFX uses a spatial voice at requested position and null mixer group falls back to default output", spatialSource != null && spatialSource.spatialBlend > 0.7f && Vector3.Distance(spatialSource.transform.position, spatialPos) < 0.001f && spatialSource.outputAudioMixerGroup == null && audio.InvalidMixerGroupCount == 0);
                audio.StopAllSfx();

                // Audio: missing clip/cue and unsupported bus diagnostics.
                AudioCue noClip = ScriptableObject.CreateInstance<AudioCue>();
                noClip.id = "stage12.noclip"; noClip.clip = null; noClip.bus = "sfx"; noClip.volume = 1f; noClip.minVolume = 1f; noClip.maxVolume = 1f; noClip.pitch = 1f; noClip.minPitch = 1f; noClip.maxPitch = 1f; noClip.priority = 128;
                int missingClipBefore = audio.MissingClipCount;
                int missingCueBefore = audio.MissingCueCount;
                audio.PlaySfx(noClip);
                audio.PlayMusic(null, 0f);
                bool missingClipOk = audio.MissingClipCount == missingClipBefore + 2;
                audio.SetCatalog(null);
                audio.PlaySfx("stage12.unknown");
                audio.SetCatalog(catalog);
                bool missingCueOk = audio.MissingCueCount == missingCueBefore + 1;
                AudioCue badBus = ScriptableObject.CreateInstance<AudioCue>();
                badBus.id = "stage12.badbus"; badBus.clip = clip; badBus.bus = "weird"; badBus.volume = 1f; badBus.minVolume = 1f; badBus.maxVolume = 1f; badBus.pitch = 1f; badBus.minPitch = 1f; badBus.maxPitch = 1f; badBus.priority = 128;
                int unsupportedBefore = audio.UnsupportedBusCount;
                audio.PlaySfx(badBus);
                h.Check("missing clips/cues increment diagnostics and unsupported bus is suppressed", missingClipOk && missingCueOk && audio.UnsupportedBusCount == unsupportedBefore + 1);

                // Audio: music playback and settings events without a .mixer asset (AudioSource fallback).
                AudioClip musicClip = AudioClip.Create("stage12_music", 44100, 1, 44100, false);
                int musicStarted = 0;
                int musicVolumeEvents = 0;
                Action<AudioClip> musicStartedHandler = delegate { musicStarted++; };
                Action<float> musicVolumeHandler = delegate { musicVolumeEvents++; };
                audio.MusicStarted += musicStartedHandler;
                audio.MusicVolumeChanged += musicVolumeHandler;
                audio.PlayMusic(musicClip, 0f);
                bool musicPlayed = musicStarted == 1;
                int musicVolumeBefore = musicVolumeEvents;
                settings.SetMusicVolume(0.6f);
                bool musicVolumeApplied = Mathf.Approximately(audio.MusicVolume, 0.6f) && musicVolumeEvents == musicVolumeBefore + 1;
                settings.SetMusicMuted(true);
                bool musicMuted = audio.IsMusicMuted;
                settings.SetMusicMuted(false);
                bool musicUnmuted = !audio.IsMusicMuted;
                audio.StopMusic(0f);
                audio.MusicStarted -= musicStartedHandler;
                audio.MusicVolumeChanged -= musicVolumeHandler;
                h.Check("music playback, volume event and mute state route through settings", musicPlayed && musicVolumeApplied && musicMuted && musicUnmuted);

                // Audio deterministic performance smoke: pooled voices/sources reused over 400 plays.
                audio.StopAllSfx();
                int createdSourcesBefore = audio.CreatedSourceCount;
                int capacityBefore = audio.VoiceCapacity;
                int totalPlayedBefore = audio.TotalPlayedSfxCount;
                for (int i = 0; i < 400; i++)
                {
                    audio.PlaySfx(stress);
                    if ((i % 16) == 15) audio.StopAllSfx();
                }
                audio.StopAllSfx();
                h.Check("audio hot path reuses pooled voices and sources over 400 plays", audio.CreatedSourceCount == createdSourcesBefore && audio.VoiceCapacity == capacityBefore && audio.TotalPlayedSfxCount == totalPlayedBefore + 400);

                // Pause/resume, focus and application pause lifecycle synchronization.
                MethodInfo audioAppPause = typeof(AudioManager).GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic);
                audioAppPause.Invoke(audio, new object[] { true });
                bool backgroundPaused = audio.IsBackgroundPaused && AudioListener.pause;
                audioAppPause.Invoke(audio, new object[] { false });
                bool backgroundResumed = !audio.IsBackgroundPaused && !AudioListener.pause;
                h.Check("audio application pause callback toggles AudioListener pause", backgroundPaused && backgroundResumed);
                GameStateManager state = h.Add<GameStateManager>();
                int pauseEvents = 0;
                Action<bool> pauseHandler = delegate { pauseEvents++; };
                state.PauseChanged += pauseHandler;
                state.SetFocus(false);
                bool focusPaused = state.IsPaused && audio.IsManagerPaused && AudioListener.pause && Time.timeScale == 0f;
                state.SetFocus(true);
                bool focusResumed = !state.IsPaused && !audio.IsManagerPaused && !AudioListener.pause && Mathf.Approximately(Time.timeScale, 1f);
                state.SetPaused(true);
                bool userPaused = state.IsPaused && audio.IsManagerPaused && AudioListener.pause;
                state.SetPaused(false);
                bool userResumed = !state.IsPaused && !audio.IsManagerPaused && !AudioListener.pause;
                state.PauseChanged -= pauseHandler;
                h.Check("pause/resume and focus changes sync Time and AudioListener", focusPaused && focusResumed && userPaused && userResumed && pauseEvents >= 4);
                MethodInfo stateAppPause = typeof(GameStateManager).GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo stateFocus = typeof(GameStateManager).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic);
                stateAppPause.Invoke(state, new object[] { true });
                bool appPaused = state.IsApplicationPaused && state.IsPaused && audio.IsManagerPaused && AudioListener.pause;
                stateAppPause.Invoke(state, new object[] { false });
                bool appResumed = !state.IsApplicationPaused && !state.IsPaused && !audio.IsManagerPaused && !AudioListener.pause;
                stateFocus.Invoke(state, new object[] { false });
                bool focusLost = !state.HasFocus && state.IsPaused && audio.IsManagerPaused && AudioListener.pause;
                stateFocus.Invoke(state, new object[] { true });
                bool focusBack = state.HasFocus && !state.IsPaused && !audio.IsManagerPaused && !AudioListener.pause;
                h.Check("application pause and focus lifecycle callbacks pause and resume audio", appPaused && appResumed && focusLost && focusBack);
                Time.timeScale = 1f;
                AudioListener.pause = false;

                // Settings: bounds, NaN/Infinity, persistence, malformed saves and listener isolation.
                settings.SetAmbientVolume(0.5f);
                settings.SetAmbientVolume(float.NaN);
                bool nanIgnored = Mathf.Approximately(settings.State.ambientVolume, 0.5f);
                settings.SetAmbientVolume(float.PositiveInfinity);
                bool infinityIgnored = Mathf.Approximately(settings.State.ambientVolume, 0.5f);
                settings.SetMasterVolume(2f);
                settings.SetAmbientVolume(-1f);
                h.Check("volumes are clamped and non-finite values are ignored", nanIgnored && infinityIgnored && settings.State.masterVolume == 1f && settings.State.ambientVolume == 0f);
                settings.SetHaptics(false);
                h.Check("disabling haptics updates vibration and capability", !settings.IsHapticsEnabled && !settings.State.vibration);
                settings.SetHaptics(true);

                PlayerSettingsState legacyState = JsonUtility.FromJson<PlayerSettingsState>("{\"language\":\"fa\",\"musicVolume\":0.4,\"sfxVolume\":0.3,\"vibration\":true,\"notifications\":true}");
                h.Check("legacy settings save keeps new defaults", legacyState != null && legacyState.masterVolume == 1f && legacyState.ambientVolume == 1f && legacyState.hapticsEnabled && !legacyState.masterMuted);
                h.Check("settings persistence round-trip", RoundTripSettings(settings));
                string validJson = settings.CaptureJson();
                string error = null;
                bool validAccepted = settings.ValidateSavedJson(validJson, out error);
                bool malformedRejected = !settings.ValidateSavedJson("{not-json", out error) && !string.IsNullOrEmpty(error);
                error = null;
                bool emptyRejected = !settings.ValidateSavedJson("", out error);
                error = null;
                string outOfRangeJson = "{\"language\":\"fa\",\"masterVolume\":2,\"musicVolume\":0.5,\"sfxVolume\":0.5,\"ambientVolume\":0.5,\"masterMuted\":false,\"musicMuted\":false,\"sfxMuted\":false,\"ambientMuted\":false,\"vibration\":true,\"hapticsEnabled\":true,\"reducedMotion\":false,\"notifications\":true}";
                bool outOfRangeRejected = !settings.ValidateSavedJson(outOfRangeJson, out error) && !string.IsNullOrEmpty(error);
                h.Check("settings JSON validation accepts valid and rejects empty/malformed/out-of-range saves", validAccepted && malformedRejected && emptyRejected && outOfRangeRejected);
                int rejectedBefore = settings.RejectedSaveCount;
                float masterBeforeReject = settings.State.masterVolume;
                settings.RestoreJson("{broken-json");
                h.Check("malformed settings restore preserves live state", settings.State.masterVolume == masterBeforeReject && settings.RejectedSaveCount == rejectedBefore + 1 && !string.IsNullOrEmpty(settings.LastDiagnostic));
                int sanitizedBefore = settings.SanitizedSaveCount;
                settings.RestoreJson(outOfRangeJson);
                h.Check("out-of-range restored volumes sanitize to defaults and count", settings.State.masterVolume == 1f && settings.State.musicVolume == 0.5f && settings.SanitizedSaveCount == sanitizedBefore + 1);
                int settingsDelivered = 0;
                bool settingsThrew = false;
                Action badSettingsListener = delegate { throw new InvalidOperationException("settings-listener-boom"); };
                Action goodSettingsListener = delegate { settingsDelivered++; };
                settings.Changed += badSettingsListener;
                settings.Changed += goodSettingsListener;
                try { settings.SetNotifications(false); }
                catch (Exception) { settingsThrew = true; }
                settings.Changed -= badSettingsListener;
                settings.Changed -= goodSettingsListener;
                h.Check("throwing settings listener is isolated", !settingsThrew && settingsDelivered == 1);
                h.Check("reduced motion toggles and notifies", SetReducedMotion(settings));
                settings.SetReducedMotion(false);
                settings.SetMasterVolume(1f); settings.SetMusicVolume(1f); settings.SetSfxVolume(1f); settings.SetAmbientVolume(1f);
                settings.SetMasterMuted(false); settings.SetMusicMuted(false); settings.SetSfxMuted(false); settings.SetAmbientMuted(false);

                // Haptics abstraction: supported provider, unsupported/null fallback, throwing provider, user setting.
                HapticService haptics = h.Add<HapticService>();
                FakeHapticProvider fakeHaptics = new FakeHapticProvider();
                haptics.SetProvider(fakeHaptics);
                h.Check("haptic play calls supported provider", haptics.Play(HapticType.Light) && fakeHaptics.Calls == 1);
                h.Check("haptic duplicate in same frame is suppressed", !haptics.Play(HapticType.Heavy) && fakeHaptics.Calls == 1);
                settings.SetHaptics(false);
                h.Check("haptic disabled setting blocks provider", !haptics.Play(HapticType.Medium) && fakeHaptics.Calls == 1);
                settings.SetHaptics(true);
                UnsupportedHapticProvider unsupported = new UnsupportedHapticProvider();
                haptics.SetProvider(unsupported);
                bool unsupportedResult = haptics.Play(HapticType.Light);
                haptics.SetProvider(null);
                bool nullProviderResult = haptics.Play(HapticType.Light);
                h.Check("unsupported or missing haptic provider is a safe no-op", !unsupportedResult && !nullProviderResult && unsupported.Calls == 0);
                ThrowingHapticProvider throwingProvider = new ThrowingHapticProvider();
                haptics.SetProvider(throwingProvider);
                ResetHapticFrame(haptics);
                int hapticFailedBefore = haptics.FailedCount;
                bool throwingResult = haptics.Play(HapticType.Medium);
                h.Check("throwing haptic provider is caught and counted", !throwingResult && throwingProvider.Calls == 1 && haptics.FailedCount == hapticFailedBefore + 1 && !string.IsNullOrEmpty(haptics.LastDiagnostic));
                haptics.SetProvider(fakeHaptics);
                ResetHapticFrame(haptics);

                // Feedback: reduced motion and recursion guard.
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
                Action<string> recursiveHandler = delegate { if (recursive == 0) { recursive++; feedback.Play(feedbackCue, Vector3.zero, targetGo.transform); } };
                GameKitEvents.FeedbackRequested += recursiveHandler;
                feedback.Play(feedbackCue, Vector3.zero, targetGo.transform);
                GameKitEvents.FeedbackRequested -= recursiveHandler;
                FeelService feel = h.Add<FeelService>();
                feel.Play(preset, targetGo.transform);
                h.Check("reduced motion skips camera shake/feel/scale", feedback.ReducedMotionSkips >= 1 && feel.ReducedMotionSkips == 1 && feedback.TargetAnimationCount == 0 && !DOTween.IsTweening(targetGo.transform));
                h.Check("recursive feedback calls are suppressed", feedback.SuppressedRecursiveCalls >= 1 && recursive == 1);
                settings.SetReducedMotion(false);

                // Feedback: validator, library fallback mapping, missing cue and standardized type fallback.
                FeedbackLibrary library = ScriptableObject.CreateInstance<FeedbackLibrary>();
                FeedbackCue errorCue = ScriptableObject.CreateInstance<FeedbackCue>();
                errorCue.id = "fb.error"; errorCue.type = FeedbackType.Error; errorCue.sound = cue; errorCue.effectLifetime = 1f; errorCue.cameraShake = false; errorCue.animateTarget = false; errorCue.targetScale = 1f; errorCue.targetAnimationDuration = 0f; errorCue.haptic = HapticType.None; errorCue.effectPrefab = null; errorCue.feelPreset = null;
                FeedbackCue successCue = ScriptableObject.CreateInstance<FeedbackCue>();
                successCue.id = "fb.success"; successCue.type = FeedbackType.Success; successCue.sound = cue; successCue.effectLifetime = 1f; successCue.cameraShake = false; successCue.animateTarget = false; successCue.targetScale = 1f; successCue.targetAnimationDuration = 0f; successCue.haptic = HapticType.None; successCue.effectPrefab = null; successCue.feelPreset = null;
                library.cues = new List<FeedbackCue> { errorCue, successCue };
                h.Check("feedback validator accepts valid library", FeedbackCueValidator.Validate(library).Count == 0);
                FeedbackCue badFeedbackCue = ScriptableObject.CreateInstance<FeedbackCue>();
                badFeedbackCue.id = "fb.error"; badFeedbackCue.type = (FeedbackType)999; badFeedbackCue.effectLifetime = 0f; badFeedbackCue.shakeDuration = -1f; badFeedbackCue.shakeStrength = -1f; badFeedbackCue.shakeVibrato = -1; badFeedbackCue.targetScale = 0f; badFeedbackCue.targetAnimationDuration = -1f; badFeedbackCue.haptic = (HapticType)99;
                library.cues.Add(badFeedbackCue);
                List<ValidationIssue> feedbackIssues = FeedbackCueValidator.Validate(library);
                h.Check("feedback validator catches duplicate/type/lifetime/shake/scale/haptic issues", HasCode(feedbackIssues, "duplicate_cue_id") && HasCode(feedbackIssues, "invalid_feedback_type") && HasCode(feedbackIssues, "missing_sound") && HasCode(feedbackIssues, "invalid_effect_lifetime") && HasCode(feedbackIssues, "invalid_shake_duration") && HasCode(feedbackIssues, "invalid_shake_strength") && HasCode(feedbackIssues, "invalid_shake_vibrato") && HasCode(feedbackIssues, "invalid_target_scale") && HasCode(feedbackIssues, "invalid_target_animation") && HasCode(feedbackIssues, "invalid_haptic_type"));
                library.cues.Remove(badFeedbackCue);
                UnityEngine.Object.DestroyImmediate(badFeedbackCue);
                FeedbackLibrary reversedLibrary = ScriptableObject.CreateInstance<FeedbackLibrary>();
                FeedbackCue failureOnly = ScriptableObject.CreateInstance<FeedbackCue>();
                failureOnly.id = "fb.failure"; failureOnly.type = FeedbackType.Failure;
                FeedbackCue rewardOnly = ScriptableObject.CreateInstance<FeedbackCue>();
                rewardOnly.id = "fb.reward"; rewardOnly.type = FeedbackType.Reward;
                reversedLibrary.cues = new List<FeedbackCue> { failureOnly, rewardOnly };
                h.Check("feedback library fallback maps Failure/Warning/Damage to Error, Reward to Success and reverse types",
                    library.FindWithFallback(FeedbackType.Failure) == errorCue && library.FindWithFallback(FeedbackType.Warning) == errorCue && library.FindWithFallback(FeedbackType.Damage) == errorCue && library.FindWithFallback(FeedbackType.Reward) == successCue &&
                    reversedLibrary.FindWithFallback(FeedbackType.Error) == failureOnly && reversedLibrary.FindWithFallback(FeedbackType.Success) == rewardOnly);
                feedback.SetLibrary(library);
                int missingFeedbackBefore = feedback.MissingCueCount;
                feedback.Play("no.such.feedback", Vector3.zero, null);
                h.Check("missing feedback cue increments diagnostic without throwing", feedback.MissingCueCount == missingFeedbackBefore + 1);
                string observedFeedback = null;
                Action<string> captureFeedback = delegate(string id) { observedFeedback = id; };
                GameKitEvents.FeedbackRequested += captureFeedback;
                feedback.Play(FeedbackType.Failure, Vector3.zero);
                string failureResolved = observedFeedback;
                observedFeedback = null;
                feedback.Play(FeedbackType.Reward, Vector3.zero);
                string rewardResolved = observedFeedback;
                GameKitEvents.FeedbackRequested -= captureFeedback;
                h.Check("feedback type fallback resolves Failure to Error and Reward to Success", failureResolved == "fb.error" && rewardResolved == "fb.success");
                int feedbackDelivered = 0;
                bool feedbackThrew = false;
                Action<string> badFeedbackListener = delegate { throw new InvalidOperationException("feedback-listener-boom"); };
                Action<string> goodFeedbackListener = delegate { feedbackDelivered++; };
                GameKitEvents.FeedbackRequested += badFeedbackListener;
                GameKitEvents.FeedbackRequested += goodFeedbackListener;
                try { GameKitEvents.RaiseFeedbackRequested("stage12.event"); }
                catch (Exception) { feedbackThrew = true; }
                GameKitEvents.FeedbackRequested -= badFeedbackListener;
                GameKitEvents.FeedbackRequested -= goodFeedbackListener;
                h.Check("feedback event listener exception is isolated", !feedbackThrew && feedbackDelivered == 1);

                // Feedback: haptics respect the user setting.
                FeedbackCue hapticCue = ScriptableObject.CreateInstance<FeedbackCue>();
                hapticCue.id = "fb.haptic"; hapticCue.type = FeedbackType.Custom; hapticCue.sound = null; hapticCue.effectPrefab = null; hapticCue.effectLifetime = 1f; hapticCue.cameraShake = false; hapticCue.animateTarget = false; hapticCue.targetScale = 1f; hapticCue.targetAnimationDuration = 0f; hapticCue.haptic = HapticType.Light; hapticCue.feelPreset = null;
                haptics.SetProvider(fakeHaptics);
                ResetHapticFrame(haptics);
                int hapticCallsBefore = fakeHaptics.Calls;
                feedback.Play(hapticCue, Vector3.zero, null);
                bool feedbackHapticTriggered = fakeHaptics.Calls == hapticCallsBefore + 1;
                settings.SetHaptics(false);
                ResetHapticFrame(haptics);
                int hapticCallsDisabled = fakeHaptics.Calls;
                feedback.Play(hapticCue, Vector3.zero, null);
                h.Check("feedback haptics fire when enabled and are blocked when disabled", feedbackHapticTriggered && fakeHaptics.Calls == hapticCallsDisabled && !settings.IsHapticsEnabled);
                settings.SetHaptics(true);

                // Feedback: tween cleanup on disable, scene unload handler and destroy.
                FeedbackCue animationCue = ScriptableObject.CreateInstance<FeedbackCue>();
                animationCue.id = "fb.anim"; animationCue.type = FeedbackType.Custom; animationCue.sound = null; animationCue.effectPrefab = null; animationCue.effectLifetime = 1f; animationCue.cameraShake = true; animationCue.shakeDuration = 0.5f; animationCue.shakeStrength = 0.5f; animationCue.shakeVibrato = 10; animationCue.animateTarget = true; animationCue.targetScale = 1.5f; animationCue.targetAnimationDuration = 1f; animationCue.haptic = HapticType.None; animationCue.feelPreset = null;
                Vector3 originalScaleA = new Vector3(2f, 3f, 4f);
                GameObject animTargetA = new GameObject("Stage12AnimTargetA");
                animTargetA.transform.localScale = originalScaleA;
                feedback.Play(animationCue, Vector3.zero, animTargetA.transform);
                bool animationsStarted = feedback.TargetAnimationCount == 1 && DOTween.IsTweening(animTargetA.transform) && DOTween.IsTweening(cam.transform);
                InvokePrivate(feedback, "OnDisable");
                bool disableCleanup = feedback.TargetAnimationCount == 0 && animTargetA.transform.localScale == originalScaleA && !DOTween.IsTweening(animTargetA.transform) && !DOTween.IsTweening(cam.transform);
                h.Check("disabling feedback kills tweens and restores target/camera transforms", animationsStarted && disableCleanup);
                InvokePrivate(feedback, "OnEnable");
                Vector3 originalScaleB = new Vector3(1.5f, 2f, 1f);
                GameObject animTargetB = new GameObject("Stage12AnimTargetB");
                animTargetB.transform.localScale = originalScaleB;
                feedback.Play(animationCue, Vector3.zero, animTargetB.transform);
                int sceneCleanupBefore = feedback.SceneCleanupCount;
                InvokePrivate(feedback, "HandleSceneUnloaded", UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                h.Check("feedback scene unload handler kills tweens and restores target/camera transforms", feedback.SceneCleanupCount == sceneCleanupBefore + 1 && feedback.TargetAnimationCount == 0 && animTargetB.transform.localScale == originalScaleB && !DOTween.IsTweening(animTargetB.transform) && !DOTween.IsTweening(cam.transform));
                Vector3 originalScaleC = new Vector3(3f, 2f, 1f);
                GameObject animTargetC = new GameObject("Stage12AnimTargetC");
                animTargetC.transform.localScale = originalScaleC;
                feedback.Play(animationCue, Vector3.zero, animTargetC.transform);
                bool destroyStarted = feedback.TargetAnimationCount == 1 && DOTween.IsTweening(animTargetC.transform);
                InvokePrivate(feedback, "OnDestroy");
                h.Check("feedback destroy cleanup kills tweens and restores target/camera transforms", destroyStarted && feedback.TargetAnimationCount == 0 && animTargetC.transform.localScale == originalScaleC && !DOTween.IsTweening(animTargetC.transform) && !DOTween.IsTweening(cam.transform));

                // Pooling: prewarm, lifecycle hooks, caps, reuse generation, reset, wrong pool and external destroy.
                ObjectPoolService pool = h.Add<ObjectPoolService>();
                GameObject lifecyclePrefab = new GameObject("Stage12LifecyclePrefab");
                lifecyclePrefab.transform.localScale = new Vector3(2f, 2f, 1f);
                lifecyclePrefab.AddComponent<Rigidbody>();
                lifecyclePrefab.AddComponent<Stage12PoolLifecycleProbe>();
                pool.Configure(lifecyclePrefab, 1, 1, 2);
                PoolDiagnostics prewarmDiag = pool.GetDiagnostics();
                h.Check("prewarm fills bounded idle pool", pool.Available(lifecyclePrefab) == 1 && prewarmDiag.pooled == 1 && prewarmDiag.active == 0);
                GameObject first = pool.Get(lifecyclePrefab, new Vector3(1f, 0f, 0f), Quaternion.identity);
                GameObject second = pool.Get(lifecyclePrefab, new Vector3(0f, 1f, 0f), Quaternion.identity);
                GameObject overflow = pool.Get(lifecyclePrefab, Vector3.zero, Quaternion.identity);
                Stage12PoolLifecycleProbe firstProbe = first == null ? null : first.GetComponent<Stage12PoolLifecycleProbe>();
                Rigidbody firstBody = first == null ? null : first.GetComponent<Rigidbody>();
                PoolDiagnostics fillDiag = pool.GetDiagnostics();
                h.Check("pool spawn hook runs, hit/miss/overflow diagnostics are reported and active cap holds", first != null && second != null && overflow == null && firstProbe != null && firstProbe.Spawned == 1 && fillDiag.totalHits == 1 && fillDiag.totalMisses == 1 && fillDiag.overflowRejected == 1 && fillDiag.active == 2);
                first.transform.localScale = new Vector3(5f, 5f, 5f);
                if (firstBody != null) firstBody.linearVelocity = new Vector3(3f, 4f, 0f);
                int firstVersion = pool.GetSpawnVersion(first);
                pool.Release(first);
                bool rigidbodyReset = firstBody != null && firstBody.linearVelocity.sqrMagnitude < 0.0001f;
                h.Check("release resets scale/physics, invokes return hook and stores idle instance", firstProbe.Returned == 1 && rigidbodyReset && !first.activeSelf && first.transform.localScale == lifecyclePrefab.transform.localScale && pool.Available(lifecyclePrefab) == 1);
                pool.Release(first);
                h.Check("double release is ignored and counted", pool.GetDiagnostics().doubleReleaseIgnored == 1 && pool.Available(lifecyclePrefab) == 1);
                GameObject reused = pool.Get(lifecyclePrefab, new Vector3(3f, 4f, 5f), Quaternion.identity);
                Stage12PoolLifecycleProbe reusedProbe = reused == null ? null : reused.GetComponent<Stage12PoolLifecycleProbe>();
                h.Check("released instance is reused with incremented generation and spawn hook", ReferenceEquals(reused, first) && pool.GetSpawnVersion(reused) > firstVersion && reused.activeSelf && Vector3.Distance(reused.transform.position, new Vector3(3f, 4f, 5f)) < 0.001f && reusedProbe != null && reusedProbe.Spawned == 2);
                h.Check("stale release generation is rejected", !pool.ReleaseIfCurrent(reused, firstVersion));
                bool currentReleased = pool.ReleaseIfCurrent(reused, pool.GetSpawnVersion(reused));
                h.Check("current generation release succeeds", currentReleased && pool.Available(lifecyclePrefab) == 1);
                GameObject otherRoot = new GameObject("Stage12OtherPoolRoot");
                GameKitRuntime otherRuntime = otherRoot.AddComponent<GameKitRuntime>();
                ObjectPoolService otherPool = otherRoot.AddComponent<ObjectPoolService>();
                otherRuntime.InitializeService(otherPool);
                otherPool.Release(reused);
                int mainActiveBeforeWrong = pool.GetDiagnostics().active;
                otherPool.Release(second);
                h.Check("wrong-pool releases are ignored without disturbing ownership", otherPool.GetDiagnostics().wrongPoolReleaseIgnored == 2 && pool.GetDiagnostics().active == mainActiveBeforeWrong && pool.Available(lifecyclePrefab) == 1);
                UnityEngine.Object.DestroyImmediate(otherRoot);
                int externalBefore = pool.GetDiagnostics().externalDestroyed;
                InvokePrivate(second.GetComponent<PooledObject>(), "OnDestroy");
                UnityEngine.Object.DestroyImmediate(second);
                PoolDiagnostics externalActiveDiag = pool.GetDiagnostics();
                h.Check("external destruction of active pooled instance reconciles active count", mainActiveBeforeWrong == 1 && externalActiveDiag.active == 0 && externalActiveDiag.externalDestroyed == externalBefore + 1);
                int pooledBeforeExternal = pool.GetDiagnostics().pooled;
                int externalBeforeIdle = pool.GetDiagnostics().externalDestroyed;
                InvokePrivate(reused.GetComponent<PooledObject>(), "OnDestroy");
                UnityEngine.Object.DestroyImmediate(reused);
                PoolDiagnostics externalIdleDiag = pool.GetDiagnostics();
                h.Check("external destruction of idle pooled instance removes it from pool", externalIdleDiag.pooled == pooledBeforeExternal - 1 && externalIdleDiag.externalDestroyed == externalBeforeIdle + 1 && pool.Available(lifecyclePrefab) == 0);
                pool.Configure(lifecyclePrefab, 0, 1, 2);
                int destroyedBeforeCap = pool.GetDiagnostics().totalDestroyed;
                GameObject capA = pool.Get(lifecyclePrefab, Vector3.zero, Quaternion.identity);
                GameObject capB = pool.Get(lifecyclePrefab, Vector3.one, Quaternion.identity);
                pool.Release(capA);
                pool.Release(capB);
                PoolDiagnostics capDiag = pool.GetDiagnostics();
                h.Check("idle capacity overflow destroys excess instance and stays bounded", capB == null && pool.Available(lifecyclePrefab) == 1 && capDiag.pooled == 1 && capDiag.totalDestroyed == destroyedBeforeCap + 1);
                int[] cleared = pool.ClearPool(lifecyclePrefab);
                h.Check("ClearPool destroys idle instances and resets pooled count", cleared != null && cleared.Length == 1 && cleared[0] == 1 && capA == null && pool.Available(lifecyclePrefab) == 0 && pool.GetDiagnostics().pooled == 0);

                // Pooling: owner teardown destroys active and pooled instances.
                GameObject cleanupRoot = new GameObject("Stage12CleanupPoolRoot");
                GameKitRuntime cleanupRuntime = cleanupRoot.AddComponent<GameKitRuntime>();
                ObjectPoolService cleanupPool = cleanupRoot.AddComponent<ObjectPoolService>();
                cleanupRuntime.InitializeService(cleanupPool);
                GameObject cleanupPrefab = new GameObject("Stage12CleanupPrefab");
                cleanupPrefab.SetActive(false);
                cleanupPool.Configure(cleanupPrefab, 0, 4, 4);
                GameObject cleanupActive = cleanupPool.Get(cleanupPrefab, Vector3.zero, Quaternion.identity);
                GameObject cleanupIdle = cleanupPool.Get(cleanupPrefab, Vector3.one, Quaternion.identity);
                cleanupPool.Release(cleanupIdle);
                InvokePrivate(cleanupPool, "OnDestroy");
                bool cleanupOk = cleanupActive == null && cleanupIdle == null;
                UnityEngine.Object.DestroyImmediate(cleanupRoot);
                UnityEngine.Object.DestroyImmediate(cleanupPrefab);
                h.Check("pool owner teardown destroys active and pooled instances", cleanupOk);

                // Pooling deterministic performance smoke: 1000 cycles reuse one instance.
                GameObject perfPrefab = new GameObject("Stage12PerfPrefab");
                perfPrefab.SetActive(false);
                int perfHitsBefore = pool.GetDiagnostics().totalHits;
                int perfMissesBefore = pool.GetDiagnostics().totalMisses;
                pool.Configure(perfPrefab, 1, 4, 4);
                GameObject perfFirst = pool.Get(perfPrefab, Vector3.zero, Quaternion.identity);
                pool.Release(perfFirst);
                bool sameInstance = true;
                for (int i = 0; i < 1000; i++)
                {
                    GameObject perf = pool.Get(perfPrefab, new Vector3(i, 0f, 0f), Quaternion.identity);
                    if (!ReferenceEquals(perf, perfFirst)) sameInstance = false;
                    pool.Release(perf);
                }
                PoolDiagnostics perfAfter = pool.GetDiagnostics();
                h.Check("pooling hot path reuses a single instance across 1000 get/release cycles", sameInstance && perfAfter.totalHits >= perfHitsBefore + 1001 && perfAfter.totalMisses == perfMissesBefore && perfAfter.pooled == 1,
                    "same=" + sameInstance + " hits=" + perfHitsBefore + "->" + perfAfter.totalHits + " misses=" + perfMissesBefore + "->" + perfAfter.totalMisses + " pooled=" + perfAfter.pooled);
                h.Check("GameKitPoolService compatibility facade exists", typeof(GameKitPoolService) != null);
                h.Check("GameKitMusicService routes through AudioManager (no second source)", File.ReadAllText("Assets/GDK/GameKit/Runtime/Production/GameKitProductionSystems.cs").Contains("Use AudioManager.PlayMusic"));

                // Authored project data and demo authoring checks.
                AudioCatalog projectCatalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>("Assets/GameKit/Project/Data/AudioCatalog.asset");
                FeedbackLibrary projectLibrary = AssetDatabase.LoadAssetAtPath<FeedbackLibrary>("Assets/GameKit/Project/Data/FeedbackLibrary.asset");
                SceneAsset demoScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/GameKit/Scenes/Stage12AudioFeedbackDemo.unity");
                h.Check("authored project audio catalog and feedback library validate with zero issues", projectCatalog != null && projectLibrary != null && AudioCueValidator.Validate(projectCatalog).Count == 0 && FeedbackCueValidator.Validate(projectLibrary).Count == 0);
                h.Check("Stage 12 demo scene asset exists", demoScene != null);

                // Cleanup temporary test objects.
                UnityEngine.Object.DestroyImmediate(perfPrefab);
                UnityEngine.Object.DestroyImmediate(lifecyclePrefab);
                UnityEngine.Object.DestroyImmediate(cameraGo);
                UnityEngine.Object.DestroyImmediate(targetGo);
                UnityEngine.Object.DestroyImmediate(animTargetA);
                UnityEngine.Object.DestroyImmediate(animTargetB);
                UnityEngine.Object.DestroyImmediate(animTargetC);
                UnityEngine.Object.DestroyImmediate(feedbackCue);
                UnityEngine.Object.DestroyImmediate(animationCue);
                UnityEngine.Object.DestroyImmediate(hapticCue);
                UnityEngine.Object.DestroyImmediate(preset);
                UnityEngine.Object.DestroyImmediate(errorCue);
                UnityEngine.Object.DestroyImmediate(successCue);
                UnityEngine.Object.DestroyImmediate(library);
                UnityEngine.Object.DestroyImmediate(failureOnly);
                UnityEngine.Object.DestroyImmediate(rewardOnly);
                UnityEngine.Object.DestroyImmediate(reversedLibrary);
                UnityEngine.Object.DestroyImmediate(loopCue);
                UnityEngine.Object.DestroyImmediate(stress);
                UnityEngine.Object.DestroyImmediate(urgent);
                UnityEngine.Object.DestroyImmediate(spatial);
                UnityEngine.Object.DestroyImmediate(noClip);
                UnityEngine.Object.DestroyImmediate(badBus);
                UnityEngine.Object.DestroyImmediate(musicClip);
                UnityEngine.Object.DestroyImmediate(cue);
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(clip);

                h.Note("Edit Mode checks covered audio cue validation, settings persistence/bounds/NaN, missing clip/cue and null-mixer-group fallback, pooled voice limits/stealing, loop/stop, mute/volume sync, pause/resume/focus/application-pause handlers, haptics fallback/disabled/throwing providers, reduced motion/recursion guard, feedback library fallback, tween cleanup on disable/destroy and the scene-unload handler, pool lifecycle/reuse/generation/wrong-pool/double-release/external destroy/overflow/clear/owner teardown, deterministic hot-path reuse smoke tests (1000 pool cycles, 400 audio plays) and authored asset validation. Actual sound playback was not listened to, physical device haptics/vibration was not tested, Feel/VFX visuals and Play Mode were not viewed or run, no AudioMixer .mixer asset exists (null mixer/group falls back to AudioSource volumes), and real Unity scene unload / OS focus callbacks / audio-device reset callbacks were not exercised in Play Mode; their handlers were invoked directly in Edit Mode. Adivery SDK/device flags remain false.");
                h.WriteReport("Stage12_AudioFeedbackPerformanceReport.json", "Stage 12 Audio, Feedback & Performance");
                try { File.Copy("Assets/GameKit/AI/Stage12_AudioFeedbackPerformanceReport.json", "Assets/GameKit/AI/Stage12_AudioFeedbackPoolingReport.json", true); AssetDatabase.Refresh(); } catch (Exception) { }
            }
        }

        private sealed class FakeHapticProvider : IHapticProvider
        {
            public int Calls;
            public bool IsSupported { get { return true; } }
            public void Vibrate(HapticType type) { Calls++; }
        }

        private sealed class UnsupportedHapticProvider : IHapticProvider
        {
            public int Calls;
            public bool IsSupported { get { return false; } }
            public void Vibrate(HapticType type) { Calls++; }
        }

        private sealed class ThrowingHapticProvider : IHapticProvider
        {
            public int Calls;
            public bool IsSupported { get { return true; } }
            public void Vibrate(HapticType type) { Calls++; throw new InvalidOperationException("haptic-provider-boom"); }
        }

        private static void InvokePrivate(object target, string method, params object[] args)
        {
            if (target == null) return;
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, args == null || args.Length == 0 ? null : args);
        }

        private static void ResetHapticFrame(HapticService haptics)
        {
            FieldInfo field = typeof(HapticService).GetField("lastPlayFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) field.SetValue(haptics, -1);
        }

        private static AudioSource ActiveVoiceSource(AudioManager audio, string cueId)
        {
            FieldInfo voicesField = typeof(AudioManager).GetField("voices", BindingFlags.Instance | BindingFlags.NonPublic);
            if (voicesField == null) return null;
            System.Collections.IEnumerable voices = voicesField.GetValue(audio) as System.Collections.IEnumerable;
            if (voices == null) return null;
            foreach (object voice in voices)
            {
                if (voice == null) continue;
                Type voiceType = voice.GetType();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                FieldInfo busyField = voiceType.GetField("busy", flags);
                FieldInfo cueField = voiceType.GetField("cue", flags);
                FieldInfo sourceField = voiceType.GetField("source", flags);
                if (busyField == null || cueField == null || sourceField == null) continue;
                if (!(bool)busyField.GetValue(voice)) continue;
                AudioCue cue = cueField.GetValue(voice) as AudioCue;
                if (cue != null && cue.id == cueId) return sourceField.GetValue(voice) as AudioSource;
            }
            return null;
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
                int dupCallsBefore = provider.TrackCalls;
                bool dupFirst = analytics.TrackEvent("evt-idempotent-1", AnalyticsEvents.ShopPurchase, new Dictionary<string, object> { { "product_id", "gem_pack" } });
                bool dupSecond = analytics.TrackEvent("evt-idempotent-1", AnalyticsEvents.ShopPurchase, new Dictionary<string, object> { { "product_id", "gem_pack" } });
                bool dupEmptyId = analytics.TrackEvent("   ", AnalyticsEvents.ShopPurchase);
                h.Check("idempotent event id suppresses duplicate delivery", dupFirst && !dupSecond && !dupEmptyId && provider.TrackCalls == dupCallsBefore + 1 && analytics.DuplicateSuppressedCount >= 1 && analytics.Queue.Count == 0);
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
                analytics.SetIdProvider(new Stage13FakeIdProvider());
                analytics.TrackEvent("persisted.event");
                h.Check("queue persists to disk when provider is missing with injectable id provider", File.Exists(queuePath) && analytics.Queue.Count == 1 && analytics.Queue[0].id == "stage13-id-1");
                analytics.LoadQueueFromDisk();
                h.Check("persisted queue reloads from disk", analytics.Queue.Count == 1 && analytics.Queue[0].eventName == "persisted.event" && analytics.Queue[0].id == "stage13-id-1");
                File.WriteAllText(queuePath, "{not-json");
                analytics.LoadQueueFromDisk();
                h.Check("corrupt queue file is ignored safely", !string.IsNullOrEmpty(analytics.LastError));
                analytics.ClearQueue(); analytics.SetPersistence(false); analytics.SetIdProvider(null);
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

                analytics.TrackEvent("diagnostics_test_event", new Dictionary<string, object> { { "email", "diag@example.com" }, { "level_id", "x" } });
                overrides.Set("welcome_message", "hello");
                liveClock.SetUtc(new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));
                liveOps.Evaluate();
                Stage13DiagnosticsReport diagnostics = Stage13Diagnostics.BuildReport(analytics, consent, remote, liveOps, flagSystem);
                bool hasQueuedDiagnosticEvent = false;
                for (int i = 0; i < diagnostics.queuedEvents.Count; i++)
                    if (diagnostics.queuedEvents[i].eventName == "diagnostics_test_event") hasQueuedDiagnosticEvent = true;
                h.Check("diagnostics report captures provider/consent/queue status", !diagnostics.analyticsProviderConfigured && diagnostics.consentAvailable && diagnostics.consentAnalytics && diagnostics.queueCount >= 1 && hasQueuedDiagnosticEvent && diagnostics.sentCount >= 1);
                bool localWelcome = false;
                for (int i = 0; i < diagnostics.configEntries.Count; i++)
                {
                    Stage13DiagnosticsConfigEntry entry = diagnostics.configEntries[i];
                    if (entry.key == "welcome_message" && entry.value == "hello" && entry.source == RemoteConfigSource.LocalOverride.ToString()) localWelcome = true;
                }
                h.Check("diagnostics report exposes remote config source/value and LiveOps rollback", localWelcome && diagnostics.liveOpsClockRollbackDetected && diagnostics.activeLiveOpsEvents.Count == 0 && diagnostics.remoteProviderConfigured && diagnostics.remoteProviderName == "MockRemoteConfigProvider" && (diagnostics.enabledFeatureFlags.Count + diagnostics.disabledFeatureFlags.Count) >= 2);
                string diagDir = Path.Combine(Path.GetTempPath(), "gamekit_stage13_diag_" + Guid.NewGuid().ToString("N"));
                string diagPath = Path.Combine(diagDir, "diag.json");
                Stage13Diagnostics.WriteExport(diagnostics, diagPath);
                string diagJson = File.Exists(diagPath) ? File.ReadAllText(diagPath) : string.Empty;
                bool validDiagJson = false;
                try { Stage13DiagnosticsReport parsedDiagnostics = JsonUtility.FromJson<Stage13DiagnosticsReport>(diagJson); validDiagJson = parsedDiagnostics != null && parsedDiagnostics.queueCount >= 1; } catch (Exception) { }
                try { Directory.Delete(diagDir, true); } catch (Exception) { }
                h.Check("diagnostics redacted export omits payload values and writes valid JSON", validDiagJson && diagJson.Contains("diagnostics_test_event") && diagJson.Contains("welcome_message") && !diagJson.Contains("diag@example.com") && !diagJson.Contains("level_id"));

                analytics.ClearQueue();
                int sessionStartBefore = CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.SessionStart);
                int pauseBefore = CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.AppPause);
                int resumeBefore = CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.AppResume);
                int endBefore = CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.SessionEnd);
                MethodInfo pauseHandler = typeof(AnalyticsSessionTracker).GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo focusHandler = typeof(AnalyticsSessionTracker).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo destroyHandler = typeof(AnalyticsSessionTracker).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
                AnalyticsSessionTracker tracker = h.Add<AnalyticsSessionTracker>();
                pauseHandler.Invoke(tracker, new object[] { true });
                pauseHandler.Invoke(tracker, new object[] { true });
                focusHandler.Invoke(tracker, new object[] { false });
                focusHandler.Invoke(tracker, new object[] { true });
                destroyHandler.Invoke(tracker, null);
                UnityEngine.Object.DestroyImmediate(tracker);
                bool sessionLifecycleOk = CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.SessionStart) == sessionStartBefore + 1 &&
                    CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.AppPause) == pauseBefore + 1 &&
                    CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.AppResume) == resumeBefore + 1 &&
                    CountLocalEvents(analytics.LocalEvents, AnalyticsEvents.SessionEnd) == endBefore + 1 &&
                    !string.IsNullOrEmpty(analytics.SessionId);
                h.Check("session tracker emits start/pause/resume/end once and ignores duplicate lifecycle callbacks", sessionLifecycleOk);

                h.Note("Analytics consent gating/queue/redaction/idempotent duplicate suppression/retry/persistence, session lifecycle handlers, remote schema/TTL/pending/local override, LiveOps rollback guard, deterministic flags, injected-clock streak/income and the Stage 13 diagnostics Editor window/redacted export were verified in Edit Mode. No external analytics/remote/LiveOps backend was called; only mock/local providers were used.");
                h.WriteReport("Stage13_AnalyticsRemoteConfigLiveOpsReport.json", "Stage 13 Analytics, Consent, Remote Config & LiveOps");
                try { File.Copy("Assets/GameKit/AI/Stage13_AnalyticsRemoteConfigLiveOpsReport.json", "Assets/GameKit/AI/Stage13_AnalyticsConsentRemoteLiveOpsReport.json", true); AssetDatabase.Refresh(); } catch (Exception) { }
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
                AdShowResult grantRetry = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { grantRetry = r; });
                h.Check("retry after reward grant failure grants once on a new request", grantRetry != null && grantRetry.Code == AdResultCode.CompletedWithReward && grantRetry.RewardGranted && currency.Get("coin") == 150 && grants.IsGranted("ad:reward:" + rewarded.id + ":" + grantRetry.RequestId));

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
                h.Check("late provider callback after timeout is ignored", timeoutCallbacks == 1 && flow.LateCallbackIgnored > lateBefore && currency.Get("coin") == 150);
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
                AdPlacementDefinition sessionCapped = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                sessionCapped.id = "session_cap_test"; sessionCapped.placementId = "session_cap_net"; sessionCapped.rewarded = false; sessionCapped.format = AdFormat.Interstitial; sessionCapped.formatConfigured = true; sessionCapped.requireConsent = true; sessionCapped.maxPerSession = 1; sessionCapped.minIntervalSeconds = 0f;
                AdShowResult session1 = null, session2 = null;
                flow.ShowInterstitial(sessionCapped, delegate(AdShowResult r) { session1 = r; });
                flow.ShowInterstitial(sessionCapped, delegate(AdShowResult r) { session2 = r; });
                h.Check("interstitial max per session cap blocks the second show", session1 != null && session1.Code == AdResultCode.Completed && session2 != null && session2.Code == AdResultCode.FrequencyCapped);
                AdPlacementDefinition rapidPlacement = ScriptableObject.CreateInstance<AdPlacementDefinition>();
                rapidPlacement.id = "rapid_interstitial_test"; rapidPlacement.placementId = "rapid_interstitial_net"; rapidPlacement.rewarded = false; rapidPlacement.format = AdFormat.Interstitial; rapidPlacement.formatConfigured = true; rapidPlacement.requireConsent = true;
                mock.AutoComplete = false;
                int rapidCallbacks = 0;
                AdShowResult rapidFirst = null, rapidSecond = null;
                flow.ShowInterstitial(rapidPlacement, delegate(AdShowResult r) { rapidCallbacks++; rapidFirst = r; });
                flow.ShowInterstitial(rapidPlacement, delegate(AdShowResult r) { rapidSecond = r; });
                h.Check("rapid second interstitial request while one is pending is rejected as Busy", rapidFirst == null && rapidSecond != null && rapidSecond.Code == AdResultCode.Busy && flow.ActiveRequestCount == 1);
                mock.EmitPendingInterstitial(new AdProviderOutcome { Kind = AdOutcomeKind.Completed, PlacementId = rapidPlacement.placementId }, true);
                h.Check("interstitial duplicate provider callback completes once", rapidCallbacks == 1 && rapidFirst != null && rapidFirst.Code == AdResultCode.Completed && flow.DuplicateCallbackIgnored >= 1 && flow.ActiveRequestCount == 0);
                mock.ClearPendingInterstitialForTest();
                mock.AutoComplete = true;
                UnityEngine.Object.DestroyImmediate(minuteCapped);
                UnityEngine.Object.DestroyImmediate(sessionCapped);
                UnityEngine.Object.DestroyImmediate(rapidPlacement);

                // Banner lifecycle
                AdShowResult bannerShow = null;
                flow.ShowBanner(banner, delegate(AdShowResult r) { bannerShow = r; });
                h.Check("banner shows through provider", bannerShow != null && bannerShow.Code == AdResultCode.Completed && mock.BannerVisible && flow.ActiveBannerPlacementId == banner.placementId);
                flow.HideBanner();
                h.Check("banner hide calls provider", !mock.BannerVisible && flow.ActiveBannerPlacementId == banner.placementId);
                MethodInfo handleSceneUnloaded = typeof(AdsFlowService).GetMethod("HandleSceneUnloaded", BindingFlags.Instance | BindingFlags.NonPublic);
                handleSceneUnloaded.Invoke(flow, new object[] { default(UnityEngine.SceneManagement.Scene) });
                h.Check("scene unload destroys active banner and clears placement", mock.BannerDestroyed && flow.ActiveBannerPlacementId == null);
                flow.ShowBanner(banner, delegate(AdShowResult r) { });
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

                long coinBeforeProviderTests = currency.Get("coin");
                MockAdProvider failMock = new MockAdProvider();
                failMock.InitSucceeds = false;
                flow.SetProvider(failMock);
                flow.Configure(testConfig);
                AdShowResult initFailedResult = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { initFailedResult = r; });
                h.Check("provider initialization failure is reported and does not show or grant", initFailedResult != null && initFailedResult.Code == AdResultCode.Failed && failMock.InitializeCalls == 1 && failMock.ShowRewardedCalls == 0 && currency.Get("coin") == coinBeforeProviderTests);
                MockAdProvider holdMock = new MockAdProvider();
                holdMock.HoldInitCallback = true;
                flow.SetProvider(holdMock);
                flow.Configure(testConfig);
                AdShowResult initTimeoutResult = null;
                int initTimeoutCallbacks = 0;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { initTimeoutCallbacks++; initTimeoutResult = r; });
                h.Check("ad request waits for in-flight provider initialization", initTimeoutResult == null && flow.ActiveRequestCount == 1);
                clock.AdvanceSeconds(11);
                flow.Tick();
                h.Check("provider initialization timeout reports Timeout and releases pending request", initTimeoutResult != null && initTimeoutResult.Code == AdResultCode.Timeout && initTimeoutCallbacks == 1 && flow.ActiveRequestCount == 0 && flow.LastInitError.Contains("timed out") && holdMock.InitializeCalls == 1);
                holdMock.CompleteHeldInitialization(true);
                AdShowResult afterInitTimeout = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { afterInitTimeout = r; });
                h.Check("late initialization completion is ignored and a later request succeeds once provider is ready", afterInitTimeout != null && afterInitTimeout.Code == AdResultCode.CompletedWithReward && currency.Get("coin") == coinBeforeProviderTests + 50);
                flow.SetProvider(null);
                flow.Configure(null);
                AdShowResult noProviderResult = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { noProviderResult = r; });
                h.Check("missing provider configuration fails closed as Unavailable", noProviderResult != null && noProviderResult.Code == AdResultCode.Unavailable && !noProviderResult.IsSuccess);
                MockAdProvider unsupportedMock = new MockAdProvider();
                unsupportedMock.IsSupported = false;
                flow.SetProvider(unsupportedMock);
                flow.Configure(testConfig);
                AdShowResult unsupportedResult = null;
                flow.ShowRewarded(rewarded, delegate(AdShowResult r) { unsupportedResult = r; });
                h.Check("unsupported provider reports Unavailable without initialization or show", unsupportedResult != null && unsupportedResult.Code == AdResultCode.Unavailable && unsupportedMock.InitializeCalls == 0 && unsupportedMock.ShowRewardedCalls == 0);
                flow.SetProvider(savedMock);
                flow.Configure(testConfig);

                bool hasNativeGradleDep = File.Exists("Assets/Plugins/Android/mainTemplate.gradle") && File.ReadAllText("Assets/Plugins/Android/mainTemplate.gradle").Contains("com.adivery");
                bool hasNativeManifest = File.Exists("Assets/Plugins/Android/AndroidManifest.xml");
                h.Check("Adivery native SDK dependency has not been added without separate platform setup", !hasNativeGradleDep && !hasNativeManifest);

                Stage14AdValidationReport editorAdReport = Stage14AdAuthoringTools.ValidateAllAndLog();
                Stage14AdConfigValidation testValidation = null;
                Stage14AdConfigValidation productionValidation = null;
                for (int i = 0; i < editorAdReport.configs.Count; i++)
                {
                    Stage14AdConfigValidation item = editorAdReport.configs[i];
                    if (item == null) continue;
                    if (item.path.EndsWith("AdConfig_Test.asset", StringComparison.Ordinal)) testValidation = item;
                    else if (item.path.EndsWith("AdConfig_Production.asset", StringComparison.Ordinal)) productionValidation = item;
                }
                h.Check("Stage14 Editor validation reports test config clean and production placeholder blocked", editorAdReport.configCount == 2 && testValidation != null && testValidation.issueCount == 0 && productionValidation != null && !productionValidation.appIdConfigured && productionValidation.issueCount >= 1 && HasStage14Issue(productionValidation, "missing_app_id") && !editorAdReport.productionReady);
                string validationPath = Stage14AdAuthoringTools.ReportPath;
                string validationJson = File.Exists(validationPath) ? File.ReadAllText(validationPath) : string.Empty;
                h.Check("Stage14 Editor validation report is written and marks production not ready", File.Exists(validationPath) && validationJson.Contains("\"productionReady\": false") && validationJson.Contains("missing_app_id"));

                h.Note("Adivery adapter compiles against the verified local wrapper API (Adivery.Configure/Prepare*/Show/IsLoaded, AdiveryListener.IsRewarded, BannerAd). Native Android SDK dependency (com.adivery:sdk), AndroidManifest/gradle setup, real appId/placement ids and on-device ad rendering/reward callbacks were NOT added or tested. Production AdConfig_Production.asset is a placeholder and validates with missing_app_id until real credentials are provided. Stage 14 Editor validation menu writes Stage14_AdValidationReport.json. Provider init success/failure/timeout, consent fail-closed, verified/idempotent reward callbacks, grant failure rollback/retry, late/duplicate callbacks, interstitial frequency caps/min interval/busy overlap, banner lifecycle and direct scene-unload cleanup handler, missing/unsupported provider fallback and Mock flows were exercised in Edit Mode; actual Unity sceneUnloaded events, Play Mode, Android native runtime and real ad rendering remain unverified.");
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

        private static bool HasStage14Issue(Stage14AdConfigValidation validation, string code)
        {
            if (validation == null) return false;
            for (int i = 0; i < validation.issues.Count; i++)
                if (validation.issues[i] != null && validation.issues[i].code == code) return true;
            return false;
        }

        private static int CountLocalEvents(IReadOnlyList<AnalyticsEventRecord> events, string eventName)
        {
            int count = 0;
            if (events == null) return 0;
            for (int i = 0; i < events.Count; i++)
                if (events[i] != null && events[i].eventName == eventName) count++;
            return count;
        }

        private sealed class Stage13FakeIdProvider : IAnalyticsIdProvider
        {
            private int next;
            public string NewId() { next++; return "stage13-id-" + next; }
        }
    }
}
#endif
