using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Small isolated demo controller for the Stage 12 audio/feedback/pooling scene.
    /// It only routes UI button events to the existing AudioManager, FeedbackManager,
    /// PlayerSettingsSystem and ObjectPoolService; gameplay systems stay outside the demo.
    /// </summary>
    public sealed class Stage12AudioFeedbackDemoController : MonoBehaviour
    {
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private FeedbackManager feedbackManager;
        [SerializeField] private PlayerSettingsSystem settings;
        [SerializeField] private HapticService hapticService;
        [SerializeField] private ObjectPoolService poolService;
        [SerializeField] private Transform feedbackTarget;
        [SerializeField] private Text statusText;
        [SerializeField] private AudioCue ambientCue;
        [SerializeField] private AudioCue loopCue;
        [SerializeField] private AudioClip musicClip;
        [SerializeField] private GameObject pooledPrefab;

        private bool musicOn;
        private bool ambientOn;
        private bool loopOn;
        private bool muted;
        private bool reducedMotion;

        public string LastAction { get; private set; }
        public string LastMessage { get; private set; }
        public bool IsMusicOn { get { return musicOn; } }
        public bool IsAmbientOn { get { return ambientOn; } }
        public bool IsLoopOn { get { return loopOn; } }
        public int BurstSpawned { get; private set; }
        public FeedbackManager Feedback { get { return feedbackManager; } }
        public AudioManager Audio { get { return audioManager; } }
        public PlayerSettingsSystem Settings { get { return settings; } }

        public void Bind(AudioManager audio, FeedbackManager feedback, PlayerSettingsSystem playerSettings,
            HapticService haptics, ObjectPoolService pool, Transform target, Text text)
        {
            audioManager = audio;
            feedbackManager = feedback;
            settings = playerSettings;
            hapticService = haptics;
            poolService = pool;
            feedbackTarget = target;
            statusText = text;
        }

        private void Start()
        {
            ResolveServices();
            Report("ready", "Stage 12 demo ready: trigger feedback, audio categories and pooling.");
        }

        private void ResolveServices()
        {
            if (audioManager == null) audioManager = GameKitRuntime.Service<AudioManager>();
            if (feedbackManager == null) feedbackManager = GameKitRuntime.Service<FeedbackManager>();
            if (settings == null) settings = GameKitRuntime.Service<PlayerSettingsSystem>();
            if (hapticService == null) hapticService = GameKitRuntime.Service<HapticService>();
            if (poolService == null) poolService = GameKitRuntime.Service<ObjectPoolService>();
        }

        public void TriggerClick() { PlayCue("ui_button_click", FeedbackType.Click); }
        public void TriggerSuccess() { PlayCue("success", FeedbackType.Success); }
        public void TriggerFailure() { PlayCue("ui_error", FeedbackType.Failure); }
        public void TriggerReward() { PlayCue("reward", FeedbackType.Reward); }
        public void TriggerWarning() { PlayCue("warning", FeedbackType.Warning); }
        public void TriggerDamage() { PlayCue("damage", FeedbackType.Damage); }

        private void PlayCue(string cueId, FeedbackType fallbackType)
        {
            ResolveServices();
            if (feedbackManager == null)
            {
                Report("failed", "FeedbackManager is missing.");
                return;
            }
            int missingBefore = feedbackManager.MissingCueCount;
            feedbackManager.Play(cueId, Vector3.zero, feedbackTarget);
            if (feedbackManager.MissingCueCount > missingBefore)
            {
                feedbackManager.Play(fallbackType, Vector3.zero);
                Report(cueId, "Cue '" + cueId + "' was missing; standardized fallback '" + fallbackType + "' was used.");
                return;
            }
            Report(cueId, "Feedback '" + cueId + "' triggered (reducedMotion=" + (settings != null && settings.ReducedMotion) + ").");
        }

        public void ToggleMusic()
        {
            ResolveServices();
            if (audioManager == null) { Report("failed", "AudioManager is missing."); return; }
            if (musicClip == null) { Report("failed", "Music clip is not assigned in the demo scene."); return; }
            if (musicOn) { audioManager.StopMusic(0.1f); musicOn = false; Report("music_off", "Music stopped."); }
            else { audioManager.PlayMusic(musicClip, 0.1f); musicOn = true; Report("music_on", "Music started (clip=" + musicClip.name + ")."); }
        }

        public void ToggleAmbient()
        {
            ResolveServices();
            if (audioManager == null) { Report("failed", "AudioManager is missing."); return; }
            if (ambientOn) { audioManager.StopAmbient(0.1f); ambientOn = false; Report("ambient_off", "Ambient stopped."); }
            else if (ambientCue == null) { Report("failed", "Ambient cue is not assigned in the demo scene."); }
            else { audioManager.SetAmbient(ambientCue, 0.1f); ambientOn = true; Report("ambient_on", "Ambient loop started."); }
        }

        public void ToggleLoopSfx()
        {
            ResolveServices();
            if (audioManager == null) { Report("failed", "AudioManager is missing."); return; }
            if (loopOn)
            {
                int stopped = loopCue == null ? 0 : audioManager.StopSfx(loopCue);
                loopOn = false;
                Report("loop_off", "Looping SFX stopped (voices=" + stopped + ").");
            }
            else if (loopCue == null) { Report("failed", "Loop cue is not assigned in the demo scene."); }
            else
            {
                audioManager.PlaySfx(loopCue);
                loopOn = true;
                Report("loop_on", "Looping SFX started through the pooled voice system.");
            }
        }

        public void ToggleMute()
        {
            ResolveServices();
            if (settings == null) { Report("failed", "PlayerSettingsSystem is missing."); return; }
            muted = !settings.State.masterMuted;
            settings.SetMasterMuted(muted);
            Report(muted ? "muted" : "unmuted", "Master mute is now " + muted + ".");
        }

        public void StepMasterVolume()
        {
            ResolveServices();
            if (settings == null || audioManager == null) { Report("failed", "AudioManager/Settings is missing."); return; }
            float next = settings.State.masterVolume >= 0.95f ? 0.25f : Mathf.Min(1f, settings.State.masterVolume + 0.25f);
            settings.SetMasterVolume(next);
            Report("volume", "Master volume=" + audioManager.MasterVolume.ToString("0.00"));
        }

        public void StepSfxVolume()
        {
            ResolveServices();
            if (settings == null || audioManager == null) { Report("failed", "AudioManager/Settings is missing."); return; }
            float next = settings.State.sfxVolume >= 0.95f ? 0.25f : Mathf.Min(1f, settings.State.sfxVolume + 0.25f);
            settings.SetSfxVolume(next);
            Report("volume", "SFX volume=" + audioManager.SfxVolume.ToString("0.00"));
        }

        public void ToggleReducedMotion()
        {
            ResolveServices();
            if (settings == null) { Report("failed", "PlayerSettingsSystem is missing."); return; }
            reducedMotion = !settings.ReducedMotion;
            settings.SetReducedMotion(reducedMotion);
            Report(reducedMotion ? "reduced_motion_on" : "reduced_motion_off", "Reduced motion is now " + reducedMotion + ".");
        }

        public void ToggleHaptics()
        {
            ResolveServices();
            if (settings == null) { Report("failed", "PlayerSettingsSystem is missing."); return; }
            bool enabled = !settings.IsHapticsEnabled;
            settings.SetHaptics(enabled);
            Report(enabled ? "haptics_on" : "haptics_off", "Haptics requested " + enabled + " (platform support is device-dependent).");
        }

        public void PoolBurst()
        {
            ResolveServices();
            BurstSpawned = 0;
            if (poolService == null) { Report("failed", "ObjectPoolService is missing."); return; }
            if (pooledPrefab == null) { Report("failed", "Pooled prefab is not assigned in the demo scene."); return; }
            poolService.Configure(pooledPrefab, 3, 6, 3);
            GameObject first = null;
            GameObject second = null;
            GameObject third = null;
            for (int i = 0; i < 3; i++)
            {
                GameObject instance = poolService.Get(pooledPrefab, new Vector3(i, 0f, 0f), Quaternion.identity);
                if (instance == null) continue;
                BurstSpawned++;
                if (first == null) first = instance;
                else if (second == null) second = instance;
                else third = instance;
            }
            GameObject overflow = poolService.Get(pooledPrefab, Vector3.zero, Quaternion.identity);
            if (first != null) poolService.Release(first);
            if (second != null) poolService.Release(second);
            if (second != null) poolService.Release(second);
            PoolDiagnostics diagnostics = poolService.GetDiagnostics();
            Report("pool", "Burst spawned=" + BurstSpawned + " overflow=" + (overflow == null ? 1 : 0) +
                " active=" + diagnostics.active + " pooled=" + diagnostics.pooled + " hits=" + diagnostics.totalHits +
                " doubleRelease=" + diagnostics.doubleReleaseIgnored + " overflowRejected=" + diagnostics.overflowRejected);
            if (third != null) poolService.Release(third);
        }

        private void Report(string action, string message)
        {
            LastAction = action;
            LastMessage = message;
            if (statusText != null) statusText.text = action + " - " + message;
        }
    }
}
