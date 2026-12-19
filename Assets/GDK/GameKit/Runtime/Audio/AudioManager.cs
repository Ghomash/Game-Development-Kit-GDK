using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using DG.Tweening;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Pooled audio service with separate music/ambient/voice categories, per-cue cooldown and duplicate
    /// suppression, priority voice stealing, optional AudioMixer parameters and unscaled fades.
    /// Audio sources are created once and reused; missing clips, bad mixer groups and playback failures
    /// are reported through counters instead of throwing into gameplay.
    /// </summary>
    public sealed class AudioManager : GameKitServiceBehaviour
    {
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioCatalog catalog;
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private string masterMixerParameter = "MasterVolume";
        [SerializeField] private string musicMixerParameter = "MusicVolume";
        [SerializeField] private string sfxMixerParameter = "SfxVolume";
        [SerializeField] private string ambientMixerParameter = "AmbientVolume";
        [SerializeField] private bool pauseAudioInBackground = true;
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float ambientVolume = 1f;
        [SerializeField] private int maxVoices = 16;
        [SerializeField] private int maxSpatialVoices = 8;

        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>(StringComparer.Ordinal);
        private AudioSource[] musicPool;
        private int activeMusicIndex;
        private int musicFadeVersion;
        private int ambientFadeVersion;
        private bool masterMuted;
        private bool musicMuted;
        private bool sfxMuted;
        private bool ambientMuted;
        private bool pausedByBackground;
        private bool pausedByManager;
        private bool destroyed;

        private sealed class Voice
        {
            public AudioSource source;
            public AudioCue cue;
            public float baseVolume = 1f;
            public float startedAt;
            public float endsAt;
            public bool spatial;
            public bool busy;
            public bool loop;
        }

        public float MasterVolume { get { return masterVolume; } }
        public float MusicVolume { get { return musicVolume; } }
        public float SfxVolume { get { return sfxVolume; } }
        public float AmbientVolume { get { return ambientVolume; } }
        public bool IsManagerPaused { get { return pausedByManager; } }
        public bool IsBackgroundPaused { get { return pausedByBackground; } }
        public bool IsMasterMuted { get { return masterMuted; } }
        public bool IsMusicMuted { get { return musicMuted; } }
        public bool IsSfxMuted { get { return sfxMuted; } }
        public bool IsAmbientMuted { get { return ambientMuted; } }
        public int ActiveVoiceCount { get { int count = 0; for (int i = 0; i < voices.Count; i++) if (voices[i].busy) count++; return count; } }
        public int CreatedSourceCount { get; private set; }
        public int VoiceCapacity { get { return voices.Count; } }
        public int SuppressedSfxCount { get; private set; }
        public int MissingClipCount { get; private set; }
        public int MissingCueCount { get; private set; }
        public int PlaybackErrorCount { get; private set; }
        public int InvalidMixerGroupCount { get; private set; }
        public int InvalidMixerParameterCount { get; private set; }
        public int UnsupportedBusCount { get; private set; }
        public int TotalPlayedSfxCount { get; private set; }
        public int AudioDeviceResetCount { get; private set; }
        public string LastDiagnostic { get; private set; }
        public IReadOnlyList<AudioCue> CatalogCues { get { return catalog == null || catalog.cues == null ? (IReadOnlyList<AudioCue>)new List<AudioCue>() : catalog.cues; } }
        public event Action<AudioCue> SfxPlayed;
        public event Action<AudioClip> MusicStarted;
        public event Action<float> MusicVolumeChanged;
        public event Action<AudioCue> AmbientStarted;
        public event Action<string> SfxSuppressed;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            destroyed = false;
            EnsureSources();
            EnsureVoicePools();
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            if (settings != null) ApplySettings(settings.State);
            else { ApplyMixerVolumes(); ApplyVolumesToSources(); }
            GameStateManager state = GetService<GameStateManager>();
            if (state != null) SetManagerPaused(state.IsPaused);
        }

        private void OnDisable()
        {
            KillTweens();
            StopAllSfxInternal();
        }

        private void OnDestroy()
        {
            destroyed = true;
            KillTweens();
            StopAllSfxInternal();
            musicPool = null;
            lastPlayed.Clear();
            voices.Clear();
            if (pausedByBackground || pausedByManager)
            {
                pausedByBackground = false;
                pausedByManager = false;
                SetListenerPaused(false);
            }
            else
            {
                pausedByBackground = false;
                pausedByManager = false;
            }
        }

        private void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            if (!deviceWasChanged || destroyed) return;
            AudioDeviceResetCount++;
            StopAllSfxInternal();
            LastDiagnostic = "Audio device configuration changed; active voices were reset.";
        }

        private static void SetListenerPaused(bool paused)
        {
            try { AudioListener.pause = paused; }
            catch (Exception exception) { Debug.LogWarning("[GameKit] AudioListener.pause failed: " + exception.Message); }
        }

        private void KillTweens()
        {
            musicFadeVersion++;
            ambientFadeVersion++;
            if (musicSource != null) musicSource.DOKill();
            if (sfxSource != null) sfxSource.DOKill();
            if (ambientSource != null) ambientSource.DOKill();
            if (musicPool != null)
                for (int i = 0; i < musicPool.Length; i++) if (musicPool[i] != null) musicPool[i].DOKill();
            for (int i = 0; i < voices.Count; i++) if (voices[i].source != null) voices[i].source.DOKill();
        }

        private void OnApplicationPause(bool paused)
        {
            pausedByBackground = pauseAudioInBackground && paused;
            SetListenerPaused(pausedByBackground || pausedByManager);
        }

        public void SetManagerPaused(bool paused)
        {
            if (destroyed) return;
            pausedByManager = paused;
            SetListenerPaused(pausedByBackground || pausedByManager);
        }

        private void EnsureSources()
        {
            if (musicSource == null) musicSource = CreateSource("MusicSource");
            if (sfxSource == null) sfxSource = CreateSource("SfxSource");
            if (ambientSource == null) ambientSource = CreateSource("AmbientSource");
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            sfxSource.playOnAwake = false;
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;
        }

        private void EnsureVoicePools()
        {
            if (voices.Count > 0) return;
            int count = Mathf.Max(1, maxVoices);
            for (int i = 0; i < count; i++)
            {
                AudioSource source = CreateSource("SfxVoice_" + i);
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                voices.Add(new Voice { source = source, spatial = false });
            }
            int spatialCount = Mathf.Max(1, maxSpatialVoices);
            for (int i = 0; i < spatialCount; i++)
            {
                AudioSource source = CreateSource("SpatialVoice_" + i);
                source.playOnAwake = false;
                source.spatialBlend = 0.8f;
                voices.Add(new Voice { source = source, spatial = true });
            }
        }

        private AudioSource CreateSource(string sourceName)
        {
            GameObject go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            CreatedSourceCount++;
            return source;
        }

        // ---- Settings -------------------------------------------------------------------------

        public void ApplySettings(PlayerSettingsState settings)
        {
            if (settings == null || destroyed) return;
            float previousMusicVolume = musicVolume;
            masterVolume = SanitizeVolume(settings.masterVolume);
            musicVolume = SanitizeVolume(settings.musicVolume);
            sfxVolume = SanitizeVolume(settings.sfxVolume);
            ambientVolume = SanitizeVolume(settings.ambientVolume);
            masterMuted = settings.masterMuted;
            musicMuted = settings.musicMuted;
            sfxMuted = settings.sfxMuted;
            ambientMuted = settings.ambientMuted;
            ApplyMixerVolumes();
            ApplyVolumesToSources();
            if (!Mathf.Approximately(previousMusicVolume, musicVolume)) RaiseEvent(MusicVolumeChanged, musicVolume);
        }

        private static float SanitizeVolume(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 1f;
            return Mathf.Clamp01(value);
        }

        private void ApplyMixerVolumes()
        {
            if (mixer == null) return;
            bool ok = true;
            ok &= SetMixer(masterMixerParameter, masterMuted ? -80f : LineToDb(masterVolume));
            ok &= SetMixer(musicMixerParameter, musicMuted ? -80f : LineToDb(musicVolume));
            ok &= SetMixer(sfxMixerParameter, sfxMuted ? -80f : LineToDb(sfxVolume));
            ok &= SetMixer(ambientMixerParameter, ambientMuted ? -80f : LineToDb(ambientVolume));
            if (!ok) LastDiagnostic = "AudioMixer parameter was not found or could not be applied.";
        }

        private bool SetMixer(string parameter, float db)
        {
            if (string.IsNullOrEmpty(parameter)) return true;
            try
            {
                if (!mixer.SetFloat(parameter, db))
                {
                    InvalidMixerParameterCount++;
                    LastDiagnostic = "AudioMixer parameter not found: " + parameter;
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                InvalidMixerParameterCount++;
                LastDiagnostic = "AudioMixer failed for '" + parameter + "': " + exception.Message;
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return false;
            }
        }

        private static float LineToDb(float linear)
        {
            return linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
        }

        private void ApplyVolumesToSources()
        {
            bool sfxMute = masterMuted || sfxMuted;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (voice.source == null) continue;
                voice.source.mute = sfxMute;
                if (voice.busy) voice.source.volume = sfxMute ? 0f : Mathf.Clamp01(voice.baseVolume * sfxVolume * masterVolume);
            }
            if (sfxSource != null) sfxSource.mute = sfxMute;
            bool musicMute = masterMuted || musicMuted;
            if (musicPool != null)
            {
                for (int i = 0; i < musicPool.Length; i++)
                {
                    AudioSource source = musicPool[i];
                    if (source == null) continue;
                    source.mute = musicMute;
                    bool isActiveMusic = musicPool != null && i == Mathf.Clamp(activeMusicIndex, 0, musicPool.Length - 1);
                    if (isActiveMusic || source.isPlaying)
                        source.volume = musicMute ? 0f : musicVolume * masterVolume;
                }
            }
            else if (musicSource != null)
            {
                musicSource.mute = musicMute;
                musicSource.volume = musicMute ? 0f : musicVolume * masterVolume;
            }
            if (ambientSource != null)
            {
                bool ambientMute = masterMuted || ambientMuted;
                ambientSource.mute = ambientMute;
                ambientSource.volume = ambientMute ? 0f : ambientVolume * masterVolume;
            }
        }

        // ---- Music ----------------------------------------------------------------------------

        private AudioSource[] EnsureMusicPool()
        {
            if (musicSource == null) musicSource = CreateSource("MusicSource");
            musicSource.loop = true;
            if (musicPool != null && musicPool.Length == 2 && musicPool[0] == musicSource && musicPool[1] != null) return musicPool;
            AudioSource second = CreateSource("MusicSourceB");
            second.loop = true;
            musicPool = new[] { musicSource, second };
            activeMusicIndex = 0;
            return musicPool;
        }

        public void PlayMusic(AudioClip clip, float fadeDuration = 0.25f)
        {
            if (destroyed) return;
            if (clip == null)
            {
                MissingClipCount++;
                LastDiagnostic = "PlayMusic was called without a clip.";
                return;
            }
            AudioSource[] pool = EnsureMusicPool();
            AudioSource from = pool[activeMusicIndex];
            AudioSource to = pool[1 - activeMusicIndex];
            activeMusicIndex = 1 - activeMusicIndex;
            musicFadeVersion++;
            int token = musicFadeVersion;
            if (from != null) from.DOKill();
            if (to != null) to.DOKill();
            if (to == null) return;
            try
            {
                to.clip = clip;
                to.loop = true;
                to.volume = 0f;
                to.mute = masterMuted || musicMuted;
                if (Application.isPlaying) to.Play();
            }
            catch (Exception exception)
            {
                PlaybackErrorCount++;
                LastDiagnostic = "PlayMusic failed: " + exception.Message;
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return;
            }
            float target = musicMuted ? 0f : musicVolume * masterVolume;
            if (fadeDuration <= 0f || !Application.isPlaying)
            {
                if (from != null) { from.DOKill(); try { from.Stop(); from.volume = 0f; } catch (Exception) { } }
                to.volume = target;
                RaiseEvent(MusicStarted, clip);
                return;
            }
            if (from != null)
            {
                AudioSource fadeOutSource = from;
                DOTween.To(delegate { return fadeOutSource != null ? fadeOutSource.volume : 0f; }, delegate(float value) { if (fadeOutSource != null) fadeOutSource.volume = value; }, 0f, fadeDuration).SetUpdate(true)
                    .OnComplete(delegate
                    {
                        if (!destroyed && token == musicFadeVersion && fadeOutSource != null)
                        {
                            try { fadeOutSource.Stop(); } catch (Exception) { }
                        }
                    });
            }
            DOTween.To(delegate { return to != null ? to.volume : 0f; }, delegate(float value) { if (to != null) to.volume = value; }, target, fadeDuration).SetUpdate(true)
                .OnComplete(delegate { if (!destroyed && token == musicFadeVersion) RaiseEvent(MusicStarted, clip); });
        }

        public void StopMusic(float fadeDuration = 0.25f)
        {
            if (destroyed) return;
            AudioSource[] pool = EnsureMusicPool();
            musicFadeVersion++;
            int token = musicFadeVersion;
            for (int i = 0; i < pool.Length; i++)
            {
                AudioSource source = pool[i];
                if (source == null) continue;
                source.DOKill();
                if (!source.isPlaying && !Application.isPlaying) { source.volume = 0f; continue; }
                if (!source.isPlaying) continue;
                AudioSource captured = source;
                if (fadeDuration <= 0f)
                {
                    try { captured.Stop(); } catch (Exception) { }
                    captured.volume = 0f;
                    continue;
                }
                DOTween.To(delegate { return captured != null ? captured.volume : 0f; }, delegate(float value) { if (captured != null) captured.volume = value; }, 0f, fadeDuration).SetUpdate(true)
                    .OnComplete(delegate
                    {
                        if (destroyed || token != musicFadeVersion || captured == null) return;
                        try { captured.Stop(); } catch (Exception) { }
                    });
            }
        }

        // ---- Ambient --------------------------------------------------------------------------

        public void SetAmbient(AudioCue cue, float fadeDuration = 0.4f)
        {
            if (destroyed) return;
            if (ambientSource == null) ambientSource = CreateSource("AmbientSource");
            ambientSource.DOKill();
            ambientFadeVersion++;
            int token = ambientFadeVersion;
            float target = ambientMuted ? 0f : ambientVolume * masterVolume;
            if (cue == null || cue.clip == null)
            {
                if (cue != null && cue.clip == null)
                {
                    MissingClipCount++;
                    LastDiagnostic = "Ambient cue '" + cue.id + "' has no clip.";
                }
                if (fadeDuration <= 0f || !Application.isPlaying)
                {
                    if (ambientSource != null) { try { ambientSource.Stop(); } catch (Exception) { } ambientSource.volume = 0f; }
                    return;
                }
                AudioSource fadeSource = ambientSource;
                DOTween.To(delegate { return fadeSource != null ? fadeSource.volume : 0f; }, delegate(float value) { if (fadeSource != null) fadeSource.volume = value; }, 0f, Mathf.Max(0f, fadeDuration)).SetUpdate(true)
                    .OnComplete(delegate { if (!destroyed && token == ambientFadeVersion && fadeSource != null) { try { fadeSource.Stop(); } catch (Exception) { } } });
                return;
            }
            try
            {
                ambientSource.clip = cue.clip;
                ambientSource.loop = true;
                ambientSource.mute = masterMuted || ambientMuted;
                ambientSource.volume = (fadeDuration <= 0f || !Application.isPlaying) ? target : 0f;
                if (Application.isPlaying) ambientSource.Play();
            }
            catch (Exception exception)
            {
                PlaybackErrorCount++;
                LastDiagnostic = "SetAmbient failed: " + exception.Message;
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return;
            }
            if (fadeDuration > 0f && Application.isPlaying)
            {
                AudioSource fadeSource = ambientSource;
                DOTween.To(delegate { return fadeSource != null ? fadeSource.volume : 0f; }, delegate(float value) { if (fadeSource != null) fadeSource.volume = value; }, target, fadeDuration).SetUpdate(true);
            }
            RaiseEvent(AmbientStarted, cue);
        }

        public void StopAmbient(float fadeDuration = 0.3f) { SetAmbient(null, fadeDuration); }

        public void SetCatalog(AudioCatalog value) { catalog = value; }
        public void RegisterCue(AudioCue cue)
        {
            if (cue == null) return;
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<AudioCatalog>(); }
            if (catalog.cues == null) catalog.cues = new List<AudioCue>();
            if (!catalog.cues.Contains(cue)) catalog.cues.Add(cue);
        }

        public void PlaySfx(string cueId)
        {
            if (catalog == null)
            {
                MissingCueCount++;
                LastDiagnostic = "PlaySfx('" + cueId + "') has no AudioCatalog.";
                return;
            }
            AudioCue cue = catalog.Find(cueId);
            if (cue == null)
            {
                MissingCueCount++;
                LastDiagnostic = "Audio cue was not found: " + cueId;
                return;
            }
            PlaySfx(cue);
        }

        public void PlaySfxAt(string cueId, Vector3 position)
        {
            if (catalog == null)
            {
                MissingCueCount++;
                LastDiagnostic = "PlaySfxAt('" + cueId + "') has no AudioCatalog.";
                return;
            }
            AudioCue cue = catalog.Find(cueId);
            if (cue == null)
            {
                MissingCueCount++;
                LastDiagnostic = "Audio cue was not found: " + cueId;
                return;
            }
            PlaySfxAt(cue, position);
        }

        public void PlaySfx(AudioCue cue)
        {
            if (cue == null)
            {
                MissingCueCount++;
                LastDiagnostic = "PlaySfx was called without a cue.";
                return;
            }
            if (cue.clip == null)
            {
                MissingClipCount++;
                LastDiagnostic = "Audio cue '" + cue.id + "' has no clip.";
                return;
            }
            PlayOnVoice(cue, null);
        }

        public void PlaySfxAt(AudioCue cue, Vector3 position)
        {
            if (cue == null)
            {
                MissingCueCount++;
                LastDiagnostic = "PlaySfxAt was called without a cue.";
                return;
            }
            if (cue.clip == null)
            {
                MissingClipCount++;
                LastDiagnostic = "Audio cue '" + cue.id + "' has no clip.";
                return;
            }
            PlayOnVoice(cue, position);
        }

        private void PlayOnVoice(AudioCue cue, Vector3? position)
        {
            if (destroyed) return;
            if (masterMuted || sfxMuted)
            {
                SuppressedSfxCount++;
                Suppress(string.IsNullOrEmpty(cue.id) ? cue.clip.name : cue.id, "muted");
                return;
            }
            string bus = string.IsNullOrEmpty(cue.bus) ? "sfx" : cue.bus.Trim().ToLowerInvariant();
            if (bus == "ambient" || bus == "music" || bus == "master")
            {
                SuppressedSfxCount++;
                Suppress(string.IsNullOrEmpty(cue.id) ? cue.clip.name : cue.id, "bus");
                return;
            }
            if (bus != "sfx" && bus != "ui" && bus != "voice")
            {
                UnsupportedBusCount++;
                SuppressedSfxCount++;
                LastDiagnostic = "Audio cue '" + cue.id + "' uses unsupported bus '" + cue.bus + "'.";
                Suppress(string.IsNullOrEmpty(cue.id) ? cue.clip.name : cue.id, "unknown-bus");
                return;
            }
            EnsureVoicePools();
            string key = string.IsNullOrEmpty(cue.id) ? cue.clip.name : cue.id;
            float now = Time.unscaledTime;
            float previous;
            if (lastPlayed.TryGetValue(key, out previous))
            {
                if (cue.cooldownSeconds > 0f && now - previous < cue.cooldownSeconds)
                {
                    Suppress(key, "cooldown");
                    return;
                }
                if (cue.suppressDuplicates && now - previous < 0.04f)
                {
                    Suppress(key, "duplicate");
                    return;
                }
            }
            bool wantsSpatial = position.HasValue && cue.spatialBlend > 0.01f;
            Voice voice = FindVoice(wantsSpatial, cue.priority);
            if (voice == null) { Suppress(key, "voice-limit"); return; }
            AudioSource source = voice.source;
            if (source == null) { Suppress(key, "voice-limit"); return; }
            if (position.HasValue) source.transform.position = position.Value;
            source.spatialBlend = wantsSpatial ? Mathf.Max(0.01f, cue.spatialBlend) : 0f;
            source.priority = cue.priority;
            source.outputAudioMixerGroup = ResolveOutputGroup(cue.outputGroup);
            bool mute = masterMuted || sfxMuted;
            source.mute = mute;
            float pitch = UnityEngine.Random.Range(Mathf.Min(cue.minPitch, cue.maxPitch), Mathf.Max(cue.minPitch, cue.maxPitch));
            if (Mathf.Approximately(cue.minPitch, 1f) && Mathf.Approximately(cue.maxPitch, 1f)) pitch = cue.pitch;
            if (pitch <= 0f) pitch = 1f;
            float volume = UnityEngine.Random.Range(Mathf.Min(cue.minVolume, cue.maxVolume), Mathf.Max(cue.minVolume, cue.maxVolume));
            if (Mathf.Approximately(cue.minVolume, 1f) && Mathf.Approximately(cue.maxVolume, 1f)) volume = cue.volume;
            float baseVolume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.volume = mute ? 0f : Mathf.Clamp01(baseVolume * sfxVolume * masterVolume);
            source.clip = cue.clip;
            source.loop = cue.loop;
            if (Application.isPlaying)
            {
                try { source.Play(); }
                catch (Exception exception)
                {
                    PlaybackErrorCount++;
                    LastDiagnostic = "PlaySfx failed for '" + key + "': " + exception.Message;
                    Debug.LogWarning("[GameKit] " + LastDiagnostic);
                    ResetVoice(voice);
                    return;
                }
            }
            voice.cue = cue;
            voice.baseVolume = baseVolume;
            voice.startedAt = now;
            voice.loop = cue.loop;
            voice.endsAt = cue.loop ? float.PositiveInfinity : now + (cue.clip.length / Mathf.Max(0.01f, Mathf.Abs(pitch)));
            voice.busy = true;
            lastPlayed[key] = now;
            TotalPlayedSfxCount++;
            RaiseEvent(SfxPlayed, cue);
        }

        private AudioMixerGroup ResolveOutputGroup(AudioMixerGroup group)
        {
            if (group == null) return null;
            try
            {
                if (group.audioMixer == null)
                {
                    InvalidMixerGroupCount++;
                    LastDiagnostic = "Audio cue referenced an invalid AudioMixerGroup; using default output.";
                    return null;
                }
                return group;
            }
            catch (Exception exception)
            {
                InvalidMixerGroupCount++;
                LastDiagnostic = "AudioMixerGroup could not be read: " + exception.Message;
                return null;
            }
        }

        private void Suppress(string cueId, string reason)
        {
            SuppressedSfxCount++;
            RaiseEvent(SfxSuppressed, reason + ":" + cueId);
        }

        private Voice FindVoice(bool wantsSpatial, int priority)
        {
            float now = Time.unscaledTime;
            Voice steal = null;
            int stealPriority = -1;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (voice.spatial != wantsSpatial) continue;
                if (!voice.busy || voice.source == null || (!voice.loop && now >= voice.endsAt + 0.05f))
                {
                    return voice;
                }
                int voicePriority = voice.cue == null ? 256 : voice.cue.priority;
                // Larger Unity priority number means less important; steal the least important voice when the new cue is more important.
                if (voicePriority > stealPriority) { stealPriority = voicePriority; steal = voice; }
            }
            if (steal != null && priority < stealPriority) return steal;
            return null;
        }

        public int StopSfx(string cueId)
        {
            if (string.IsNullOrEmpty(cueId)) return 0;
            int stopped = 0;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (!voice.busy || voice.cue == null || voice.cue.id != cueId) continue;
                ResetVoice(voice);
                stopped++;
            }
            return stopped;
        }

        public int StopSfx(AudioCue cue)
        {
            if (cue == null) return 0;
            return StopSfx(cue.id);
        }

        private void ResetVoice(Voice voice)
        {
            if (voice == null) return;
            AudioSource source = voice.source;
            if (source != null)
            {
                try { source.Stop(); } catch (Exception) { }
                source.loop = false;
                source.clip = null;
                source.volume = 0f;
            }
            voice.busy = false;
            voice.loop = false;
            voice.cue = null;
            voice.baseVolume = 1f;
            voice.endsAt = 0f;
        }

        public void SetMasterVolume(float value) { ApplySafeVolume(ref masterVolume, value); ApplyMixerVolumes(); ApplyVolumesToSources(); }
        public void SetMusicVolume(float value)
        {
            ApplySafeVolume(ref musicVolume, value);
            ApplyMixerVolumes();
            ApplyVolumesToSources();
            RaiseEvent(MusicVolumeChanged, musicVolume);
        }
        public void SetSfxVolume(float value) { ApplySafeVolume(ref sfxVolume, value); ApplyMixerVolumes(); ApplyVolumesToSources(); }
        public void SetAmbientVolume(float value) { ApplySafeVolume(ref ambientVolume, value); ApplyMixerVolumes(); ApplyVolumesToSources(); }

        private static void ApplySafeVolume(ref float target, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            target = Mathf.Clamp01(value);
        }
        public void SetMuted(bool master, bool music, bool sfx, bool ambient)
        {
            masterMuted = master; musicMuted = music; sfxMuted = sfx; ambientMuted = ambient;
            ApplyMixerVolumes();
            ApplyVolumesToSources();
        }

        public void StopAllSfx()
        {
            StopAllSfxInternal();
        }

        private void StopAllSfxInternal()
        {
            if (sfxSource != null) { try { sfxSource.Stop(); } catch (Exception) { } }
            for (int i = 0; i < voices.Count; i++) ResetVoice(voices[i]);
        }

        private static void RaiseEvent<T>(Action<T> handler, T value)
        {
            if (handler == null) return;
            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                try { ((Action<T>)listeners[i])(value); }
                catch (Exception exception) { Debug.LogWarning("[GameKit] Audio event listener failed: " + exception.Message); }
            }
        }
    }
}
