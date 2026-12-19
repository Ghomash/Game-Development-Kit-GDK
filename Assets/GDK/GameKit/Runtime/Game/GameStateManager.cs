using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum GameState { Boot, MainMenu, Loading, Playing, Paused, Results }

    /// <summary>
    /// Single owner of pause and Time.timeScale policy. Combines explicit user pause, application
    /// background pause and focus loss. Other systems must not write Time.timeScale directly.
    /// Unscaled UI/loading transitions continue while paused.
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
            SyncAudio();
        }

        private void FinishMutation(bool wasPaused, bool notifyStateChanged, GameState oldState)
        {
            ApplyTimeScale();
            SyncAudio();
            if (notifyStateChanged && oldState != Current && Changed != null)
            {
                try { Changed(oldState, Current); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] GameStateManager Changed handler failed: " + exception.Message); }
            }
            bool nowPaused = IsPaused;
            if (wasPaused != nowPaused && PauseChanged != null)
            {
                try { PauseChanged(nowPaused); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] GameStateManager PauseChanged handler failed: " + exception.Message); }
            }
        }

        public void SetState(GameState state)
        {
            if (Current == state) return;
            bool wasPaused = IsPaused;
            GameState old = Current;
            Current = state;
            userPaused = state == GameState.Paused;
            FinishMutation(wasPaused, true, old);
        }

        public void SetPaused(bool paused)
        {
            if (paused == userPaused && (paused || Current != GameState.Paused))
            {
                // Repeated same request is a no-op; still keep time-scale/audio consistent.
                FinishMutation(IsPaused, false, Current);
                return;
            }
            bool wasPaused = IsPaused;
            GameState old = Current;
            if (paused)
            {
                userPaused = true;
                if (Current != GameState.Paused) Current = GameState.Paused;
            }
            else
            {
                userPaused = false;
                if (Current == GameState.Paused) Current = GameState.Playing;
            }
            FinishMutation(wasPaused, old != Current, old);
        }

        public void SetApplicationPaused(bool paused)
        {
            if (applicationPaused == paused) return;
            bool wasPaused = IsPaused;
            applicationPaused = paused;
            FinishMutation(wasPaused, false, Current);
        }

        public void SetFocus(bool hasFocus)
        {
            if (focused == hasFocus) return;
            bool wasPaused = IsPaused;
            focused = hasFocus;
            FinishMutation(wasPaused, false, Current);
        }

        public void SetPauseOnFocusLoss(bool value)
        {
            bool wasPaused = IsPaused;
            pauseOnFocusLoss = value;
            focused = Application.isFocused || !Application.isPlaying;
            FinishMutation(wasPaused, false, Current);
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

        private void SyncAudio()
        {
            AudioManager audio = GetService<AudioManager>();
            if (audio != null) audio.SetManagerPaused(IsPaused);
        }

        private void OnDestroy()
        {
            bool wasPaused = IsPaused;
            if (IsInitialized && Time.timeScale == 0f) Time.timeScale = 1f;
            AudioManager audio = Runtime == null ? null : Runtime.Get<AudioManager>();
            if (audio != null && wasPaused) audio.SetManagerPaused(false);
        }
    }
}
