using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public enum TutorialStepType { Message, Highlight, WaitForEvent, WaitForAction, ExecuteAction, BlockInput, Complete }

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
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Tutorial Definition")]
    public sealed class TutorialDefinition : ScriptableObject
    {
        public string id = "main_tutorial";
        public string startStepId;
        public bool allowSkip = true;
        public bool showOnce = true;
        public int version = 1;
        public List<TutorialStep> steps = new List<TutorialStep>();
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
            }
            if (!string.IsNullOrWhiteSpace(definition.startStepId) && !map.ContainsKey(definition.startStepId))
                issues.Add(new ValidationIssue { code = "missing_start", message = "Tutorial '" + definition.id + "' startStepId '" + definition.startStepId + "' does not exist.", assetId = definition.id });
            for (int i = 0; i < definition.steps.Count; i++)
            {
                TutorialStep step = definition.steps[i];
                if (step == null || string.IsNullOrWhiteSpace(step.nextStepId)) continue;
                if (!map.ContainsKey(step.nextStepId))
                    issues.Add(new ValidationIssue { code = "missing_next", message = "Step '" + step.id + "' points to unknown nextStepId '" + step.nextStepId + "'.", assetId = definition.id });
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
            if (map.TryGetValue(id, out step) && step != null && !string.IsNullOrWhiteSpace(step.nextStepId) && map.ContainsKey(step.nextStepId))
                Visit(step.nextStepId, map, marks, issues, tutorialId);
            marks[id] = 2;
        }
    }

    /// <summary>
    /// Runtime-created highlight and input-blocking overlay. Dims the screen, frames the registered target
    /// and blocks raycasts while the current step asks for it. All objects are cleaned up on disable/destroy.
    /// </summary>
    public sealed class TutorialGuidanceOverlay : MonoBehaviour
    {
        private Canvas canvas;
        private Image dim;
        private Image frameTop;
        private Image frameBottom;
        private Image frameLeft;
        private Image frameRight;
        private RectTransform bubble;
        private Image bubbleBackground;
        private TMP_Text bubbleText;
        private RectTransform target;

        public void EnsureBuilt()
        {
            if (canvas != null) return;
            GameObject canvasGo = new GameObject("TutorialGuidanceCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            dim = CreateImage("Dim", canvasGo.transform, new Color(0f, 0f, 0f, 0f), false);
            Stretch(dim.rectTransform);

            frameTop = CreateFrame("FrameTop");
            frameBottom = CreateFrame("FrameBottom");
            frameLeft = CreateFrame("FrameLeft");
            frameRight = CreateFrame("FrameRight");

            GameObject bubbleGo = new GameObject("Bubble", typeof(RectTransform), typeof(Image));
            bubbleGo.transform.SetParent(canvasGo.transform, false);
            bubble = bubbleGo.GetComponent<RectTransform>();
            bubble.anchorMin = new Vector2(0.5f, 0f);
            bubble.anchorMax = new Vector2(0.5f, 0f);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubble.sizeDelta = new Vector2(760f, 150f);
            bubble.anchoredPosition = new Vector2(0f, 80f);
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

        public bool InputBlocked { get; private set; }

        public void SetInputBlocked(bool blocked)
        {
            EnsureBuilt();
            InputBlocked = blocked;
            SetDim(blocked);
            if (dim != null) dim.raycastTarget = blocked;
            if (canvas != null) canvas.gameObject.SetActive(blocked || target != null || bubble.gameObject.activeSelf);
        }

        public void SetDim(bool visible)
        {
            if (dim != null) dim.color = new Color(0f, 0f, 0f, visible ? 0.55f : 0f);
        }

        public void HideHighlight()
        {
            target = null;
            SetFramesVisible(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        public void ShowHighlight(RectTransform targetRect, string text)
        {
            EnsureBuilt();
            target = targetRect;
            bool hasText = !string.IsNullOrWhiteSpace(text);
            if (bubbleText != null) bubbleText.text = text ?? string.Empty;
            if (bubble != null) bubble.gameObject.SetActive(hasText);
            bool hasTarget = target != null && target.gameObject.activeInHierarchy;
            SetFramesVisible(hasTarget);
            PlaceBubble();
            UpdateFrame();
            if (canvas != null) canvas.gameObject.SetActive(true);
        }

        private void SetFramesVisible(bool visible)
        {
            if (frameTop == null) return;
            frameTop.gameObject.SetActive(visible);
            frameBottom.gameObject.SetActive(visible);
            frameLeft.gameObject.SetActive(visible);
            frameRight.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (target == null) { SetFramesVisible(false); return; }
            if (!target.gameObject.activeInHierarchy) { SetFramesVisible(false); return; }
            UpdateFrame();
        }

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
            float thickness = 5f;
            SetRect(frameTop.rectTransform, new Vector2(min.x, max.y - thickness), new Vector2(max.x, max.y));
            SetRect(frameBottom.rectTransform, new Vector2(min.x, min.y), new Vector2(max.x, min.y + thickness));
            SetRect(frameLeft.rectTransform, new Vector2(min.x, min.y), new Vector2(min.x + thickness, max.y));
            SetRect(frameRight.rectTransform, new Vector2(max.x - thickness, min.y), new Vector2(max.x, max.y));
            if (min.x > -10000f && max.x < 10000f)
            {
                frameTop.transform.SetAsLastSibling();
                frameBottom.transform.SetAsLastSibling();
                frameLeft.transform.SetAsLastSibling();
                frameRight.transform.SetAsLastSibling();
                if (bubble != null && bubble.gameObject.activeSelf) bubble.SetAsLastSibling();
            }
        }

        private static bool TryToCanvas(RectTransform canvasRect, Vector3 worldPoint, out Vector2 local)
        {
            Camera camera = canvasRect.GetComponentInParent<Canvas>() != null && canvasRect.GetComponentInParent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay
                ? null : Camera.main;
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
            if (bubble == null || target == null || canvas == null) return;
            // Keep the bubble anchored to the bottom safe area. If the target is large, the bubble sits above it when possible.
            bubble.anchorMin = new Vector2(0.5f, 0f);
            bubble.anchorMax = new Vector2(0.5f, 0f);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubble.anchoredPosition = new Vector2(0f, 70f);
        }

        public void Cleanup()
        {
            HideHighlight();
            SetInputBlocked(false);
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
        private TutorialGuidanceOverlay overlay;
        private bool paused;
        private bool sceneHooked;

        public string SaveKey { get { return Key; } }
        public TutorialDefinition Definition { get { return definition; } }
        public TutorialState State { get { return state; } }
        public bool IsActive { get { return state.active && !state.completed && !paused; } }
        public bool IsPaused { get { return paused; } }
        public bool IsCompleted { get { return state.completed; } }
        public bool IsSkipped { get { return state.skipped; } }
        public bool IsInputBlocked { get { return overlay != null && overlay.InputBlocked; } }
        public TutorialStep CurrentStep { get; private set; }
        public int CurrentStepIndex { get { return state.currentStep; } }
        public string LastDiagnostic { get; private set; }
        public string LastRestoreError { get; private set; }
        public event Action<TutorialStep, int> StepStarted;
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
            sceneHooked = true;
        }

        private void UnhookScene()
        {
            if (!sceneHooked) return;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            sceneHooked = false;
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            TutorialTargetRegistry.Clear();
            if (overlay != null) overlay.HideHighlight();
            SetInputBlocked(false);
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
            if (def == null || index < 0 || index >= def.steps.Count) { Finish(); return; }
            TutorialStep step = def.steps[index];
            if (step == null) { Finish(); return; }
            CurrentStep = step;
            state.currentStep = index;
            state.currentStepId = step.id;
            state.active = true;
            paused = false;
            LastDiagnostic = string.Empty;

            bool block = step.blocksInput || step.stepType == TutorialStepType.BlockInput;
            SetInputBlocked(block);

            string text = ResolveText(step);
            bool wantHighlight = step.stepType == TutorialStepType.Highlight || !string.IsNullOrWhiteSpace(step.targetId);
            if (wantHighlight && !string.IsNullOrWhiteSpace(step.targetId))
            {
                RectTransform target = TutorialTargetRegistry.Find(step.targetId);
                if (target == null)
                {
                    RecordDiagnostic("Tutorial target '" + step.targetId + "' is missing; continuing without highlight.");
                    if (overlay != null) overlay.HideHighlight();
                }
                else
                {
                    EnsureOverlay().ShowHighlight(target, text);
                }
            }
            else if (step.stepType == TutorialStepType.Message && !string.IsNullOrWhiteSpace(text))
            {
                EnsureOverlay().ShowHighlight(null, text);
            }
            else if (overlay != null)
            {
                overlay.HideHighlight();
            }

            if (StepStarted != null) StepStarted(step, index);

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
                AdvanceAfterAutomaticStep();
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
            TutorialStep step = CurrentStep;
            if (step.nextStepId != null && step.nextStepId.Length > 0)
            {
                TutorialStep next = ResolveStep(definition, step.nextStepId, -1);
                if (next != null) EnterStep(definition, IndexOf(definition, next), true);
                else { RecordDiagnostic("Tutorial next step '" + step.nextStepId + "' is missing; finishing."); Finish(); }
            }
            else
            {
                int index = state.currentStep + 1;
                if (index >= definition.steps.Count) Finish();
                else EnterStep(definition, index, true);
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
            if (Skipped != null) Skipped();
            if (Completed != null) Completed();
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
            if (Completed != null) Completed();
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
            if (InputBlockChanged != null) InputBlockChanged(blocked);
        }

        private void RecordDiagnostic(string message)
        {
            LastDiagnostic = message;
            if (Diagnostic != null) Diagnostic(message);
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
