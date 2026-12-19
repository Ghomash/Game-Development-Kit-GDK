using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Central feedback dispatcher with safe recursion guard, reduced-motion handling, pooled VFX
    /// generation checks and clean tween teardown on destroy/disable.
    /// </summary>
    public sealed class FeedbackManager : GameKitServiceBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private FeedbackLibrary library;
        [SerializeField] private List<FeedbackProfile> profiles = new List<FeedbackProfile>();
        private readonly Dictionary<FeedbackType, FeedbackProfile> profileMap = new Dictionary<FeedbackType, FeedbackProfile>();
        private readonly Dictionary<Transform, int> targetTokens = new Dictionary<Transform, int>();
        private int targetTokenCounter;
        private bool playing;
        private bool destroyed;

        public int SuppressedRecursiveCalls { get; private set; }
        public int ReducedMotionSkips { get; private set; }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            for (int i = 0; i < profiles.Count; i++) if (profiles[i] != null) profileMap[profiles[i].type] = profiles[i];
            if (targetCamera == null) targetCamera = Camera.main;
        }

        private void OnDisable()
        {
            KillTrackedTargets();
            if (targetCamera != null) targetCamera.transform.DOKill();
        }

        private void OnDestroy()
        {
            destroyed = true;
            KillTrackedTargets();
            if (targetCamera != null) targetCamera.transform.DOKill();
        }

        private void KillTrackedTargets()
        {
            foreach (KeyValuePair<Transform, int> pair in targetTokens)
            {
                if (pair.Key == null) continue;
                pair.Key.DOKill();
                pair.Key.localScale = Vector3.one;
            }
            targetTokens.Clear();
        }

        public void SetLibrary(FeedbackLibrary value) { library = value; }

        public void Play(FeedbackType type, Vector3 worldPosition)
        {
            FeedbackCue cue = library == null ? null : library.Find(type);
            if (cue != null) { Play(cue, worldPosition, null); return; }
            FeedbackProfile profile;
            if (!profileMap.TryGetValue(type, out profile)) return;
            if (playing) { SuppressedRecursiveCalls++; return; }
            playing = true;
            try { PlayLegacy(profile, type.ToString(), worldPosition); }
            finally { playing = false; }
        }

        public void Play(string cueId, Vector3 worldPosition, Transform target = null)
        {
            FeedbackCue cue = library == null ? null : library.Find(cueId);
            if (cue != null) Play(cue, worldPosition, target);
        }

        public void Play(FeedbackCue cue, Vector3 worldPosition, Transform target = null)
        {
            if (cue == null) return;
            if (playing) { SuppressedRecursiveCalls++; return; }
            playing = true;
            try
            {
                PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
                bool reducedMotion = settings != null && settings.ReducedMotion;
                AudioManager audio = GetService<AudioManager>();
                if (audio != null)
                {
                    if (cue.sound != null) audio.PlaySfx(cue.sound);
                }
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
            HapticService haptics = GetService<HapticService>();
            if (haptics != null) { haptics.Play(type); return; }
            if (!IsVibrationEnabled()) return;
            DefaultHapticProvider provider = new DefaultHapticProvider();
            if (provider.IsSupported) provider.Vibrate(type);
        }

        private void SpawnEffect(GameObject prefab, float lifetime, bool useVfxService, Vector3 position)
        {
            if (prefab == null) return;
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

        private System.Collections.IEnumerator ReleaseAfter(ObjectPoolService pool, GameObject effect, int version, float lifetime)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, lifetime));
            if (destroyed || pool == null || effect == null) yield break;
            pool.ReleaseIfCurrent(effect, version);
        }

        private void AnimateTarget(Transform target, float scale, float duration)
        {
            if (target == null) return;
            int token;
            if (!targetTokens.TryGetValue(target, out token)) { token = ++targetTokenCounter; targetTokens[target] = token; }
            target.DOKill();
            if (duration <= 0f) return;
            Vector3 original = Vector3.one;
            // Re-anchor to unit scale only when the transform is not intentionally authored at another resting scale.
            original = target.localScale;
            Vector3 peak = original * Mathf.Max(1f, scale);
            DOTween.To(delegate { return target.localScale; }, delegate(Vector3 value) { if (target != null) target.localScale = value; }, peak, duration * 0.5f).SetUpdate(true)
                .OnComplete(delegate
                {
                    if (target == null) return;
                    DOTween.To(delegate { return target.localScale; }, delegate(Vector3 value) { if (target != null) target.localScale = value; }, original, duration * 0.5f).SetUpdate(true)
                        .OnComplete(delegate { targetTokens.Remove(target); });
                });
        }

        private bool IsVibrationEnabled()
        {
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            return settings == null || settings.IsHapticsEnabled;
        }
    }
}
