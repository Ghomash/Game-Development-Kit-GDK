using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Central feedback dispatcher with safe recursion guard, reduced-motion handling, pooled VFX
    /// generation checks and clean tween teardown on disable/destroy/scene unload. Feedback failures
    /// are logged and counted instead of escaping into gameplay events.
    /// </summary>
    public sealed class FeedbackManager : GameKitServiceBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private FeedbackLibrary library;
        [SerializeField] private List<FeedbackProfile> profiles = new List<FeedbackProfile>();
        private readonly Dictionary<FeedbackType, FeedbackProfile> profileMap = new Dictionary<FeedbackType, FeedbackProfile>();
        private readonly Dictionary<Transform, TargetAnimation> targetAnimations = new Dictionary<Transform, TargetAnimation>();
        private int targetTokenCounter;
        private bool playing;
        private bool destroyed;

        private sealed class TargetAnimation
        {
            public int token;
            public Vector3 originalScale = Vector3.one;
            public Sequence sequence;
        }

        public int SuppressedRecursiveCalls { get; private set; }
        public int ReducedMotionSkips { get; private set; }
        public int FeedbackErrorCount { get; private set; }
        public int MissingCueCount { get; private set; }
        public int SceneCleanupCount { get; private set; }
        public int TargetAnimationCount { get { return targetAnimations.Count; } }
        public string LastDiagnostic { get; private set; }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            profileMap.Clear();
            for (int i = 0; i < profiles.Count; i++) if (profiles[i] != null) profileMap[profiles[i].type] = profiles[i];
            if (targetCamera == null) targetCamera = Camera.main;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnEnable()
        {
            if (destroyed) return;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            KillTrackedTargets();
            KillCameraTween();
        }

        private void OnDestroy()
        {
            destroyed = true;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            KillTrackedTargets();
            KillCameraTween();
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            SceneCleanupCount++;
            KillTrackedTargets();
            KillCameraTween();
        }

        private void KillCameraTween()
        {
            if (targetCamera != null) targetCamera.transform.DOKill();
        }

        private void KillTrackedTargets()
        {
            if (targetAnimations.Count == 0) return;
            foreach (KeyValuePair<Transform, TargetAnimation> pair in targetAnimations)
            {
                TargetAnimation entry = pair.Value;
                if (entry != null && entry.sequence != null)
                {
                    entry.sequence.Kill();
                    entry.sequence = null;
                }
                if (pair.Key == null) continue;
                pair.Key.DOKill();
                if (entry != null) pair.Key.localScale = entry.originalScale;
            }
            targetAnimations.Clear();
        }

        public void SetLibrary(FeedbackLibrary value) { library = value; }

        public void Play(FeedbackType type, Vector3 worldPosition)
        {
            if (destroyed) return;
            FeedbackCue cue = library == null ? null : library.FindWithFallback(type);
            if (cue != null) { Play(cue, worldPosition, null); return; }
            FeedbackProfile profile;
            if (!profileMap.TryGetValue(type, out profile)) { MissingCueCount++; return; }
            if (playing) { SuppressedRecursiveCalls++; return; }
            playing = true;
            try { PlayLegacy(profile, type.ToString(), worldPosition); }
            catch (Exception exception) { ReportError("feedback profile " + type, exception); }
            finally { playing = false; }
        }

        public void Play(string cueId, Vector3 worldPosition, Transform target = null)
        {
            if (destroyed) return;
            FeedbackCue cue = library == null ? null : library.Find(cueId);
            if (cue != null) Play(cue, worldPosition, target);
            else MissingCueCount++;
        }

        public void Play(FeedbackCue cue, Vector3 worldPosition, Transform target = null)
        {
            if (destroyed || cue == null) { if (cue == null) MissingCueCount++; return; }
            if (playing) { SuppressedRecursiveCalls++; return; }
            playing = true;
            try
            {
                PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
                bool reducedMotion = settings != null && settings.ReducedMotion;
                AudioManager audio = GetService<AudioManager>();
                if (audio != null && cue.sound != null) audio.PlaySfx(cue.sound);
                SpawnEffect(cue.effectPrefab, cue.effectLifetime, cue.useVfxService, worldPosition);
                if (!reducedMotion)
                {
                    FeelService feel = GetService<FeelService>();
                    if (feel != null && cue.feelPreset != null) feel.Play(cue.feelPreset, target);
                }
                else if (cue.feelPreset != null || cue.cameraShake || cue.animateTarget) ReducedMotionSkips++;
                if (cue.haptic != HapticType.None) PlayHaptic(cue.haptic);
                if (!reducedMotion && cue.cameraShake && targetCamera != null)
                {
                    targetCamera.transform.DOKill();
                    targetCamera.transform.DOShakePosition(cue.shakeDuration, cue.shakeStrength, cue.shakeVibrato).SetUpdate(true);
                }
                if (!reducedMotion && cue.animateTarget && target != null) AnimateTarget(target, cue.targetScale, cue.targetAnimationDuration);
                GameKitEvents.RaiseFeedbackRequested(string.IsNullOrEmpty(cue.id) ? cue.type.ToString() : cue.id);
            }
            catch (Exception exception)
            {
                ReportError("feedback cue " + cue.id, exception);
            }
            finally { playing = false; }
        }

        private void PlayLegacy(FeedbackProfile profile, string id, Vector3 worldPosition)
        {
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            bool reducedMotion = settings != null && settings.ReducedMotion;
            AudioManager audio = GetService<AudioManager>();
            if (audio != null && profile.sound != null) audio.PlaySfx(profile.sound);
            SpawnEffect(profile.effectPrefab, profile.effectLifetime, true, worldPosition);
            if (profile.vibrate) PlayHaptic(HapticType.Light);
            if (!reducedMotion && targetCamera != null && profile.shakeDuration > 0f && profile.shakeStrength > 0f)
            {
                targetCamera.transform.DOKill();
                targetCamera.transform.DOShakePosition(profile.shakeDuration, profile.shakeStrength, profile.shakeVibrato).SetUpdate(true);
            }
            GameKitEvents.RaiseFeedbackRequested(id);
        }

        private void PlayHaptic(HapticType type)
        {
            if (!IsVibrationEnabled()) return;
            HapticService haptics = GetService<HapticService>();
            if (haptics != null) { haptics.Play(type); return; }
            try
            {
                DefaultHapticProvider provider = new DefaultHapticProvider();
                if (!provider.IsSupported) return;
                provider.Vibrate(type);
            }
            catch (Exception exception)
            {
                ReportError("fallback haptic", exception);
            }
        }

        private void SpawnEffect(GameObject prefab, float lifetime, bool useVfxService, Vector3 position)
        {
            if (prefab == null) return;
            try
            {
                VfxService vfx = useVfxService ? GetService<VfxService>() : null;
                if (vfx != null) { vfx.Play(prefab, lifetime, true, position, Quaternion.identity); return; }
                ObjectPoolService pool = GetService<ObjectPoolService>();
                if (pool == null)
                {
                    GameObject direct = Instantiate(prefab, position, Quaternion.identity);
                    Destroy(direct, Mathf.Max(0.01f, lifetime));
                    return;
                }
                GameObject effect = pool.Get(prefab, position, Quaternion.identity);
                if (effect == null) return;
                int version = pool.GetSpawnVersion(effect);
                StartCoroutine(ReleaseAfter(pool, effect, version, lifetime));
            }
            catch (Exception exception)
            {
                ReportError("feedback effect", exception);
            }
        }

        private System.Collections.IEnumerator ReleaseAfter(ObjectPoolService pool, GameObject effect, int version, float lifetime)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, lifetime));
            if (destroyed || pool == null || effect == null) yield break;
            pool.ReleaseIfCurrent(effect, version);
        }

        private void AnimateTarget(Transform target, float scale, float duration)
        {
            if (target == null || destroyed) return;
            TargetAnimation entry;
            if (!targetAnimations.TryGetValue(target, out entry) || entry == null)
            {
                entry = new TargetAnimation { originalScale = target.localScale };
                targetAnimations[target] = entry;
            }
            if (entry.sequence != null)
            {
                entry.sequence.Kill();
                entry.sequence = null;
            }
            entry.token = ++targetTokenCounter;
            int token = entry.token;
            Vector3 original = entry.originalScale;
            target.DOKill();
            target.localScale = original;
            if (duration <= 0f)
            {
                targetAnimations.Remove(target);
                return;
            }
            Vector3 peak = original * Mathf.Max(0.01f, scale);
            Sequence sequence = DOTween.Sequence();
            sequence.SetTarget(target);
            sequence.Append(DOTween.To(delegate { return target != null ? target.localScale : original; }, delegate(Vector3 value) { if (target != null) target.localScale = value; }, peak, duration * 0.5f).SetTarget(target));
            sequence.Append(DOTween.To(delegate { return target != null ? target.localScale : original; }, delegate(Vector3 value) { if (target != null) target.localScale = value; }, original, duration * 0.5f).SetTarget(target));
            sequence.SetUpdate(true);
            entry.sequence = sequence;
            sequence.OnComplete(delegate
            {
                TargetAnimation current;
                if (target != null && targetAnimations.TryGetValue(target, out current) && current == entry && current.token == token)
                {
                    target.localScale = original;
                    current.sequence = null;
                    targetAnimations.Remove(target);
                }
            });
        }

        private bool IsVibrationEnabled()
        {
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            return settings == null || settings.IsHapticsEnabled;
        }

        private void ReportError(string context, Exception exception)
        {
            FeedbackErrorCount++;
            LastDiagnostic = context + " failed: " + exception.Message;
            Debug.LogWarning("[GameKit] " + LastDiagnostic);
        }
    }
}
