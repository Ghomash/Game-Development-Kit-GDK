using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Ghomash.GameKit
{
    public sealed class GameKitDebugOverlay : MonoBehaviour
    {
        [SerializeField] private bool enabledInRelease;
        [SerializeField] private KeyCode toggleKey = KeyCode.F1;
        [SerializeField] private string debugCurrencyId = "coin";
        private bool visible;
        private float fps;
        private float fpsTimer;
        private int frameCount;

        private void Update()
        {
            if (TogglePressed()) visible = !visible;
            frameCount++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f) { fps = frameCount / fpsTimer; frameCount = 0; fpsTimer = 0f; }
        }

        private bool TogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(toggleKey);
#endif
        }

        private void OnGUI()
        {
            if (!visible || (!Debug.isDebugBuild && !enabledInRelease)) return;
            GUILayout.BeginArea(new Rect(12f, 12f, 300f, 300f), GUI.skin.window);
            GUILayout.Label("GameKit Debug"); GUILayout.Label("FPS: " + fps.ToString("0")); GUILayout.Label("State: " + GetState());
            if (GUILayout.Button("Add 100 " + debugCurrencyId)) { CurrencySystem currency = GameKitRuntime.Service<CurrencySystem>(); if (currency != null) currency.Add(debugCurrencyId, 100); }
            if (GUILayout.Button("Add Energy")) { EnergySystem energy = GameKitRuntime.Service<EnergySystem>(); if (energy != null) energy.Add(5); }
            if (GUILayout.Button("Save Slot")) { SaveSystem save = GameKitRuntime.Service<SaveSystem>(); if (save != null) save.Save(); }
            if (GUILayout.Button("Load Slot")) { SaveSystem save = GameKitRuntime.Service<SaveSystem>(); if (save != null) save.Load(); }
            if (GUILayout.Button("Reset Time Scale")) Time.timeScale = 1f;
            GUILayout.EndArea();
        }

        private string GetState() { GameStateManager state = GameKitRuntime.Service<GameStateManager>(); return state == null ? "Unknown" : state.Current.ToString(); }
    }
}
