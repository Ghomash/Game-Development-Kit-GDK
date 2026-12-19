using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum GameState { Boot, MainMenu, Loading, Playing, Paused, Results }

    /// <summary>
    /// Single owner of pause and Time.timeScale policy. Combines explicit user pause, application
    /// background pause and focus loss. Other systems must not write Time.timeScale directly.
    /// </summary>
    public sealed class GameStateManager : GameKitServiceBehaviour
    {
        [SerializeField] private GameState initialState = GameState.Boot;
        [SerializeField] private bool pauseOnFocusLoss = true;
        private bool userPaused;
        private bool applicationPaused;
        private bool focused = true;
        private float resumeTimeScale = 1f;

        public GameState Current { get; private set; }
        public bool IsPaused { get { return userPaused || applicationPaused || (pauseOnFocusLoss && !focused); } }
        public bool IsUserPaused { get { return userPaused; } }
        public bool IsApplicationPaused { get { return applicationPaused; } }
        public bool HasFocus { get { return focused; } }
        public float ResumeTimeScale { get { return resumeTimeScale; } }
        public event Action<GameState, GameState> Changed;
        public event Action<bool> PauseChanged;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            Current = initialState;
            userPaused = initialState == GameState.Paused;
            focused = Application.isFocused || !Application.isPlaying;
            ApplyTimeScale();
        }

        public void SetState(GameState state)
        {
            if (Current == state) return;
            GameState old = Current;
            Current = state;
            userPaused = state == GameState.Paused;
            if (state == GameState.Playing && IsApplicationPaused) applicationPaused = false;
            ApplyTimeScale();
            if (Changed != null) Changed(old, state);
        }

        public void SetPaused(bool paused)
        {
            bool wasPaused = IsPaused;
            if (paused) { userPaused = true; if (Current != GameState.Paused) SetState(GameState.Paused); }
            else
            {
                userPaused = false;
                if (Current == GameState.Paused) { Current = GameState.Playing; if (Changed != null) Changed(GameState.Paused, GameState.Playing); }
                ApplyTimeScale();
            }
            bool nowPaused = IsPaused;
            if (wasPaused != nowPaused && PauseChanged != null) PauseChanged(nowPaused);
        }

        public void SetApplicationPaused(bool paused)
        {
            bool wasPaused = IsPaused;
            applicationPaused = paused;
            ApplyTimeScale();
            bool nowPaused = IsPaused;
            if (wasPaused != nowPaused && PauseChanged != null) PauseChanged(nowPaused);
        }

        public void SetFocus(bool hasFocus)
        {
            bool wasPaused = IsPaused;
            focused = hasFocus;
            ApplyTimeScale();
            bool nowPaused = IsPaused;
            if (wasPaused != nowPaused && PauseChanged != null) PauseChanged(nowPaused);
        }

        public void SetPauseOnFocusLoss(bool value)
        {
            bool wasPaused = IsPaused;
            pauseOnFocusLoss = value;
            focused = Application.isFocused || Application.isPlaying == false;
            ApplyTimeScale();
            bool nowPaused = IsPaused;
            if (wasPaused != nowPaused && PauseChanged != null) PauseChanged(nowPaused);
        }

        private void OnApplicationPause(bool paused) { SetApplicationPaused(paused); }
        private void OnApplicationFocus(bool hasFocus) { SetFocus(hasFocus); }

        private void ApplyTimeScale()
        {
            if (IsPaused)
            {
                if (Time.timeScale > 0f) resumeTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                float restore = resumeTimeScale > 0f ? resumeTimeScale : 1f;
                Time.timeScale = restore;
                resumeTimeScale = 1f;
            }
        }

        private void OnDestroy()
        {
            if (IsInitialized && Time.timeScale == 0f) Time.timeScale = 1f;
        }
    }
}
