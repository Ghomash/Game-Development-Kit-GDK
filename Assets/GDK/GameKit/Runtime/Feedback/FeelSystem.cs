using DG.Tweening;
using DG.Tweening.Core;
using DG.Tweening.Plugins.Options;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum FeelStepType { Delay, ScalePunch, PositionPunch, RotationPunch, ScaleTo, MoveTo, RotateTo, Fade, ColorTo, Callback }

    [Serializable]
    public sealed class FeelStep
    {
        public FeelStepType type;
        public float duration = 0.12f;
        public float delay;
        public Vector3 vector = Vector3.one;
        public Color color = Color.white;
        public int vibrato = 10;
        [Range(0f, 1f)] public float elasticity = 0.5f;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feel Preset")]
    public sealed class FeelPreset : ScriptableObject
    {
        public string id;
        public bool useUnscaledTime = true;
        public bool callExternalFeelPlayer = true;
        public List<FeelStep> steps = new List<FeelStep>();
    }

    /// <summary>Feel preset player with reduced-motion skip and complete teardown on disable/destroy.</summary>
    public sealed class FeelService : GameKitServiceBehaviour
    {
        [SerializeField] private MonoBehaviour externalFeelPlayer;
        private readonly Dictionary<Transform, Sequence> activeSequences = new Dictionary<Transform, Sequence>();
        private readonly List<Transform> keys = new List<Transform>();
        public int ReducedMotionSkips { get; private set; }

        public void Play(FeelPreset preset, Transform target)
        {
            if (preset == null) return;
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            if (settings != null && settings.ReducedMotion) { ReducedMotionSkips++; return; }
            if (preset.callExternalFeelPlayer && externalFeelPlayer != null)
                externalFeelPlayer.SendMessage("PlayFeedbacks", SendMessageOptions.DontRequireReceiver);
            if (target == null || preset.steps == null) return;
            Stop(target);
            Sequence sequence = DOTween.Sequence();
            for (int i = 0; i < preset.steps.Count; i++) AppendStep(sequence, target, preset.steps[i]);
            Sequence captured = sequence;
            sequence.SetUpdate(preset.useUnscaledTime).OnComplete(delegate
            {
                Sequence current;
                if (activeSequences.TryGetValue(target, out current) && ReferenceEquals(current, captured)) activeSequences.Remove(target);
            });
            activeSequences[target] = sequence;
        }

        public void Stop(Transform target)
        {
            if (target == null) return;
            Sequence sequence;
            if (activeSequences.TryGetValue(target, out sequence))
            {
                if (sequence != null) sequence.Kill();
                activeSequences.Remove(target);
            }
            target.DOKill();
        }

        public void StopAll()
        {
            keys.Clear();
            keys.AddRange(activeSequences.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Transform key = keys[i];
                Sequence sequence;
                if (activeSequences.TryGetValue(key, out sequence) && sequence != null) sequence.Kill();
                if (key != null) key.DOKill();
            }
            activeSequences.Clear();
            keys.Clear();
        }

        private void OnDisable() { StopAll(); }
        private void OnDestroy() { StopAll(); }

        private static void AppendStep(Sequence sequence, Transform target, FeelStep step)
        {
            if (step == null) return;
            if (step.delay > 0f) sequence.AppendInterval(step.delay);
            float duration = Mathf.Max(0f, step.duration);
            switch (step.type)
            {
                case FeelStepType.ScalePunch: sequence.Append(target.DOPunchScale(step.vector, duration, step.vibrato, step.elasticity)); break;
                case FeelStepType.PositionPunch: sequence.Append(target.DOPunchPosition(step.vector, duration, step.vibrato, step.elasticity)); break;
                case FeelStepType.RotationPunch: sequence.Append(target.DOPunchRotation(step.vector, duration, step.vibrato, step.elasticity)); break;
                case FeelStepType.ScaleTo: sequence.Append(target.DOScale(step.vector, duration)); break;
                case FeelStepType.MoveTo: sequence.Append(target.DOMove(step.vector, duration)); break;
                case FeelStepType.RotateTo: sequence.Append(target.DORotate(step.vector, duration)); break;
                case FeelStepType.Fade:
                    CanvasGroup canvasGroup = target.GetComponent<CanvasGroup>();
                    if (canvasGroup != null) sequence.Append(DOFade(canvasGroup, step.vector.x, duration));
                    else sequence.AppendInterval(duration);
                    break;
                case FeelStepType.ColorTo:
                    SpriteRenderer sprite = target.GetComponent<SpriteRenderer>();
                    if (sprite != null) sequence.Append(DOColor(sprite, step.color, duration));
                    else sequence.AppendInterval(duration);
                    break;
                default: sequence.AppendInterval(duration); break;
            }

            TweenerCore<float, float, FloatOptions> DOFade(CanvasGroup fadeTarget, float endValue, float fadeDuration)
            {
                TweenerCore<float, float, FloatOptions> t = DOTween.To(() => fadeTarget.alpha, x => fadeTarget.alpha = x, endValue, fadeDuration);
                t.SetTarget(fadeTarget);
                return t;
            }
            TweenerCore<Color, Color, ColorOptions> DOColor(SpriteRenderer colorTarget, Color endValue, float colorDuration)
            {
                TweenerCore<Color, Color, ColorOptions> t = DOTween.To(() => colorTarget.color, x => colorTarget.color = x, endValue, colorDuration);
                t.SetTarget(colorTarget);
                return t;
            }
        }
    }
}
