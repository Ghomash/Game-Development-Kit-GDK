using DG.Tweening;
using DG.Tweening.Core;
using DG.Tweening.Plugins.Options;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum UIState { Normal, Loading, Empty, Error, Disabled }

    public sealed class UIStateView : MonoBehaviour
    {
        [SerializeField] private GameObject normalState;
        [SerializeField] private GameObject loadingState;
        [SerializeField] private GameObject emptyState;
        [SerializeField] private GameObject errorState;
        [SerializeField] private GameObject disabledState;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float transitionDuration = 0.12f;
        public UIState Current { get; private set; }

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            SetState(UIState.Normal, false);
        }

        public void SetState(UIState state) { SetState(state, true); }

        public void SetState(UIState state, bool animate)
        {
            Current = state;
            SetActive(normalState, state == UIState.Normal);
            SetActive(loadingState, state == UIState.Loading);
            SetActive(emptyState, state == UIState.Empty);
            SetActive(errorState, state == UIState.Error);
            SetActive(disabledState, state == UIState.Disabled);
            if (canvasGroup != null)
            {
                canvasGroup.DOKill();
                canvasGroup.alpha = animate ? 0f : 1f;
                if (animate) DOFade(canvasGroup, 1f, transitionDuration).SetUpdate(true);
            }
        }

        private static void SetActive(GameObject target, bool value) { if (target != null) target.SetActive(value); }
        public TweenerCore<float, float, FloatOptions> DOFade(CanvasGroup target, float endValue, float duration)
        {
            TweenerCore<float, float, FloatOptions> t = DOTween.To(() => target.alpha, x => target.alpha = x, endValue, duration);
            t.SetTarget(target);
            return t;
        }

    }
}
