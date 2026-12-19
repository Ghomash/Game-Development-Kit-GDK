using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Small isolated demo flow controller for the Stage 11 UI/scene demo scene:
    /// boot/menu -> popup/modal -> Back -> asynchronous loading with cancel.
    /// Gameplay logic remains outside UI presentation; this only routes demo button events.
    /// </summary>
    public sealed class Stage11UIFlowDemoController : MonoBehaviour
    {
        [SerializeField] private UIFlowManager flow;
        [SerializeField] private GameSceneManager scenes;
        [SerializeField] private Text statusText;

        public string CurrentStep { get; private set; }
        public string LastMessage { get; private set; }
        public UIFlowManager Flow { get { return flow; } }
        public GameSceneManager Scenes { get { return scenes; } }

        private void Start()
        {
            if (flow == null) flow = GameKitRuntime.Service<UIFlowManager>();
            if (scenes == null) scenes = GameKitRuntime.Service<GameSceneManager>();
            if (flow != null && !flow.IsOpen("stage11.home")) flow.Show("stage11.home");
            SetStep("menu", "Boot complete: menu screen open.");
        }

        private void OnDestroy()
        {
        }

        public void Bind(UIFlowManager flowManager, GameSceneManager sceneManager, Text text)
        {
            flow = flowManager;
            scenes = sceneManager;
            statusText = text;
        }

        public void ShowMenu()
        {
            if (flow == null) flow = GameKitRuntime.Service<UIFlowManager>();
            if (flow == null) { SetStep("failed", "UIFlowManager is missing."); return; }
            UIScreen screen = flow.Show("stage11.home");
            SetStep(screen == null ? "failed" : "menu", screen == null ? flow.LastDiagnostic : "Menu screen open.");
        }

        public void OpenPopup()
        {
            if (flow == null) flow = GameKitRuntime.Service<UIFlowManager>();
            if (flow == null) { SetStep("failed", "UIFlowManager is missing."); return; }
            UIScreen screen = flow.Show("stage11.popup");
            SetStep(screen == null ? "failed" : "popup", screen == null ? flow.LastDiagnostic : "Popup opened above the menu.");
        }

        public void OpenModal()
        {
            if (flow == null) flow = GameKitRuntime.Service<UIFlowManager>();
            if (flow == null) { SetStep("failed", "UIFlowManager is missing."); return; }
            UIScreen screen = flow.Show("stage11.modal");
            SetStep(screen == null ? "failed" : "modal", screen == null ? flow.LastDiagnostic : "Modal opened with input blocking and focus capture.");
        }

        public void Back()
        {
            if (flow == null) flow = GameKitRuntime.Service<UIFlowManager>();
            if (flow == null) { SetStep("failed", "UIFlowManager is missing."); return; }
            bool handled = flow.Back();
            SetStep(handled ? "menu" : CurrentStep, handled ? "Back closed the top screen." : "Back was not handled (root or non-closable screen).");
        }

        public void LoadGameplay()
        {
            if (scenes == null) scenes = GameKitRuntime.Service<GameSceneManager>();
            if (scenes == null) { SetStep("failed", "GameSceneManager is missing."); return; }
            bool started = scenes.RequestLoad("gamekitdemo", OnLoadCompleted);
            SetStep(started ? "loading" : "failed", started ? "Loading gameplay scene asynchronously..." : (scenes.LastResult == null ? "Load was not started." : scenes.LastResult.error));
        }

        public void CancelLoading()
        {
            if (scenes == null) scenes = GameKitRuntime.Service<GameSceneManager>();
            if (scenes == null) { SetStep("failed", "GameSceneManager is missing."); return; }
            scenes.CancelLoad();
            SetStep("menu", "Load cancellation requested.");
        }

        private void OnLoadCompleted(SceneLoadResult result)
        {
            if (result == null) { SetStep("failed", "Load completed without a result."); return; }
            if (result.Success) SetStep("gameplay", "Scene load completed: " + result.sceneId);
            else SetStep("failed", result.status + ": " + result.error);
        }

        private void SetStep(string step, string message)
        {
            CurrentStep = step;
            LastMessage = message;
            if (statusText != null) statusText.text = step + " - " + message;
        }
    }
}
