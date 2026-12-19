using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    public enum SceneLoadMode { Single, Additive }
    public enum SceneLoadStatus { Loaded, Busy, Cancelled, Failed, InvalidRequest }

    [Serializable]
    public sealed class SceneRegistryEntry
    {
        public string id;
        public string scenePath;
        public SceneLoadMode mode = SceneLoadMode.Single;
    }

    /// <summary>Minimal async scene operation abstraction so loading can be tested without Play Mode.</summary>
    public interface ISceneLoadOperation
    {
        bool IsDone { get; }
        float Progress { get; }
        bool AllowSceneActivation { get; set; }
        bool TryCancel();
    }

    /// <summary>Scene loading backend. The default backend wraps Unity SceneManager.LoadSceneAsync.</summary>
    public interface ISceneLoadBackend
    {
        bool CanLoad(string path);
        ISceneLoadOperation LoadAsync(string path, SceneLoadMode mode);
    }

    public static class SceneRegistryValidator
    {
        public static List<ValidationIssue> Validate(SceneRegistry registry, Func<string, bool> sceneExists)
        {
            var issues = new List<ValidationIssue>();
            if (registry == null) { issues.Add(new ValidationIssue { code = "missing_registry", message = "Scene registry is missing." }); return issues; }
            if (registry.scenes == null) { issues.Add(new ValidationIssue { code = "missing_scenes", message = "Scene registry has no scenes list." }); return issues; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var paths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < registry.scenes.Count; i++)
            {
                SceneRegistryEntry entry = registry.scenes[i];
                if (entry == null) { issues.Add(new ValidationIssue { code = "null_scene", message = "Scene registry entry " + i + " is null." }); continue; }
                string label = string.IsNullOrWhiteSpace(entry.id) ? "<missing>" : entry.id;
                if (string.IsNullOrWhiteSpace(entry.id)) issues.Add(new ValidationIssue { code = "invalid_scene_id", message = "Scene registry entry " + i + " needs an id." });
                else if (!ids.Add(entry.id)) issues.Add(new ValidationIssue { code = "duplicate_scene_id", message = "Scene registry has duplicate id '" + entry.id + "'.", assetId = entry.id });
                if (string.IsNullOrWhiteSpace(entry.scenePath) || !entry.scenePath.StartsWith("Assets/", StringComparison.Ordinal) || !entry.scenePath.EndsWith(".unity", StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_scene_path", message = "Scene '" + label + "' needs an Assets/....unity path.", assetId = entry.id });
                else
                {
                    if (!paths.Add(entry.scenePath)) issues.Add(new ValidationIssue { code = "duplicate_scene_path", message = "Scene path '" + entry.scenePath + "' is listed more than once.", assetId = entry.id });
                    if (sceneExists != null && !sceneExists(entry.scenePath))
                        issues.Add(new ValidationIssue { code = "scene_not_in_build", message = "Scene '" + label + "' (" + entry.scenePath + ") is not in Build Settings.", assetId = entry.id });
                }
                if (entry.mode != SceneLoadMode.Single && entry.mode != SceneLoadMode.Additive)
                    issues.Add(new ValidationIssue { code = "invalid_scene_mode", message = "Scene '" + label + "' has an unsupported load mode.", assetId = entry.id });
            }
            return issues;
        }
    }

    [Serializable]
    public sealed class SceneLoadResult
    {
        public SceneLoadStatus status;
        public string sceneId;
        public string scenePath;
        public string error;
        public bool Success { get { return status == SceneLoadStatus.Loaded; } }
    }

    /// <summary>
    /// Unified asynchronous scene loader with registry validation, single-flight guard, cooperative
    /// cancellation, loading fade and structured results. Driven by unscaled time so pause does not freeze it.
    /// </summary>
    public sealed class GameSceneManager : GameKitServiceBehaviour
    {
        [SerializeField] private CanvasGroup transitionCanvas;
        [SerializeField] private float transitionDuration = 0.25f;
        [SerializeField] private SceneRegistry registry;

        private enum LoadPhase { Idle, FadeOut, Loading, FadeIn }

        private sealed class UnitySceneLoadOperation : ISceneLoadOperation
        {
            private readonly AsyncOperation operation;
            public UnitySceneLoadOperation(AsyncOperation value) { operation = value; }
            public bool IsDone { get { return operation.isDone; } }
            public float Progress { get { return operation.progress; } }
            public bool AllowSceneActivation { get { return operation.allowSceneActivation; } set { operation.allowSceneActivation = value; } }
            public bool TryCancel() { return false; }
        }

        private sealed class UnitySceneLoadBackend : ISceneLoadBackend
        {
            public bool CanLoad(string path)
            {
                return !string.IsNullOrWhiteSpace(path) && Application.CanStreamedLevelBeLoaded(path);
            }

            public ISceneLoadOperation LoadAsync(string path, SceneLoadMode mode)
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, mode == SceneLoadMode.Additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
                return operation == null ? null : new UnitySceneLoadOperation(operation);
            }
        }

        private readonly ISceneLoadBackend defaultBackend = new UnitySceneLoadBackend();
        private ISceneLoadBackend backend;
        private LoadPhase phase = LoadPhase.Idle;
        private ISceneLoadOperation activeOperation;
        private SceneLoadResult pendingResult;
        private Action<SceneLoadResult> activeCompleted;
        private string activeSceneId;
        private string activeScenePath;
        private SceneLoadMode activeMode;
        private bool cancelRequested;
        private float fadeFrom;
        private float fadeTarget;
        private float fadeElapsed;

        public bool IsLoading { get { return phase != LoadPhase.Idle; } }
        public SceneLoadResult LastResult { get; private set; }
        public string ActiveSceneId { get; private set; }
        public float LastProgress { get; private set; }
        internal string PhaseName { get { return phase.ToString(); } }
        public event Action<string> SceneLoaded;
        public event Action<float> LoadingProgress;
        public event Action<SceneLoadResult> LoadCompleted;
        public event Action<SceneLoadResult> LoadFailed;
        public event Action LoadingStarted;
        public event Action LoadingFinished;
        public event Action<string> SceneLoadedEvent;

        public void SetRegistry(SceneRegistry value) { registry = value; }
        public SceneRegistry Registry { get { return registry; } }

        public void SetBackend(ISceneLoadBackend value)
        {
            if (IsLoading) return;
            backend = value;
        }

        public ISceneLoadBackend Backend { get { return backend ?? defaultBackend; } }
        public void ConfigureTransition(CanvasGroup canvas, float duration) { transitionCanvas = canvas; transitionDuration = Mathf.Max(0f, duration); }

        private void OnDestroy()
        {
            CleanupOnDestroy();
        }

        /// <summary>Releases operation, fade tween and overlay state. Called by OnDestroy and directly by Edit Mode cleanup tests.</summary>
        internal void CleanupOnDestroy()
        {
            phase = LoadPhase.Idle;
            activeOperation = null;
            pendingResult = null;
            activeCompleted = null;
            cancelRequested = false;
            if (transitionCanvas != null)
            {
                transitionCanvas.DOKill();
                transitionCanvas.alpha = 0f;
            }
        }

        private void Update()
        {
            if (phase != LoadPhase.Idle) TickLoad(Time.unscaledDeltaTime);
        }

        /// <summary>Backward-compatible fire-and-forget API used by GameSessionManager.</summary>
        public void Load(string sceneName)
        {
            RequestLoad(sceneName, null);
        }

        public bool RequestLoad(string sceneIdOrName, Action<SceneLoadResult> completed = null)
        {
            if (IsLoading)
            {
                SceneLoadResult busy = new SceneLoadResult
                {
                    status = SceneLoadStatus.Busy,
                    sceneId = sceneIdOrName,
                    error = "A scene load is already in progress."
                };
                LastResult = busy;
                Debug.LogWarning("[GameKit] Scene load ignored because another load is active: " + sceneIdOrName);
                InvokeSafe(completed, busy, "completed");
                InvokeSafe(LoadFailed, busy, "LoadFailed");
                return false;
            }
            if (string.IsNullOrWhiteSpace(sceneIdOrName))
            {
                FinishImmediate(new SceneLoadResult { status = SceneLoadStatus.InvalidRequest, sceneId = sceneIdOrName, error = "Scene id is empty." }, completed);
                return false;
            }
            SceneRegistryEntry entry = null;
            string path = sceneIdOrName;
            SceneLoadMode mode = SceneLoadMode.Single;
            if (registry != null)
            {
                entry = registry.Find(sceneIdOrName);
                if (entry == null)
                {
                    FinishImmediate(new SceneLoadResult
                    {
                        status = SceneLoadStatus.InvalidRequest,
                        sceneId = sceneIdOrName,
                        scenePath = string.Empty,
                        error = "Scene '" + sceneIdOrName + "' is not in the Scene Registry."
                    }, completed);
                    return false;
                }
                path = entry.scenePath;
                mode = entry.mode;
            }
            bool canLoad = false;
            try { canLoad = Backend.CanLoad(path); }
            catch (Exception exception)
            {
                FinishImmediate(new SceneLoadResult
                {
                    status = SceneLoadStatus.Failed,
                    sceneId = sceneIdOrName,
                    scenePath = path,
                    error = "Scene availability check failed: " + exception.Message
                }, completed);
                return false;
            }
            if (!canLoad)
            {
                FinishImmediate(new SceneLoadResult
                {
                    status = SceneLoadStatus.InvalidRequest,
                    sceneId = sceneIdOrName,
                    scenePath = path,
                    error = "Scene '" + path + "' is not in Build Settings or the scene registry."
                }, completed);
                return false;
            }
            activeSceneId = entry != null ? entry.id : sceneIdOrName;
            activeScenePath = path;
            activeMode = mode;
            activeCompleted = completed;
            ActiveSceneId = activeSceneId;
            LastResult = null;
            LastProgress = 0f;
            cancelRequested = false;
            InvokeSafe(LoadingStarted, "LoadingStarted");
            if (transitionCanvas != null && transitionDuration > 0f)
            {
                phase = LoadPhase.FadeOut;
                fadeFrom = transitionCanvas.alpha;
                fadeTarget = 1f;
                fadeElapsed = 0f;
            }
            else
            {
                if (transitionCanvas != null) transitionCanvas.alpha = 1f;
                StartOperation();
            }
            return true;
        }

        private void StartOperation()
        {
            try
            {
                activeOperation = Backend.LoadAsync(activeScenePath, activeMode);
            }
            catch (Exception exception)
            {
                BeginFinish(new SceneLoadResult
                {
                    status = SceneLoadStatus.Failed,
                    sceneId = activeSceneId,
                    scenePath = activeScenePath,
                    error = exception.Message
                });
                return;
            }
            if (activeOperation == null)
            {
                BeginFinish(new SceneLoadResult
                {
                    status = SceneLoadStatus.Failed,
                    sceneId = activeSceneId,
                    scenePath = activeScenePath,
                    error = "Scene backend returned no async operation."
                });
                return;
            }
            phase = LoadPhase.Loading;
        }

        /// <summary>Advance loading by unscaled delta time. Update() calls this in Play Mode; tests drive it directly.</summary>
        internal void TickLoad(float unscaledDeltaTime)
        {
            if (phase == LoadPhase.Idle) return;
            float delta = unscaledDeltaTime > 0f && !float.IsNaN(unscaledDeltaTime) && !float.IsInfinity(unscaledDeltaTime) ? unscaledDeltaTime : 0f;
            if (phase == LoadPhase.FadeOut || phase == LoadPhase.FadeIn)
            {
                if (transitionCanvas == null || transitionDuration <= 0f)
                {
                    if (transitionCanvas != null) transitionCanvas.alpha = fadeTarget;
                    AdvanceFadeCompleted();
                    return;
                }
                fadeElapsed += delta;
                float t = Mathf.Clamp01(fadeElapsed / transitionDuration);
                transitionCanvas.alpha = Mathf.Lerp(fadeFrom, fadeTarget, t);
                if (t >= 1f) AdvanceFadeCompleted();
                return;
            }
            if (phase == LoadPhase.Loading) AdvanceLoading();
        }

        private void AdvanceFadeCompleted()
        {
            if (phase == LoadPhase.FadeOut)
            {
                if (cancelRequested)
                {
                    cancelRequested = false;
                    BeginFinish(new SceneLoadResult
                    {
                        status = SceneLoadStatus.Cancelled,
                        sceneId = activeSceneId,
                        scenePath = activeScenePath,
                        error = "Load cancelled before scene operation started."
                    });
                    return;
                }
                StartOperation();
                return;
            }
            if (phase == LoadPhase.FadeIn)
            {
                FinalizePending();
            }
        }

        private void AdvanceLoading()
        {
            if (activeOperation == null)
            {
                BeginFinish(new SceneLoadResult
                {
                    status = SceneLoadStatus.Failed,
                    sceneId = activeSceneId,
                    scenePath = activeScenePath,
                    error = "Active scene operation is missing."
                });
                return;
            }
            if (cancelRequested)
            {
                bool cancelled = false;
                try { cancelled = activeOperation.TryCancel(); }
                catch (Exception) { cancelled = false; }
                if (cancelled)
                {
                    activeOperation = null;
                    cancelRequested = false;
                    BeginFinish(new SceneLoadResult
                    {
                        status = SceneLoadStatus.Cancelled,
                        sceneId = activeSceneId,
                        scenePath = activeScenePath,
                        error = "Load cancelled by backend."
                    });
                    return;
                }
            }
            bool done;
            float progress;
            try
            {
                progress = Mathf.Clamp01(activeOperation.Progress / 0.9f);
                if (!Mathf.Approximately(progress, LastProgress))
                {
                    LastProgress = progress;
                    InvokeSafe(LoadingProgress, progress, "LoadingProgress");
                }
                done = activeOperation.IsDone;
            }
            catch (Exception exception)
            {
                activeOperation = null;
                BeginFinish(new SceneLoadResult
                {
                    status = SceneLoadStatus.Failed,
                    sceneId = activeSceneId,
                    scenePath = activeScenePath,
                    error = "Scene progress failed: " + exception.Message
                });
                return;
            }
            if (!done) return;
            LastProgress = 1f;
            if (activeOperation.AllowSceneActivation == false && cancelRequested)
            {
                cancelRequested = false;
                activeOperation = null;
                BeginFinish(new SceneLoadResult
                {
                    status = SceneLoadStatus.Cancelled,
                    sceneId = activeSceneId,
                    scenePath = activeScenePath,
                    error = "Load cancelled before scene activation."
                });
                return;
            }
            bool cancelledResult = cancelRequested;
            cancelRequested = false;
            activeOperation = null;
            BeginFinish(new SceneLoadResult
            {
                status = cancelledResult ? SceneLoadStatus.Cancelled : SceneLoadStatus.Loaded,
                sceneId = activeSceneId,
                scenePath = activeScenePath,
                error = cancelledResult ? "Load cancelled after scene finished loading." : string.Empty
            });
        }

        private void BeginFinish(SceneLoadResult result)
        {
            pendingResult = result;
            if (transitionCanvas != null && transitionDuration > 0f)
            {
                phase = LoadPhase.FadeIn;
                fadeFrom = transitionCanvas.alpha;
                fadeTarget = 0f;
                fadeElapsed = 0f;
            }
            else
            {
                if (transitionCanvas != null) transitionCanvas.alpha = 0f;
                FinalizePending();
            }
        }

        private void FinalizePending()
        {
            SceneLoadResult result = pendingResult;
            Action<SceneLoadResult> completed = activeCompleted;
            pendingResult = null;
            activeCompleted = null;
            activeOperation = null;
            cancelRequested = false;
            phase = LoadPhase.Idle;
            if (result == null)
            {
                result = new SceneLoadResult { status = SceneLoadStatus.Failed, error = "Scene load finished without a result." };
            }
            LastResult = result;
            InvokeSafe(LoadingFinished, "LoadingFinished");
            if (result.Success)
            {
                InvokeSafe(SceneLoaded, result.sceneId, "SceneLoaded");
                InvokeSafe(SceneLoadedEvent, result.sceneId, "SceneLoadedEvent");
            }
            else
            {
                InvokeSafe(LoadFailed, result, "LoadFailed");
            }
            InvokeSafe(LoadCompleted, result, "LoadCompleted");
            InvokeSafe(completed, result, "completed");
        }

        private void FinishImmediate(SceneLoadResult result, Action<SceneLoadResult> completed)
        {
            LastResult = result;
            InvokeSafe(LoadFailed, result, "LoadFailed");
            InvokeSafe(LoadCompleted, result, "LoadCompleted");
            InvokeSafe(completed, result, "completed");
        }

        public void CancelLoad()
        {
            if (phase == LoadPhase.FadeOut || phase == LoadPhase.Loading) cancelRequested = true;
        }

        private static void InvokeSafe<T>(Action<T> action, T value, string label)
        {
            if (action == null) return;
            try { action(value); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] GameSceneManager " + label + " handler failed: " + exception.Message); }
        }

        private static void InvokeSafe(Action action, string label)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception exception) { Debug.LogWarning("[GameKit] GameSceneManager " + label + " handler failed: " + exception.Message); }
        }
    }
}
