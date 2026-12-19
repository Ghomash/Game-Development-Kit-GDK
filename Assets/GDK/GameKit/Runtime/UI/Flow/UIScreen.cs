using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Ghomash.GameKit
{
    public class UIScreen : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float animationDuration = 0.18f;
        private int animationVersion;
        private bool configured;
        private bool disposed;

        public bool IsOpen { get; private set; }
        public bool IsInputEnabled { get; private set; }
        public UIScreenDefinition Definition { get; private set; }
        public UIScreenKind Kind { get { return Definition == null ? UIScreenKind.FullScreen : Definition.kind; } }
        public int AnimationVersion { get { return animationVersion; } }
        public float AnimationDuration { get { return animationDuration; } }
        public int CreatedCount { get; private set; }
        public int ShownCount { get; private set; }
        public int HiddenCount { get; private set; }
        public int DisposedCount { get; private set; }
        public int LifecycleErrorCount { get; private set; }
        internal Action<string> TestLifecycleHook;

        protected virtual void Awake() { EnsureCanvasGroup(); }

        private void EnsureCanvasGroup()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        internal void Configure(UIScreenDefinition definition)
        {
            Definition = definition;
            if (definition != null && IsFiniteDuration(definition.animationDuration)) animationDuration = definition.animationDuration;
            EnsureCanvasGroup();
            if (!configured)
            {
                configured = true;
                InvokeLifecycle("OnScreenCreated");
            }
        }

        private static bool IsFiniteDuration(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }

        public void SetAnimationDuration(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
            {
                animationDuration = 0f;
                return;
            }
            animationDuration = seconds;
        }

        public virtual void Open()
        {
            EnsureCanvasGroup();
            animationVersion++;
            IsOpen = true;
            canvasGroup.DOKill();
            gameObject.SetActive(true);
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            IsInputEnabled = true;
            if (!IsFiniteDuration(animationDuration) || animationDuration <= 0f || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                canvasGroup.alpha = 1f;
            }
            else
            {
                try
                {
                    int token = animationVersion;
                    canvasGroup.alpha = 0f;
                    DOTween.To(delegate { return canvasGroup.alpha; }, delegate(float value) { if (canvasGroup != null) canvasGroup.alpha = value; }, 1f, animationDuration).SetUpdate(true).OnComplete(delegate
                    {
                        if (this != null && canvasGroup != null && token == animationVersion && IsOpen) canvasGroup.alpha = 1f;
                    });
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[GameKit] UI open transition failed on " + name + "; using immediate fallback: " + exception.Message);
                    canvasGroup.DOKill();
                    canvasGroup.alpha = 1f;
                }
            }
            InvokeLifecycle("OnScreenShown");
        }

        public virtual void Close()
        {
            EnsureCanvasGroup();
            animationVersion++;
            IsOpen = false;
            IsInputEnabled = false;
            canvasGroup.DOKill();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            InvokeLifecycle("OnScreenHidden");
            if (!IsFiniteDuration(animationDuration) || animationDuration <= 0f || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                canvasGroup.alpha = 0f;
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            try
            {
                int token = animationVersion;
                DOTween.To(delegate { return canvasGroup.alpha; }, delegate(float value) { if (canvasGroup != null) canvasGroup.alpha = value; }, 0f, animationDuration).SetUpdate(true).OnComplete(delegate
                {
                    if (this != null && gameObject != null && token == animationVersion && !IsOpen) gameObject.SetActive(false);
                });
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] UI close transition failed on " + name + "; using immediate fallback: " + exception.Message);
                canvasGroup.DOKill();
                canvasGroup.alpha = 0f;
                if (gameObject != null && gameObject.activeSelf) gameObject.SetActive(false);
            }
        }

        public virtual void Dispose()
        {
            if (disposed) return;
            disposed = true;
            animationVersion++;
            IsOpen = false;
            IsInputEnabled = false;
            InvokeLifecycle("OnScreenDisposed");
            if (canvasGroup != null) canvasGroup.DOKill();
            if (this != null && gameObject != null)
            {
                if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
            }
        }

        public void SetInputEnabled(bool enabled)
        {
            EnsureCanvasGroup();
            IsInputEnabled = enabled;
            canvasGroup.interactable = enabled;
            canvasGroup.blocksRaycasts = enabled;
        }

        private void InvokeLifecycle(string method)
        {
            switch (method)
            {
                case "OnScreenCreated": CreatedCount++; break;
                case "OnScreenShown": ShownCount++; break;
                case "OnScreenHidden": HiddenCount++; break;
                case "OnScreenDisposed": DisposedCount++; break;
            }
            if (TestLifecycleHook != null)
            {
                try { TestLifecycleHook(method); }
                catch (Exception exception)
                {
                    LifecycleErrorCount++;
                    Debug.LogWarning("[GameKit] UI lifecycle hook " + method + " failed on " + name + ": " + exception.Message);
                }
            }
            MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                IUIScreenLifecycle lifecycle = behaviours[i] as IUIScreenLifecycle;
                if (lifecycle == null) continue;
                try
                {
                    if (method == "OnScreenCreated") lifecycle.OnScreenCreated();
                    else if (method == "OnScreenShown") lifecycle.OnScreenShown();
                    else if (method == "OnScreenHidden") lifecycle.OnScreenHidden();
                    else if (method == "OnScreenDisposed") lifecycle.OnScreenDisposed();
                }
                catch (Exception exception)
                {
                    LifecycleErrorCount++;
                    Debug.LogWarning("[GameKit] UI lifecycle " + method + " failed on " + name + ": " + exception.Message);
                }
            }
        }

        protected virtual void OnDestroy()
        {
            animationVersion++;
            IsOpen = false;
            IsInputEnabled = false;
            if (canvasGroup != null) canvasGroup.DOKill();
        }
    }

    /// <summary>
    /// Stack-based UI flow with registry lookup, modal/popup priority, back handling, singleton reuse
    /// and safe rapid show/hide navigation. Keeps legacy direct UIScreen Show/Back API.
    /// </summary>
}
