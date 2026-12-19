using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using DG.Tweening;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Audio Cue")]
    public class AudioCue : ScriptableObject
    {
        public string id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Range(0f, 1f)] public float minVolume = 1f;
        [Range(0f, 1f)] public float maxVolume = 1f;
        [Range(0.5f, 2f)] public float minPitch = 1f;
        [Range(0.5f, 2f)] public float maxPitch = 1f;
        [Range(0f, 1f)] public float spatialBlend;
        public int priority = 128;
        public AudioMixerGroup outputGroup;
        public string bus = "sfx";
        public float cooldownSeconds;
        public bool suppressDuplicates;
        public System.Collections.Generic.List<string> tags = new System.Collections.Generic.List<string>();
    }

    /// <summary>
    /// Pooled audio service with separate music/ambient/voice pools, per-cue cooldown and duplicate
    /// suppression, priority voice stealing, optional AudioMixer parameters and unscaled fades.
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

        private sealed class Voice
        {
            public AudioSource source;
            public AudioCue cue;
            public float startedAt;
            public float endsAt;
            public bool spatial;
            public bool busy;
        }

        public float MasterVolume { get { return masterVolume; } }
        public float MusicVolume { get { return musicVolume; } }
        public float SfxVolume { get { return sfxVolume; } }
        public float AmbientVolume { get { return ambientVolume; } }
        public bool IsMasterMuted { get { return masterMuted; } }
        public bool IsMusicMuted { get { return musicMuted; } }
        public bool IsSfxMuted { get { return sfxMuted; } }
        public bool IsAmbientMuted { get { return ambientMuted; } }
        public int ActiveVoiceCount { get { int count = 0; for (int i = 0; i < voices.Count; i++) if (voices[i].busy) count++; return count; } }
        public int SuppressedSfxCount { get; private set; }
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
            EnsureSources();
            EnsureVoicePools();
            ApplyMixerVolumes();
        }

        private void OnDestroy()
        {
            if (musicSource != null) musicSource.DOKill();
            if (sfxSource != null) sfxSource.DOKill();
            if (ambientSource != null) ambientSource.DOKill();
            if (musicPool != null)
                for (int i = 0; i < musicPool.Length; i++) if (musicPool[i] != null) musicPool[i].DOKill();
            for (int i = 0; i < voices.Count; i++) if (voices[i].source != null) voices[i].source.DOKill();
            if (pausedByBackground || pausedByManager) AudioListener.pause = false;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!pauseAudioInBackground) return;
            pausedByBackground = paused;
            AudioListener.pause = pausedByBackground || pausedByManager;
        }

        public void SetManagerPaused(bool paused)
        {
            pausedByManager = paused;
            AudioListener.pause = pausedByBackground || pausedByManager;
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
            return source;
        }

        // ---- Settings -------------------------------------------------------------------------

        public void ApplySettings(PlayerSettingsState settings)
        {
            if (settings == null) return;
            masterVolume = Mathf.Clamp01(settings.masterVolume);
            musicVolume = Mathf.Clamp01(settings.musicVolume);
            sfxVolume = Mathf.Clamp01(settings.sfxVolume);
            ambientVolume = Mathf.Clamp01(settings.ambientVolume);
            masterMuted = settings.masterMuted;
            musicMuted = settings.musicMuted;
            sfxMuted = settings.sfxMuted;
            ambientMuted = settings.ambientMuted;
            if (sfxSource != null) sfxSource.mute = masterMuted || sfxMuted;
            if (ambientSource != null) ambientSource.mute = masterMuted || ambientMuted;
            if (musicPool != null)
                for (int i = 0; i < musicPool.Length; i++) if (musicPool[i] != null) musicPool[i].mute = masterMuted || musicMuted;
            if (musicSource != null)
            {
                musicSource.mute = masterMuted || musicMuted;
                musicSource.volume = musicVolume * masterVolume;
            }
            if (ambientSource != null) ambientSource.volume = ambientVolume * masterVolume;
            ApplyMixerVolumes();
        }

        private void ApplyMixerVolumes()
        {
            if (mixer == null) return;
            SetMixer(masterMixerParameter, masterMuted ? -80f : LineToDb(masterVolume));
            SetMixer(musicMixerParameter, musicMuted ? -80f : LineToDb(musicVolume));
            SetMixer(sfxMixerParameter, sfxMuted ? -80f : LineToDb(sfxVolume));
            SetMixer(ambientMixerParameter, ambientMuted ? -80f : LineToDb(ambientVolume));
        }

        private void SetMixer(string parameter, float db)
        {
            if (!string.IsNullOrEmpty(parameter)) mixer.SetFloat(parameter, db);
        }

        private static float LineToDb(float linear)
        {
            return linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
        }

        // ---- Music ----------------------------------------------------------------------------

        private AudioSource[] EnsureMusicPool()
        {
            if (musicSource == null) musicSource = CreateSource("MusicSource");
            musicSource.loop = true;
            if (musicPool != null && musicPool.Length == 2) return musicPool;
            AudioSource second = CreateSource("MusicSourceB");
            second.loop = true;
            musicPool = new[] { musicSource, second };
            activeMusicIndex = 0;
            return musicPool;
        }

        public void PlayMusic(AudioClip clip, float fadeDuration = 0.25f)
        {
            if (clip == null) return;
            AudioSource[] pool = EnsureMusicPool();
            AudioSource from = pool[activeMusicIndex];
            AudioSource to = pool[1 - activeMusicIndex];
            activeMusicIndex = 1 - activeMusicIndex;
            musicFadeVersion++;
            int token = musicFadeVersion;
            from.DOKill();
            to.DOKill();
            to.clip = clip;
            to.loop = true;
            to.volume = 0f;
            to.mute = masterMuted || musicMuted;
            to.Play();
            float target = musicVolume * masterVolume;
            if (fadeDuration <= 0f)
            {
                to.volume = target;
                from.Stop();
                if (MusicStarted != null) MusicStarted(clip);
                return;
            }
            DOTween.To(delegate { return from.volume; }, delegate(float value) { from.volume = value; }, 0f, fadeDuration).SetUpdate(true)
                .OnComplete(delegate { if (token == musicFadeVersion) from.Stop(); });
            DOTween.To(delegate { return to.volume; }, delegate(float value) { to.volume = value; }, target, fadeDuration).SetUpdate(true)
                .OnComplete(delegate { if (token == musicFadeVersion && MusicStarted != null) MusicStarted(clip); });
        }

        public void StopMusic(float fadeDuration = 0.25f)
        {
            if (musicSource == null) return;
            AudioSource[] pool = EnsureMusicPool();
            musicFadeVersion++;
            int token = musicFadeVersion;
            for (int i = 0; i < pool.Length; i++)
            {
                AudioSource source = pool[i];
                if (source == null) continue;
                source.DOKill();
                if (!source.isPlaying) continue;
                AudioSource captured = source;
                if (fadeDuration <= 0f) { captured.Stop(); captured.volume = 0f; continue; }
                DOTween.To(delegate { return captured.volume; }, delegate(float value) { captured.volume = value; }, 0f, fadeDuration).SetUpdate(true)
                    .OnComplete(delegate { if (token == musicFadeVersion) captured.Stop(); });
            }
        }

        // ---- Ambient --------------------------------------------------------------------------

        public void SetAmbient(AudioCue cue, float fadeDuration = 0.4f)
        {
            if (ambientSource == null) ambientSource = CreateSource("AmbientSource");
            ambientSource.DOKill();
            ambientFadeVersion++;
            int token = ambientFadeVersion;
            float target = ambientVolume * masterVolume;
            if (cue == null || cue.clip == null)
            {
                DOTween.To(delegate { return ambientSource.volume; }, delegate(float value) { ambientSource.volume = value; }, 0f, Mathf.Max(0f, fadeDuration)).SetUpdate(true)
                    .OnComplete(delegate { if (token == ambientFadeVersion) ambientSource.Stop(); });
                return;
            }
            ambientSource.clip = cue.clip;
            ambientSource.loop = true;
            ambientSource.mute = masterMuted || ambientMuted;
            ambientSource.volume = fadeDuration <= 0f ? target : 0f;
            ambientSource.Play();
            if (fadeDuration > 0f)
            {
                DOTween.To(delegate { return ambientSource.volume; }, delegate(float value) { ambientSource.volume = value; }, target, fadeDuration).SetUpdate(true);
            }
            if (AmbientStarted != null) AmbientStarted(cue);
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

        public void PlaySfx(string cueId) { if (catalog != null) PlaySfx(catalog.Find(cueId)); }

        public void PlaySfxAt(string cueId, Vector3 position)
        {
            if (catalog != null) PlaySfxAt(catalog.Find(cueId), position);
        }

        public void PlaySfx(AudioCue cue)
        {
            if (cue == null || cue.clip == null) return;
            PlayOnVoice(cue, null);
        }

        public void PlaySfxAt(AudioCue cue, Vector3 position)
        {
            if (cue == null || cue.clip == null) return;
            PlayOnVoice(cue, position);
        }

        private void PlayOnVoice(AudioCue cue, Vector3? position)
        {
            if (masterMuted || sfxMuted) { SuppressedSfxCount++; return; }
            if (cue.bus == "ambient" || cue.bus == "music") { SuppressedSfxCount++; return; }
            if (cue.bus == "ui" && false) return;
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
            if (position.HasValue) source.transform.position = position.Value;
            source.spatialBlend = wantsSpatial ? Mathf.Max(0.01f, cue.spatialBlend) : 0f;
            source.priority = cue.priority;
            source.outputAudioMixerGroup = cue.outputGroup;
            source.mute = false;
            float pitch = UnityEngine.Random.Range(Mathf.Min(cue.minPitch, cue.maxPitch), Mathf.Max(cue.minPitch, cue.maxPitch));
            if (Mathf.Approximately(cue.minPitch, 1f) && Mathf.Approximately(cue.maxPitch, 1f)) pitch = cue.pitch;
            float volume = UnityEngine.Random.Range(Mathf.Min(cue.minVolume, cue.maxVolume), Mathf.Max(cue.minVolume, cue.maxVolume));
            if (Mathf.Approximately(cue.minVolume, 1f) && Mathf.Approximately(cue.maxVolume, 1f)) volume = cue.volume;
            source.pitch = pitch;
            source.volume = Mathf.Clamp01(volume * sfxVolume * masterVolume);
            source.clip = cue.clip;
            if (Application.isPlaying) source.Play();
            voice.cue = cue;
            voice.startedAt = now;
            voice.endsAt = now + (cue.clip.length / Mathf.Max(0.01f, Mathf.Abs(pitch)));
            voice.busy = true;
            lastPlayed[key] = now;
            if (SfxPlayed != null) SfxPlayed(cue);
        }

        private void Suppress(string cueId, string reason)
        {
            SuppressedSfxCount++;
            if (SfxSuppressed != null) SfxSuppressed(reason + ":" + cueId);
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
                if (!voice.busy || voice.source == null || now >= voice.endsAt + 0.05f)
                {
                    return voice;
                }
                int voicePriority = voice.cue == null ? 256 : voice.cue.priority;
                // Larger Unity priority number means less important; steal the least important voice when the new cue is more important.
                if (voicePriority > stealPriority) { stealPriority = voicePriority; steal = voice; }
            }
            if (steal != null && priority < stealPriority) return steal;
            if (steal != null && stealPriority >= priority) return null;
            return steal;
        }

        public void SetMasterVolume(float value) { masterVolume = Mathf.Clamp01(value); ApplyMixerVolumes(); UpdateVolumes(); }
        public void SetMusicVolume(float value) { musicVolume = Mathf.Clamp01(value); if (musicSource != null) musicSource.volume = musicMuted ? 0f : musicVolume * masterVolume; ApplyMixerVolumes(); UpdateVolumes(); if (MusicVolumeChanged != null) MusicVolumeChanged(musicVolume); }
        public void SetSfxVolume(float value) { sfxVolume = Mathf.Clamp01(value); ApplyMixerVolumes(); }
        public void SetAmbientVolume(float value) { ambientVolume = Mathf.Clamp01(value); if (ambientSource != null) ambientSource.volume = ambientMuted ? 0f : ambientVolume * masterVolume; ApplyMixerVolumes(); }
        public void SetMuted(bool master, bool music, bool sfx, bool ambient)
        {
            masterMuted = master; musicMuted = music; sfxMuted = sfx; ambientMuted = ambient;
            ApplyMixerVolumes();
            UpdateVolumes();
        }

        private void UpdateVolumes()
        {
            if (musicPool != null)
                for (int i = 0; i < musicPool.Length; i++) if (musicPool[i] != null) { musicPool[i].mute = masterMuted || musicMuted; }
            if (musicSource != null) musicSource.volume = masterMuted || musicMuted ? 0f : musicVolume * masterVolume;
            if (ambientSource != null) { ambientSource.mute = masterMuted || ambientMuted; ambientSource.volume = ambientMuted ? 0f : ambientVolume * masterVolume; }
            if (sfxSource != null) sfxSource.mute = masterMuted || sfxMuted;
        }

        public void StopAllSfx()
        {
            if (sfxSource != null) sfxSource.Stop();
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (voice.source != null) voice.source.Stop();
                voice.busy = false;
                voice.cue = null;
                voice.endsAt = 0f;
            }
        }
    }
}
