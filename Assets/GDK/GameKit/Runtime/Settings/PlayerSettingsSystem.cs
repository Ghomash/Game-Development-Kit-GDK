using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class PlayerSettingsState
    {
        public string language = "fa";
        public float masterVolume = 1f;
        public float musicVolume = 1f;
        public float sfxVolume = 1f;
        public float ambientVolume = 1f;
        public bool masterMuted;
        public bool musicMuted;
        public bool sfxMuted;
        public bool ambientMuted;
        public bool vibration = true;
        public bool hapticsEnabled = true;
        public bool reducedMotion;
        public bool notifications = true;
    }

    public sealed class PlayerSettingsSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "player_settings";
        private PlayerSettingsState state = new PlayerSettingsState();
        public string SaveKey { get { return Key; } }
        public PlayerSettingsState State { get { return state; } }
        public bool IsHapticsEnabled { get { return state.vibration && state.hapticsEnabled; } }
        public bool ReducedMotion { get { return state.reducedMotion; } }
        public event Action Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            Apply();
        }

        public void SetLanguage(string value) { state.language = value; LocalizationManager localization = GetService<LocalizationManager>(); if (localization != null) localization.SetLanguage(value); Notify(); }
        public void SetMasterVolume(float value) { state.masterVolume = Mathf.Clamp01(value); ApplyAudio(); Notify(); }
        public void SetMusicVolume(float value) { state.musicVolume = Mathf.Clamp01(value); ApplyAudio(); Notify(); }
        public void SetSfxVolume(float value) { state.sfxVolume = Mathf.Clamp01(value); ApplyAudio(); Notify(); }
        public void SetAmbientVolume(float value) { state.ambientVolume = Mathf.Clamp01(value); ApplyAudio(); Notify(); }
        public void SetMasterMuted(bool value) { state.masterMuted = value; ApplyAudio(); Notify(); }
        public void SetMusicMuted(bool value) { state.musicMuted = value; ApplyAudio(); Notify(); }
        public void SetSfxMuted(bool value) { state.sfxMuted = value; ApplyAudio(); Notify(); }
        public void SetAmbientMuted(bool value) { state.ambientMuted = value; ApplyAudio(); Notify(); }
        public void SetVibration(bool value) { state.vibration = value; state.hapticsEnabled = value; Notify(); }
        public void SetHaptics(bool value) { state.hapticsEnabled = value; state.vibration = value; Notify(); }
        public void SetReducedMotion(bool value) { state.reducedMotion = value; Notify(); }
        public void SetNotifications(bool value) { state.notifications = value; Notify(); }

        public string CaptureJson() { return JsonUtility.ToJson(state); }

        public void RestoreJson(string json)
        {
            PlayerSettingsState restored = JsonUtility.FromJson<PlayerSettingsState>(json);
            if (restored == null) return;
            if (restored.masterVolume < 0f || restored.masterVolume > 1f) restored.masterVolume = 1f;
            if (restored.musicVolume < 0f || restored.musicVolume > 1f) restored.musicVolume = 1f;
            if (restored.sfxVolume < 0f || restored.sfxVolume > 1f) restored.sfxVolume = 1f;
            if (restored.ambientVolume < 0f || restored.ambientVolume > 1f) restored.ambientVolume = 1f;
            state = restored;
            Apply();
            Notify();
        }

        private void Apply()
        {
            LocalizationManager l = GetService<LocalizationManager>();
            if (l != null) l.SetLanguage(state.language);
            ApplyAudio();
        }

        private void ApplyAudio()
        {
            AudioManager a = GetService<AudioManager>();
            if (a != null) a.ApplySettings(state);
        }

        private void Notify() { if (Changed != null) Changed(); }
    }
}
