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

    /// <summary>
    /// Persisted player settings: volumes/mute, language, haptics/vibration, reduced motion and notifications.
    /// Setters are bounds- and NaN-safe; restore validates JSON and out-of-range volumes without corrupting live state.
    /// </summary>
    public sealed class PlayerSettingsSystem : GameKitServiceBehaviour, IGameKitValidatedSaveParticipant
    {
        public const string Key = "player_settings";
        private PlayerSettingsState state = new PlayerSettingsState();
        public string SaveKey { get { return Key; } }
        public PlayerSettingsState State { get { return state; } }
        public bool IsHapticsEnabled { get { return state.vibration && state.hapticsEnabled; } }
        public bool ReducedMotion { get { return state.reducedMotion; } }
        public int RejectedSaveCount { get; private set; }
        public int SanitizedSaveCount { get; private set; }
        public string LastDiagnostic { get; private set; }
        public event Action Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            Apply();
        }

        public void SetLanguage(string value)
        {
            state.language = string.IsNullOrWhiteSpace(value) ? "fa" : value;
            LocalizationManager localization = GetService<LocalizationManager>();
            if (localization != null) localization.SetLanguage(state.language);
            Notify();
        }
        public void SetMasterVolume(float value) { state.masterVolume = SafeVolume(value, state.masterVolume); ApplyAudio(); Notify(); }
        public void SetMusicVolume(float value) { state.musicVolume = SafeVolume(value, state.musicVolume); ApplyAudio(); Notify(); }
        public void SetSfxVolume(float value) { state.sfxVolume = SafeVolume(value, state.sfxVolume); ApplyAudio(); Notify(); }
        public void SetAmbientVolume(float value) { state.ambientVolume = SafeVolume(value, state.ambientVolume); ApplyAudio(); Notify(); }
        public void SetMasterMuted(bool value) { state.masterMuted = value; ApplyAudio(); Notify(); }
        public void SetMusicMuted(bool value) { state.musicMuted = value; ApplyAudio(); Notify(); }
        public void SetSfxMuted(bool value) { state.sfxMuted = value; ApplyAudio(); Notify(); }
        public void SetAmbientMuted(bool value) { state.ambientMuted = value; ApplyAudio(); Notify(); }
        public void SetVibration(bool value) { state.vibration = value; state.hapticsEnabled = value; Notify(); }
        public void SetHaptics(bool value) { state.hapticsEnabled = value; state.vibration = value; Notify(); }
        public void SetReducedMotion(bool value) { state.reducedMotion = value; Notify(); }
        public void SetNotifications(bool value) { state.notifications = value; Notify(); }

        public string CaptureJson() { return JsonUtility.ToJson(state); }

        public bool ValidateSavedJson(string json, out string error)
        {
            error = null;
            PlayerSettingsState restored = ParseState(json, out error);
            if (restored == null) return false;
            if (!IsValidVolume(restored.masterVolume)) { error = "masterVolume must be between 0 and 1."; return false; }
            if (!IsValidVolume(restored.musicVolume)) { error = "musicVolume must be between 0 and 1."; return false; }
            if (!IsValidVolume(restored.sfxVolume)) { error = "sfxVolume must be between 0 and 1."; return false; }
            if (!IsValidVolume(restored.ambientVolume)) { error = "ambientVolume must be between 0 and 1."; return false; }
            return true;
        }

        public void RestoreJson(string json)
        {
            string error;
            PlayerSettingsState restored = ParseState(json, out error);
            if (restored == null)
            {
                RejectedSaveCount++;
                LastDiagnostic = "PlayerSettings restore ignored: " + (error ?? "invalid save.");
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return;
            }
            bool sanitized = false;
            restored.language = string.IsNullOrWhiteSpace(restored.language) ? "fa" : restored.language;
            sanitized |= SanitizeVolume(ref restored.masterVolume, 1f);
            sanitized |= SanitizeVolume(ref restored.musicVolume, 1f);
            sanitized |= SanitizeVolume(ref restored.sfxVolume, 1f);
            sanitized |= SanitizeVolume(ref restored.ambientVolume, 1f);
            if (sanitized)
            {
                SanitizedSaveCount++;
                LastDiagnostic = "PlayerSettings save contained out-of-range volume values; defaults were used for invalid fields.";
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
            }
            state = restored;
            Apply();
            Notify();
        }

        private static PlayerSettingsState ParseState(string json, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Settings save is empty.";
                return null;
            }
            try
            {
                PlayerSettingsState restored = JsonUtility.FromJson<PlayerSettingsState>(json);
                if (restored == null)
                {
                    error = "Settings save could not be parsed.";
                    return null;
                }
                return restored;
            }
            catch (Exception exception)
            {
                error = "Settings save is malformed: " + exception.Message;
                return null;
            }
        }

        private static bool IsValidVolume(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 1f;
        }

        private static float SafeVolume(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp01(value);
        }

        private static bool SanitizeVolume(ref float value, float fallback)
        {
            if (IsValidVolume(value)) return false;
            value = fallback;
            return true;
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

        private void Notify()
        {
            Action handler = Changed;
            if (handler == null) return;
            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                try { ((Action)listeners[i])(); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] PlayerSettings listener failed: " + exception.Message); }
            }
        }
    }
}
