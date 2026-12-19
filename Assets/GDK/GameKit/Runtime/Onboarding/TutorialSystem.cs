using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public enum TutorialStepType { Message, Highlight, WaitForEvent, WaitForAction, ExecuteAction, BlockInput, Complete }

    [Serializable]
    public class TutorialBranch
    {
        public string conditionId;
        public string nextStepId;
    }

    [Serializable]
    public class TutorialStep
    {
        public string id;
        public string titleKey;
        public string bodyKey;
        public string targetId;
        public bool skippable = true;
        public TutorialStepType stepType = TutorialStepType.Message;
        public string nextStepId;
        public string eventId;
        public string actionId;
        public bool blocksInput;
        public float durationSeconds;
        public bool optional;
        public string conditionId;
        public List<TutorialBranch> branches = new List<TutorialBranch>();
    }

    [Serializable]
    public class TutorialState
    {
        public int schemaVersion = TutorialSystem.CurrentSchemaVersion;
        public int currentStep;
        public string currentStepId;
        public bool active;
        public bool completed;
        public bool skipped;
    }

    /// <summary>Scene-scoped registry of UI targets for tutorial highlight. Targets register/unregister explicitly.</summary>
    public static class TutorialTargetRegistry
    {
        private static readonly Dictionary<string, RectTransform> targets = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

        public static void Register(string id, RectTransform target)
        {
            if (string.IsNullOrWhiteSpace(id) || target == null) return;
            targets[id] = target;
        }

        public static void Unregister(string id, RectTransform target = null)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            RectTransform current;
            if (targets.TryGetValue(id, out current))
            {
                if (target == null || ReferenceEquals(current, target)) targets.Remove(id);
            }
        }

        public static RectTransform Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            RectTransform value;
            if (!targets.TryGetValue(id, out value)) return null;
            if (value == null) { targets.Remove(id); return null; }
            return value;
        }

        public static void Clear() { targets.Clear(); }
    }

    public static class TutorialValidator
    {
        public static List<ValidationIssue> Validate(TutorialDefinition definition)
        {
            var issues = new List<ValidationIssue>();
            if (definition == null) { issues.Add(new ValidationIssue { code = "missing_definition", message = "Tutorial definition is missing." }); return issues; }
            if (definition.steps == null || definition.steps.Count == 0)
            {
                issues.Add(new ValidationIssue { code = "empty_tutorial", message = "Tutorial '" + definition.id + "' has no steps.", assetId = definition.id });
                return issues;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var map = new Dictionary<string, TutorialStep>(StringComparer.Ordinal);
            for (int i = 0; i < definition.steps.Count; i++)
            {
                TutorialStep step = definition.steps[i];
                if (step == null) { issues.Add(new ValidationIssue { code = "null_step", message = "Tutorial '" + definition.id + "' has a null step at " + i + ".", assetId = definition.id }); continue; }
                if (string.IsNullOrWhiteSpace(step.id) || !string.Equals(step.id, step.id.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_step_id", message = "Tutorial '" + definition.id + "' step " + i + " needs a stable id.", assetId = definition.id });
                else if (!ids.Add(step.id))
                    issues.Add(new ValidationIssue { code = "duplicate_step_id", message = "Tutorial '" + definition.id + "' has duplicate step id '" + step.id + "'.", assetId = definition.id });
                else map[step.id] = step;
                if (string.IsNullOrWhiteSpace(step.bodyKey) && string.IsNullOrWhiteSpace(step.titleKey))
                    issues.Add(new ValidationIssue { code = "missing_text", message = "Step '" + step.id + "' needs a bodyKey or titleKey.", assetId = definition.id });
                if (step.stepType == TutorialStepType.Highlight && string.IsNullOrWhiteSpace(step.targetId))
                    issues.Add(new ValidationIssue { code = "missing_target", message = "Highlight step '" + step.id + "' needs targetId.", assetId = definition.id });
                if (step.stepType == TutorialStepType.WaitForEvent && string.IsNullOrWhiteSpace(step.eventId))
                    issues.Add(new ValidationIssue { code = "missing_event", message = "WaitForEvent step '" + step.id + "' needs eventId.", assetId = definition.id });
                if ((step.stepType == TutorialStepType.WaitForAction || step.stepType == TutorialStepType.ExecuteAction) && string.IsNullOrWhiteSpace(step.actionId))
                    issues.Add(new ValidationIssue { code = "missing_action", message = step.stepType + " step '" + step.id + "' needs actionId.", assetId = definition.id });
                if (step.durationSeconds < 0f)
                    issues.Add(new ValidationIssue { code = "invalid_duration", message = "Step '" + step.id + "' has negative duration.", assetId = definition.id });
                if (step.optional && string.IsNullOrWhiteSpace(step.conditionId))
                    issues.Add(new ValidationIssue { code = "optional_without_condition", message = "Optional step '" + step.id + "' needs a conditionId.", assetId = definition.id });
            }
            if (!string.IsNullOrWhiteSpace(definition.startStepId) && !map.ContainsKey(definition.startStepId))
                issues.Add(new ValidationIssue { code = "missing_start", message = "Tutorial '" + definition.id + "' startStepId '" + definition.startStepId + "' does not exist.", assetId = definition.id });
            for (int i = 0; i < definition.steps.Count; i++)
            {
                TutorialStep step = definition.steps[i];
                if (step == null) continue;
                if (!string.IsNullOrWhiteSpace(step.nextStepId) && !map.ContainsKey(step.nextStepId))
                    issues.Add(new ValidationIssue { code = "missing_next", message = "Step '" + step.id + "' points to unknown nextStepId '" + step.nextStepId + "'.", assetId = definition.id });
                if (step.branches == null) continue;
                var branchConditions = new HashSet<string>(StringComparer.Ordinal);
                for (int b = 0; b < step.branches.Count; b++)
                {
                    TutorialBranch branch = step.branches[b];
                    if (branch == null || string.IsNullOrWhiteSpace(branch.conditionId) || string.IsNullOrWhiteSpace(branch.nextStepId))
                    {
                        issues.Add(new ValidationIssue { code = "invalid_branch", message = "Step '" + step.id + "' branch " + b + " needs conditionId and nextStepId.", assetId = definition.id });
                        continue;
                    }
                    if (!branchConditions.Add(branch.conditionId))
                        issues.Add(new ValidationIssue { code = "duplicate_branch_condition", message = "Step '" + step.id + "' lists branch condition '" + branch.conditionId + "' more than once.", assetId = definition.id });
                    if (!map.ContainsKey(branch.nextStepId))
                        issues.Add(new ValidationIssue { code = "missing_branch_next", message = "Step '" + step.id + "' branch '" + branch.conditionId + "' points to unknown nextStepId '" + branch.nextStepId + "'.", assetId = definition.id });
                }
            }
            DetectCycles(definition, map, issues);
            return issues;
        }

        private static void DetectCycles(TutorialDefinition definition, Dictionary<string, TutorialStep> map, List<ValidationIssue> issues)
        {
            var marks = new Dictionary<string, int>(StringComparer.Ordinal);
            string start = !string.IsNullOrWhiteSpace(definition.startStepId) && map.ContainsKey(definition.startStepId)
                ? definition.startStepId : (definition.steps.Count > 0 && definition.steps[0] != null ? definition.steps[0].id : null);
            if (start == null) return;
            Visit(start, map, marks, issues, definition.id);
        }

        private static void Visit(string id, Dictionary<string, TutorialStep> map, Dictionary<string, int> marks, List<ValidationIssue> issues, string tutorialId)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            int mark;
            if (marks.TryGetValue(id, out mark))
            {
                if (mark == 1) issues.Add(new ValidationIssue { code = "tutorial_cycle", message = "Tutorial '" + tutorialId + "' has a cycle at step '" + id + "'.", assetId = tutorialId });
                return;
            }
            marks[id] = 1;
            TutorialStep step;
            if (map.TryGetValue(id, out step) && step != null)
            {
                if (!string.IsNullOrWhiteSpace(step.nextStepId) && map.ContainsKey(step.nextStepId))
                    Visit(step.nextStepId, map, marks, issues, tutorialId);
                if (step.branches != null)
                {
                    for (int b = 0; b < step.branches.Count; b++)
                    {
                        TutorialBranch branch = step.branches[b];
                        if (branch != null && !string.IsNullOrWhiteSpace(branch.nextStepId) && map.ContainsKey(branch.nextStepId))
                            Visit(branch.nextStepId, map, marks, issues, tutorialId);
                    }
                }
            }
            marks[id] = 2;
        }
    }

    /// <summary>
    /// Runtime-created highlight and input-blocking overlay. Dims the screen, frames the registered target,
    /// shows a pointer marker and text bubble, respects the host canvas/safe area/scaling and supports an
    /// accessibility mode (text + high-contrast outline, no reliance on color/motion). DOTween pulse is
    /// always killed on cleanup/disable/destroy.
    /// </summary>
    public sealed class TutorialGuidanceOverlay : MonoBehaviour
    {
        private Canvas canvas;
        private CanvasScaler scaler;
        private Image dim;
        private Image frameTop;
        private Image frameBottom;
        private Image frameLeft;
        private Image frameRight;
        private RectTransform bubble;
        private Image bubbleBackground;
        private TMP_Text bubbleText;
        private Image pointer;
        private RectTransform safeRoot;
        private RectTransform target;
        private Tween pulseTween;
        private int lastScreenWidth;
        private int lastScreenHeight;
        private bool accessibilityMode;
        private bool animationEnabled = true;
        private bool pointerEnabled = true;

        public bool InputBlocked { get; private set; }
        public bool HasActiveTween { get { return pulseTween != null && pulseTween.IsActive(); } }
        public bool AccessibilityMode { get { return accessibilityMode; } set { accessibilityMode = value; ApplyAccessibility(); } }
        public bool AnimationEnabled { get { return animationEnabled; } set { animationEnabled = value; if (!value) KillPulse(); else if (pointer != null && pointer.gameObject.activeSelf) StartPulse(); } }
        public bool PointerEnabled { get { return pointerEnabled; } set { pointerEnabled = value; if (pointer != null) pointer.gameObject.SetActive(value && target != null); } }
        public string LastGuidanceText { get; private set; }
        public RectTransform CurrentTarget { get { return target; } }
        public Canvas OverlayCanvas { get { return canvas; } }
        public CanvasScaler OverlayScaler { get { return scaler; } }
        public bool DimVisible { get { return dim != null && dim.color.a > 0f; } }
        public bool PointerVisible { get { return pointer != null && pointer.gameObject.activeSelf; } }
        public bool HighlightVisible { get { return target != null && frameTop != null && frameTop.gameObject.activeSelf; } }

        public void EnsureBuilt()
        {
            if (canvas != null) return;
            GameObject canvasGo = new GameObject("TutorialGuidanceCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            dim = CreateImage("Dim", canvasGo.transform, new Color(0f, 0f, 0f, 0f), false);
            Stretch(dim.rectTransform);

            frameTop = CreateFrame("FrameTop");
            frameBottom = CreateFrame("FrameBottom");
            frameLeft = CreateFrame("FrameLeft");
            frameRight = CreateFrame("FrameRight");

            GameObject pointerGo = new GameObject("GuidancePointer", typeof(RectTransform), typeof(Image));
            pointerGo.transform.SetParent(canvasGo.transform, false);
            pointer = pointerGo.GetComponent<Image>();
            pointer.color = new Color(1f, 0.86f, 0.35f, 1f);
            pointer.raycastTarget = false;
            RectTransform pointerRect = pointer.rectTransform;
            pointerRect.anchorMin = new Vector2(0.5f, 0.5f);
            pointerRect.anchorMax = new Vector2(0.5f, 0.5f);
            pointerRect.pivot = new Vector2(0.5f, 0.5f);
            pointerRect.sizeDelta = new Vector2(22f, 22f);
            pointerRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            pointer.gameObject.SetActive(false);

            GameObject safeGo = new GameObject("SafeArea", typeof(RectTransform));
            safeGo.transform.SetParent(canvasGo.transform, false);
            safeRoot = safeGo.GetComponent<RectTransform>();
            Stretch(safeRoot);
            ApplySafeArea();

            GameObject bubbleGo = new GameObject("Bubble", typeof(RectTransform), typeof(Image));
            bubbleGo.transform.SetParent(safeRoot, false);
            bubble = bubbleGo.GetComponent<RectTransform>();
            bubble.anchorMin = new Vector2(0.5f, 0f);
            bubble.anchorMax = new Vector2(0.5f, 0f);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubble.sizeDelta = new Vector2(760f, 150f);
            bubble.anchoredPosition = new Vector2(0f, 70f);
            bubbleBackground = bubbleGo.GetComponent<Image>();
            bubbleBackground.color = new Color(0.05f, 0.05f, 0.08f, 0.9f);
            bubbleBackground.raycastTarget = false;

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(bubble, false);
            bubbleText = textGo.GetComponent<TMP_Text>();
            RectTransform textRect = textGo.GetComponent<RectTransform>();
            Stretch(textRect);
            textRect.offsetMin = new Vector2(24f, 18f);
            textRect.offsetMax = new Vector2(-24f, -18f);
            bubbleText.color = Color.white;
            bubbleText.fontSize = 32f;
            bubbleText.alignment = TextAlignmentOptions.Center;
            bubbleText.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null) bubbleText.font = TMP_Settings.defaultFontAsset;
            bubble.gameObject.SetActive(false);
            SetFramesVisible(false);
            SetDim(false);
        }

        private Image CreateImage(string name, Transform parent, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private Image CreateFrame(string name)
        {
            Image image = CreateImage(name, canvas.transform, new Color(1f, 0.86f, 0.35f, 0.95f), false);
            image.gameObject.SetActive(false);
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void ApplyAccessibility()
        {
            if (frameTop == null) return;
            Color frame = accessibilityMode ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 0.86f, 0.35f, 0.95f);
            frameTop.color = frame; frameBottom.color = frame; frameLeft.color = frame; frameRight.color = frame;
            if (pointer != null) pointer.color = accessibilityMode ? Color.white : new Color(1f, 0.86f, 0.35f, 1f);
            if (bubbleBackground != null) bubbleBackground.color = accessibilityMode ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.05f, 0.05f, 0.08f, 0.9f);
            if (bubbleText != null) bubbleText.fontSize = accessibilityMode ? 36f : 32f;
            if (accessibilityMode) KillPulse();
            else if (pointer != null && pointer.gameObject.activeSelf) StartPulse();
        }

        public void SetInputBlocked(bool blocked)
        {
            EnsureBuilt();
            InputBlocked = blocked;
            SetDim(blocked || target != null);
            if (dim != null) dim.raycastTarget = blocked;
            if (canvas != null) canvas.gameObject.SetActive(blocked || target != null || (bubble != null && bubble.gameObject.activeSelf));
        }

        public void SetDim(bool visible)
        {
            if (dim != null) dim.color = new Color(0f, 0f, 0f, visible ? (accessibilityMode ? 0.75f : 0.55f) : 0f);
        }

        public void HideHighlight()
        {
            target = null;
            LastGuidanceText = null;
            SetFramesVisible(false);
            KillPulse();
            if (pointer != null) pointer.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
            SetDim(InputBlocked);
        }

        public void ShowHighlight(RectTransform targetRect, string text)
        {
            EnsureBuilt();
            target = targetRect;
            LastGuidanceText = text ?? string.Empty;
            ConfigureCanvasForTarget(target);
            bool hasText = !string.IsNullOrWhiteSpace(text);
            if (bubbleText != null) bubbleText.text = text ?? string.Empty;
            if (bubble != null) bubble.gameObject.SetActive(hasText || accessibilityMode);
            bool hasTarget = target != null && target.gameObject.activeInHierarchy;
            SetFramesVisible(hasTarget);
            SetDim(hasTarget || hasText);
            if (dim != null) dim.raycastTarget = InputBlocked;
            if (pointer != null) pointer.gameObject.SetActive(hasTarget && pointerEnabled);
            ApplySafeArea();
            PlaceBubble();
            UpdateFrame();
            if (hasTarget && pointerEnabled && animationEnabled && !accessibilityMode) StartPulse();
            else KillPulse();
            if (canvas != null) canvas.gameObject.SetActive(true);
        }

        private void ConfigureCanvasForTarget(RectTransform targetRect)
        {
            Canvas host = targetRect == null ? null : targetRect.GetComponentInParent<Canvas>();
            if (host == null || host == canvas) return;
            canvas.renderMode = host.renderMode;
            canvas.worldCamera = host.worldCamera != null ? host.worldCamera : Camera.main;
            canvas.planeDistance = host.planeDistance;
            canvas.sortingLayerID = host.sortingLayerID;
            canvas.sortingOrder = host.sortingOrder + 100;
            CanvasScaler hostScaler = host.GetComponent<CanvasScaler>();
            if (hostScaler != null && scaler != null)
            {
                scaler.uiScaleMode = hostScaler.uiScaleMode;
                scaler.referenceResolution = hostScaler.referenceResolution;
                scaler.screenMatchMode = hostScaler.screenMatchMode;
                scaler.matchWidthOrHeight = hostScaler.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = hostScaler.referencePixelsPerUnit;
            }
        }

        private void StartPulse()
        {
            KillPulse();
            if (pointer == null || !pointer.gameObject.activeSelf) return;
            PlayerSettingsSystem settings = GameKitRuntime.Service<PlayerSettingsSystem>();
            if (settings != null && settings.ReducedMotion) return;
            if (!Application.isPlaying) return;
            try
            {
                pulseTween = pointer.rectTransform.DOScale(new Vector3(1.2f, 1.2f, 1f), 0.55f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine)
                    .SetUpdate(true);
            }
            catch (Exception) { pulseTween = null; }
        }

        private void KillPulse()
        {
            if (pulseTween != null && pulseTween.IsActive()) pulseTween.Kill();
            pulseTween = null;
            if (pointer != null) pointer.rectTransform.localScale = Vector3.one;
        }

        private void SetFramesVisible(bool visible)
        {
            if (frameTop == null) return;
            frameTop.gameObject.SetActive(visible);
            frameBottom.gameObject.SetActive(visible);
            frameLeft.gameObject.SetActive(visible);
            frameRight.gameObject.SetActive(visible);
        }

        private void ApplySafeArea()
        {
            if (safeRoot == null) return;
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0)
            {
                Stretch(safeRoot);
                return;
            }
            Rect safe = Screen.safeArea;
            if (safe.width <= 0f || safe.height <= 0f)
            {
                Stretch(safeRoot);
                return;
            }
            safeRoot.anchorMin = new Vector2(safe.xMin / width, safe.yMin / height);
            safeRoot.anchorMax = new Vector2(safe.xMax / width, safe.yMax / height);
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
            lastScreenWidth = width;
            lastScreenHeight = height;
        }

        private void LateUpdate()
        {
            if (safeRoot != null && (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)) ApplySafeArea();
            if (target == null) { SetFramesVisible(false); return; }
            if (!target.gameObject.activeInHierarchy) { SetFramesVisible(false); if (pointer != null) pointer.gameObject.SetActive(false); return; }
            UpdateFrame();
        }

        private void OnDisable() { KillPulse(); }
        private void OnDestroy() { KillPulse(); }

        private void UpdateFrame()
        {
            if (target == null || canvas == null || frameTop == null) return;
            RectTransform canvasRect = canvas.transform as RectTransform;
            if (canvasRect == null) return;
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min, max;
            if (!TryToCanvas(canvasRect, corners[0], out min)) return;
            Vector2 topRight;
            if (!TryToCanvas(canvasRect, corners[2], out topRight)) return;
            max = topRight;
            if (max.x < min.x) { float tmp = min.x; min.x = max.x; max.x = tmp; }
            if (max.y < min.y) { float tmp = min.y; min.y = max.y; max.y = tmp; }
            min -= new Vector2(8f, 8f);
            max += new Vector2(8f, 8f);
            float thickness = accessibilityMode ? 8f : 5f;
            SetRect(frameTop.rectTransform, new Vector2(min.x, max.y - thickness), new Vector2(max.x, max.y));
            SetRect(frameBottom.rectTransform, new Vector2(min.x, min.y), new Vector2(max.x, min.y + thickness));
            SetRect(frameLeft.rectTransform, new Vector2(min.x, min.y), new Vector2(min.x + thickness, max.y));
            SetRect(frameRight.rectTransform, new Vector2(max.x - thickness, min.y), new Vector2(max.x, max.y));
            if (pointer != null && pointer.gameObject.activeSelf)
            {
                Rect canvasBounds = canvasRect.rect;
                float px = Mathf.Clamp((min.x + max.x) * 0.5f, canvasBounds.xMin + 16f, canvasBounds.xMax - 16f);
                float py = Mathf.Clamp(min.y - 22f, canvasBounds.yMin + 16f, canvasBounds.yMax - 16f);
                pointer.rectTransform.anchoredPosition = new Vector2(px, py);
                pointer.transform.SetAsLastSibling();
            }
            if (min.x > -10000f && max.x < 10000f)
            {
                frameTop.transform.SetAsLastSibling();
                frameBottom.transform.SetAsLastSibling();
                frameLeft.transform.SetAsLastSibling();
                frameRight.transform.SetAsLastSibling();
                if (pointer != null && pointer.gameObject.activeSelf) pointer.transform.SetAsLastSibling();
                if (bubble != null && bubble.gameObject.activeSelf) bubble.SetAsLastSibling();
            }
        }

        private static bool TryToCanvas(RectTransform canvasRect, Vector3 worldPoint, out Vector2 local)
        {
            Canvas owner = canvasRect.GetComponentInParent<Canvas>();
            Camera camera = owner != null && owner.renderMode != RenderMode.ScreenSpaceOverlay
                ? owner.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, RectTransformUtility.WorldToScreenPoint(camera, worldPoint), camera, out local);
        }

        private static void SetRect(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = min;
            rect.sizeDelta = max - min;
        }

        private void PlaceBubble()
        {
            if (bubble == null || canvas == null) return;
            // Bubble stays inside the safe area; target is framed independently in canvas space.
            bubble.anchorMin = new Vector2(0.5f, 0f);
            bubble.anchorMax = new Vector2(0.5f, 0f);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubble.anchoredPosition = new Vector2(0f, 70f);
        }

        public void Cleanup()
        {
            KillPulse();
            HideHighlight();
            SetInputBlocked(false);
            if (pointer != null) pointer.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
            if (canvas != null) canvas.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Step-based tutorial runner with events/actions, target highlight, input blocking and versioned
    /// persistence. Missing targets never block progress. All overlays are cleaned up on cancel/destroy.
    /// </summary>
    public sealed class TutorialSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "tutorial";
        public const int CurrentSchemaVersion = 2;

        [SerializeField] private TutorialDefinition definition;
        private TutorialState state = new TutorialState();
        private readonly Dictionary<string, Action> actions = new Dictionary<string, Action>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<bool>> conditions = new Dictionary<string, Func<bool>>(StringComparer.Ordinal);
        private TutorialGuidanceOverlay overlay;
        private bool paused;
        private bool sceneHooked;
        private int transitionDepth;
        private const int MaxAutomaticTransitions = 256;

        public string SaveKey { get { return Key; } }
        public TutorialDefinition Definition { get { return definition; } }
        public TutorialState State { get { return state; } }
        public bool IsActive { get { return state.active && !state.completed && !paused; } }
        public bool IsPaused { get { return paused; } }
        public bool IsCompleted { get { return state.completed; } }
        public bool IsSkipped { get { return state.skipped; } }
        public bool IsInputBlocked { get { return overlay != null && overlay.InputBlocked; } }
        public TutorialGuidanceOverlay GuidanceOverlay { get { EnsureOverlay(); return overlay; } }
        public TutorialStep CurrentStep { get; private set; }
        public int CurrentStepIndex { get { return state.currentStep; } }
        public string LastDiagnostic { get; private set; }
        public string LastRestoreError { get; private set; }
        public event Action<TutorialStep, int> StepStarted;
        public event Action<TutorialStep> StepConditionSkipped;
        public event Action Completed;
        public event Action Skipped;
        public event Action<bool> InputBlockChanged;
        public event Action<string> Diagnostic;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            HookScene();
        }

        private void OnDisable()
        {
            if (overlay != null) overlay.Cleanup();
            SetInputBlocked(false);
        }

        private void OnDestroy()
        {
            UnhookScene();
            CleanupOverlay();
            if (overlay != null)
            {
                if (Application.isPlaying) Destroy(overlay.gameObject); else DestroyImmediate(overlay.gameObject);
                overlay = null;
            }
            TutorialTargetRegistry.Clear();
        }

        private void HookScene()
        {
            if (sceneHooked) return;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            sceneHooked = true;
        }

        private void UnhookScene()
        {
            if (!sceneHooked) return;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            sceneHooked = false;
        }

        /// <summary>
        /// Scene unload policy: registered targets are invalidated, overlays are hidden and input blocking is
        /// released immediately. Tutorial progress is kept so the next scene can resume the same step safely.
        /// </summary>
        public void HandleSceneUnloaded(Scene scene)
        {
            TutorialTargetRegistry.Clear();
            if (overlay != null) overlay.HideHighlight();
            SetInputBlocked(false);
        }

        /// <summary>Scene loaded policy: an active tutorial re-enters its current step and re-resolves targets.</summary>
        public void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!state.active || state.completed || paused || definition == null) return;
            TutorialStep step = ResolveStep(definition, state.currentStepId, state.currentStep);
            if (step == null) { Cancel(); return; }
            EnterStep(definition, IndexOf(definition, step), false);
        }

        public void SetDefinition(TutorialDefinition value)
        {
            definition = value;
            CurrentStep = null;
            if (value != null && state != null && state.active && !state.completed)
            {
                TutorialStep step = ResolveStep(value, state.currentStepId, state.currentStep);
                if (step != null) EnterStep(value, IndexOf(value, step), true);
            }
        }

        public void RegisterAction(string actionId, Action handler)
        {
            if (string.IsNullOrWhiteSpace(actionId) || handler == null) return;
            actions[actionId] = handler;
        }

        public void UnregisterAction(string actionId)
        {
            if (!string.IsNullOrWhiteSpace(actionId)) actions.Remove(actionId);
        }

        public void RegisterCondition(string conditionId, Func<bool> condition)
        {
            if (string.IsNullOrWhiteSpace(conditionId) || condition == null) return;
            conditions[conditionId] = condition;
        }

        public void UnregisterCondition(string conditionId)
        {
            if (!string.IsNullOrWhiteSpace(conditionId)) conditions.Remove(conditionId);
        }

        private bool EvaluateCondition(string conditionId)
        {
            Func<bool> condition;
            if (!conditions.TryGetValue(conditionId, out condition) || condition == null)
            {
                RecordDiagnostic("Tutorial condition '" + conditionId + "' is not registered; treating as false.");
                return false;
            }
            try { return condition(); }
            catch (Exception exception)
            {
                RecordDiagnostic("Tutorial condition '" + conditionId + "' failed: " + exception.Message);
                return false;
            }
        }

        public bool StartIfNeeded()
        {
            if (definition == null || definition.steps == null || definition.steps.Count == 0) return false;
            if (state.completed && definition.showOnce) return false;
            if (state.active && !state.completed)
            {
                TutorialStep resume = ResolveStep(definition, state.currentStepId, state.currentStep);
                if (resume != null) { EnterStep(definition, IndexOf(definition, resume), false); return true; }
            }
            if (definition.showOnce && state.skipped) return false;
            state.active = true;
            state.completed = false;
            state.skipped = false;
            state.currentStepId = null;
            state.currentStep = 0;
            TutorialStep first = FindStartStep(definition);
            if (first == null) return false;
            int index = IndexOf(definition, first);
            EnterStep(definition, index, true);
            return true;
        }

        private static TutorialStep FindStartStep(TutorialDefinition def)
        {
            if (def == null || def.steps == null || def.steps.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(def.startStepId))
            {
                for (int i = 0; i < def.steps.Count; i++)
                    if (def.steps[i] != null && string.Equals(def.steps[i].id, def.startStepId, StringComparison.Ordinal)) return def.steps[i];
            }
            return def.steps[0];
        }

        private static TutorialStep ResolveStep(TutorialDefinition def, string id, int index)
        {
            if (def == null || def.steps == null || def.steps.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(id))
                for (int i = 0; i < def.steps.Count; i++)
                    if (def.steps[i] != null && string.Equals(def.steps[i].id, id, StringComparison.Ordinal)) return def.steps[i];
            if (index >= 0 && index < def.steps.Count) return def.steps[index];
            return null;
        }

        private static int IndexOf(TutorialDefinition def, TutorialStep step)
        {
            if (def == null || def.steps == null || step == null) return -1;
            for (int i = 0; i < def.steps.Count; i++) if (ReferenceEquals(def.steps[i], step)) return i;
            return -1;
        }

        private TutorialGuidanceOverlay EnsureOverlay()
        {
            if (overlay == null)
            {
                GameObject go = new GameObject("TutorialGuidanceOverlay");
                go.transform.SetParent(transform, false);
                overlay = go.AddComponent<TutorialGuidanceOverlay>();
            }
            overlay.EnsureBuilt();
            return overlay;
        }

        private void EnterStep(TutorialDefinition def, int index, bool executeCommands)
        {
            if (transitionDepth >= MaxAutomaticTransitions)
            {
                RecordDiagnostic("Tutorial exceeded the automatic step transition limit; cancelling to avoid a loop.");
                Cancel();
                return;
            }
            transitionDepth++;
            try
            {
                EnterStepCore(def, index, executeCommands);
            }
            catch (Exception exception)
            {
                RecordDiagnostic("Tutorial step failed unexpectedly: " + exception.Message);
                state.active = false;
                paused = false;
                CurrentStep = null;
                CleanupOverlay();
            }
            finally
            {
                transitionDepth--;
            }
        }

        private void EnterStepCore(TutorialDefinition def, int index, bool executeCommands)
        {
            if (def == null || index < 0 || index >= def.steps.Count) { Finish(); return; }
            TutorialStep step = def.steps[index];
            if (step == null) { Finish(); return; }
            LastDiagnostic = string.Empty;
            if (!string.IsNullOrWhiteSpace(step.conditionId) && !EvaluateCondition(step.conditionId))
            {
                state.currentStep = index;
                state.currentStepId = step.id;
                RecordDiagnostic("Tutorial step '" + step.id + "' condition '" + step.conditionId + "' was not met; skipping"
                    + (step.optional ? " optional" : string.Empty) + " step.");
                try { if (StepConditionSkipped != null) StepConditionSkipped(step); }
                catch (Exception exception)
                {
                    RecordDiagnostic("Tutorial StepConditionSkipped handler failed: " + exception.Message);
                    Cancel();
                    return;
                }
                RouteFromStep(step, executeCommands);
                return;
            }

            CurrentStep = step;
            state.currentStep = index;
            state.currentStepId = step.id;
            state.active = true;
            paused = false;

            string text = ResolveText(step);
            RectTransform target = null;
            bool hasTargetId = !string.IsNullOrWhiteSpace(step.targetId);
            bool wantHighlight = step.stepType == TutorialStepType.Highlight || hasTargetId;
            if (wantHighlight && hasTargetId)
            {
                target = TutorialTargetRegistry.Find(step.targetId);
                if (target == null)
                    RecordDiagnostic("Tutorial target '" + step.targetId + "' is missing; continuing without highlight.");
            }

            bool block = step.blocksInput || step.stepType == TutorialStepType.BlockInput;
            // A step bound to a missing scene target must not leave input trapped; keep progress possible.
            if (hasTargetId && target == null) block = false;
            SetInputBlocked(block);

            if (wantHighlight && hasTargetId && target != null)
            {
                EnsureOverlay().ShowHighlight(target, text);
            }
            else if (wantHighlight && hasTargetId && target == null)
            {
                if (overlay != null) overlay.HideHighlight();
            }
            else if ((step.stepType == TutorialStepType.Message || step.stepType == TutorialStepType.BlockInput) && !string.IsNullOrWhiteSpace(text))
            {
                EnsureOverlay().ShowHighlight(null, text);
            }
            else if (overlay != null)
            {
                overlay.HideHighlight();
            }

            try { if (StepStarted != null) StepStarted(step, index); }
            catch (Exception exception)
            {
                RecordDiagnostic("Tutorial StepStarted handler failed: " + exception.Message);
                Cancel();
                return;
            }

            if (step.stepType == TutorialStepType.Complete)
            {
                Finish();
                return;
            }
            if (step.stepType == TutorialStepType.ExecuteAction && executeCommands)
            {
                Action handler;
                if (!string.IsNullOrWhiteSpace(step.actionId) && actions.TryGetValue(step.actionId, out handler))
                {
                    try { handler(); }
                    catch (Exception exception) { RecordDiagnostic("Tutorial action '" + step.actionId + "' failed: " + exception.Message); }
                }
                else if (!string.IsNullOrWhiteSpace(step.actionId))
                {
                    RecordDiagnostic("Tutorial action '" + step.actionId + "' is not registered.");
                }
                RouteFromStep(step, executeCommands);
            }
        }

        private string ResolveText(TutorialStep step)
        {
            LocalizationManager localization = GetService<LocalizationManager>();
            string body = step.bodyKey;
            string title = step.titleKey;
            if (localization != null)
            {
                if (!string.IsNullOrWhiteSpace(body)) body = localization.Get(body, body);
                if (!string.IsNullOrWhiteSpace(title)) title = localization.Get(title, title);
            }
            if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(body)) return title + "\n" + body;
            return string.IsNullOrWhiteSpace(body) ? title : body;
        }

        private void AdvanceAfterAutomaticStep()
        {
            if (definition == null || CurrentStep == null) return;
            RouteFromStep(CurrentStep, true);
        }

        private void RouteFromStep(TutorialStep step, bool executeCommands)
        {
            if (definition == null || step == null) return;
            if (step.branches != null)
            {
                for (int i = 0; i < step.branches.Count; i++)
                {
                    TutorialBranch branch = step.branches[i];
                    if (branch == null || string.IsNullOrWhiteSpace(branch.conditionId)) continue;
                    if (!EvaluateCondition(branch.conditionId)) continue;
                    TutorialStep branchTarget = ResolveStep(definition, branch.nextStepId, -1);
                    if (branchTarget != null)
                    {
                        EnterStep(definition, IndexOf(definition, branchTarget), executeCommands);
                        return;
                    }
                    RecordDiagnostic("Tutorial branch target '" + branch.nextStepId + "' from step '" + step.id + "' is missing.");
                }
            }
            if (!string.IsNullOrWhiteSpace(step.nextStepId))
            {
                TutorialStep next = ResolveStep(definition, step.nextStepId, -1);
                if (next != null) EnterStep(definition, IndexOf(definition, next), executeCommands);
                else { RecordDiagnostic("Tutorial next step '" + step.nextStepId + "' is missing; finishing."); Finish(); }
            }
            else
            {
                int index = state.currentStep + 1;
                if (index >= definition.steps.Count) Finish();
                else EnterStep(definition, index, executeCommands);
            }
        }

        public void Next()
        {
            if (definition == null || CurrentStep == null || !state.active || paused) return;
            if (!CurrentStep.skippable && CurrentStep.stepType != TutorialStepType.Message)
            {
                RecordDiagnostic("Current tutorial step is waiting for '" + (CurrentStep.eventId ?? CurrentStep.actionId ?? CurrentStep.stepType.ToString()) + "'.");
                return;
            }
            AdvanceAfterAutomaticStep();
        }

        public void Skip()
        {
            if (definition == null || state.completed) return;
            if (definition.allowSkip == false) { RecordDiagnostic("Tutorial cannot be skipped by configuration."); return; }
            if (CurrentStep != null && !CurrentStep.skippable) { RecordDiagnostic("Current tutorial step cannot be skipped."); return; }
            state.skipped = true;
            state.completed = true;
            state.active = false;
            CleanupOverlay();
            try { if (Skipped != null) Skipped(); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] Tutorial Skipped handler failed: " + exception.Message); }
            try { if (Completed != null) Completed(); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] Tutorial Completed handler failed: " + exception.Message); }
        }

        public void NotifyEvent(string eventId)
        {
            if (!state.active || paused || definition == null || CurrentStep == null || string.IsNullOrWhiteSpace(eventId)) return;
            if ((CurrentStep.stepType == TutorialStepType.WaitForEvent || CurrentStep.stepType == TutorialStepType.Highlight || CurrentStep.stepType == TutorialStepType.BlockInput) &&
                string.Equals(CurrentStep.eventId, eventId, StringComparison.Ordinal))
            {
                AdvanceAfterAutomaticStep();
            }
        }

        public void NotifyAction(string actionId)
        {
            if (!state.active || paused || definition == null || CurrentStep == null || string.IsNullOrWhiteSpace(actionId)) return;
            if (CurrentStep.stepType == TutorialStepType.WaitForAction && string.Equals(CurrentStep.actionId, actionId, StringComparison.Ordinal))
                AdvanceAfterAutomaticStep();
        }

        public void Pause()
        {
            if (!state.active || state.completed || paused) return;
            paused = true;
            CleanupOverlay();
        }

        public void Resume()
        {
            if (!paused || definition == null) return;
            if (state.completed) { paused = false; return; }
            TutorialStep step = ResolveStep(definition, state.currentStepId, state.currentStep);
            if (step == null) { paused = false; state.active = false; CleanupOverlay(); return; }
            EnterStep(definition, IndexOf(definition, step), false);
        }

        public void Restart()
        {
            if (definition == null) return;
            state = new TutorialState();
            CurrentStep = null;
            CleanupOverlay();
            StartIfNeeded();
        }

        public void Cancel()
        {
            state.active = false;
            paused = false;
            CurrentStep = null;
            CleanupOverlay();
        }

        private void Finish()
        {
            state.active = false;
            state.completed = true;
            CurrentStep = null;
            state.currentStepId = string.Empty;
            CleanupOverlay();
            try { if (Completed != null) Completed(); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] Tutorial Completed handler failed: " + exception.Message); }
        }

        private void CleanupOverlay()
        {
            SetInputBlocked(false);
            if (overlay != null) overlay.Cleanup();
        }

        private void SetInputBlocked(bool blocked)
        {
            if (blocked) EnsureOverlay().SetInputBlocked(true);
            else if (overlay != null) overlay.SetInputBlocked(false);
            try { if (InputBlockChanged != null) InputBlockChanged(blocked); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] Tutorial InputBlockChanged handler failed: " + exception.Message); }
        }

        private void RecordDiagnostic(string message)
        {
            LastDiagnostic = message;
            try { if (Diagnostic != null) Diagnostic(message); }
            catch (Exception) { }
            Debug.LogWarning("[GameKit] " + message);
        }

        // ---- Persistence ----------------------------------------------------------------------

        public string CaptureJson()
        {
            state.schemaVersion = CurrentSchemaVersion;
            return JsonUtility.ToJson(state);
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            TutorialState parsed;
            return TryParseState(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            TutorialState parsed;
            string error;
            if (!TryParseState(json, out parsed, out error))
            {
                LastRestoreError = error ?? string.Empty;
                Debug.LogWarning("[GameKit] Tutorial restore rejected: " + error);
                return;
            }
            state = parsed;
            LastRestoreError = string.Empty;
            CurrentStep = null;
            if (definition != null)
            {
                if (state.currentStep < 0) state.currentStep = 0;
                if (state.currentStep >= definition.steps.Count && !state.completed)
                {
                    state.completed = true;
                    state.active = false;
                }
                if (state.completed) CleanupOverlay();
                else if (state.active)
                {
                    TutorialStep step = ResolveStep(definition, state.currentStepId, state.currentStep);
                    if (step != null) { state.currentStep = IndexOf(definition, step); state.currentStepId = step.id; }
                    else { state.active = false; CleanupOverlay(); }
                }
            }
        }

        private static bool TryParseState(string json, out TutorialState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "Tutorial save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<TutorialState>(json); }
            catch (Exception exception) { error = "Tutorial save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "Tutorial save is empty."; return false; }
            if (parsed.schemaVersion < 0 || parsed.schemaVersion > CurrentSchemaVersion)
            { error = "Tutorial save schema version " + parsed.schemaVersion + " is not supported."; parsed = null; return false; }
            if (parsed.currentStep < 0) parsed.currentStep = 0;
            parsed.schemaVersion = CurrentSchemaVersion;
            return true;
        }
    }
}
