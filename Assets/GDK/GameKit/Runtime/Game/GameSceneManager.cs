using System;
using System.Collections;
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

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Scene Registry")]
    public sealed class SceneRegistry : ScriptableObject
    {
        public List<SceneRegistryEntry> scenes = new List<SceneRegistryEntry>();

        public SceneRegistryEntry Find(string idOrName)
        {
            if (string.IsNullOrWhiteSpace(idOrName) || scenes == null) return null;
            for (int i = 0; i < scenes.Count; i++)
            {
                SceneRegistryEntry entry = scenes[i];
                if (entry == null) continue;
                if (string.Equals(entry.id, idOrName, StringComparison.Ordinal) ||
                    string.Equals(entry.scenePath, idOrName, StringComparison.Ordinal) ||
                    string.Equals(System.IO.Path.GetFileNameWithoutExtension(entry.scenePath ?? string.Empty), idOrName, StringComparison.Ordinal))
                    return entry;
            }
            return null;
        }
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
    /// cancellation, loading fade and structured results. Uses unscaled transitions so pause does not freeze it.
    /// </summary>
    public sealed class GameSceneManager : GameKitServiceBehaviour
    {
        [SerializeField] private CanvasGroup transitionCanvas;
        [SerializeField] private float transitionDuration = 0.25f;
        [SerializeField] private SceneRegistry registry;

        private Coroutine activeLoad;
        private AsyncOperation activeOperation;
        private bool cancelRequested;
        private int transitionVersion;
        private Tween transitionTween;

        public bool IsLoading { get; private set; }
        public SceneLoadResult LastResult { get; private set; }
        public string ActiveSceneId { get; private set; }
        public event Action<string> SceneLoaded;
        public event Action<float> LoadingProgress;
        public event Action<SceneLoadResult> LoadCompleted;
        public event Action<SceneLoadResult> LoadFailed;
        public event Action LoadingStarted;
        public event Action LoadingFinished;
        public event Action<string> SceneLoadedEvent;

        public void SetRegistry(SceneRegistry value) { registry = value; }
        public SceneRegistry Registry { get { return registry; } }
        public void ConfigureTransition(CanvasGroup canvas, float duration) { transitionCanvas = canvas; transitionDuration = Mathf.Max(0f, duration); }

        private void OnDestroy()
        {
            if (transitionTween != null && transitionTween.IsActive()) transitionTween.Kill();
            if (transitionCanvas != null) transitionCanvas.DOKill();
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
                if (completed != null) completed(busy);
                if (LoadFailed != null) LoadFailed(busy);
                return false;
            }
            if (string.IsNullOrWhiteSpace(sceneIdOrName))
            {
                FinishImmediate(new SceneLoadResult { status = SceneLoadStatus.InvalidRequest, error = "Scene id is empty." }, completed);
                return false;
            }
            SceneRegistryEntry entry = null;
            string path = sceneIdOrName;
            SceneLoadMode mode = SceneLoadMode.Single;
            if (registry != null)
            {
                entry = registry.Find(sceneIdOrName);
                if (entry != null)
                {
                    path = entry.scenePath;
                    mode = entry.mode;
                }
            }
            if (!IsSceneLoadable(path))
            {
                SceneLoadResult invalid = new SceneLoadResult
                {
                    status = SceneLoadStatus.InvalidRequest,
                    sceneId = sceneIdOrName,
                    scenePath = path,
                    error = "Scene '" + path + "' is not in Build Settings or the scene registry."
                };
                FinishImmediate(invalid, completed);
                return false;
            }
            ActiveSceneId = entry != null ? entry.id : sceneIdOrName;
            activeLoad = StartCoroutine(LoadRoutine(sceneIdOrName, path, mode, completed));
            return true;
        }

        private static bool IsSceneLoadable(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith("Assets/", StringComparison.Ordinal)) return Application.CanStreamedLevelBeLoaded(path);
            return Application.CanStreamedLevelBeLoaded(path);
        }

        private void FinishImmediate(SceneLoadResult result, Action<SceneLoadResult> completed)
        {
            LastResult = result;
            if (completed != null) completed(result);
            if (LoadFailed != null) LoadFailed(result);
            if (LoadCompleted != null) LoadCompleted(result);
        }

        public void CancelLoad()
        {
            if (!IsLoading) return;
            cancelRequested = true;
        }

        private IEnumerator LoadRoutine(string sceneId, string path, SceneLoadMode mode, Action<SceneLoadResult> completed)
        {
            IsLoading = true;
            cancelRequested = false;
            LastResult = null;
            if (LoadingStarted != null) LoadingStarted();
            yield return Fade(1f);
            if (cancelRequested)
            {
                yield return FinishRoutine(new SceneLoadResult { status = SceneLoadStatus.Cancelled, sceneId = sceneId, scenePath = path, error = "Load cancelled before start." }, completed);
                yield break;
            }

            AsyncOperation operation = null;
            Exception loadException = null;
            try
            {
                operation = SceneManager.LoadSceneAsync(path, mode == SceneLoadMode.Additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                loadException = exception;
            }
            if (loadException != null)
            {
                yield return FinishRoutine(new SceneLoadResult { status = SceneLoadStatus.Failed, sceneId = sceneId, scenePath = path, error = loadException.Message }, completed);
                yield break;
            }
            if (operation == null)
            {
                yield return FinishRoutine(new SceneLoadResult { status = SceneLoadStatus.Failed, sceneId = sceneId, scenePath = path, error = "Unity returned no async operation." }, completed);
                yield break;
            }
            activeOperation = operation;
            while (!operation.isDone)
            {
                if (LoadingProgress != null) LoadingProgress(Mathf.Clamp01(operation.progress / 0.9f));
                yield return null;
            }
            activeOperation = null;
            SceneLoadStatus status = cancelRequested ? SceneLoadStatus.Cancelled : SceneLoadStatus.Loaded;
            SceneLoadResult result = new SceneLoadResult
            {
                status = status,
                sceneId = sceneId,
                scenePath = path,
                error = cancelRequested ? "Load cancelled after scene finished loading." : string.Empty
            };
            yield return Fade(0f);
            IsLoading = false;
            activeLoad = null;
            cancelRequested = false;
            LastResult = result;
            if (LoadingFinished != null) LoadingFinished();
            if (result.Success)
            {
                if (SceneLoaded != null) SceneLoaded(sceneId);
                if (SceneLoadedEvent != null) SceneLoadedEvent(sceneId);
            }
            else if (LoadFailed != null) LoadFailed(result);
            if (LoadCompleted != null) LoadCompleted(result);
            if (completed != null) completed(result);
        }

        private IEnumerator FinishRoutine(SceneLoadResult result, Action<SceneLoadResult> completed)
        {
            yield return Fade(0f);
            IsLoading = false;
            activeLoad = null;
            activeOperation = null;
            cancelRequested = false;
            LastResult = result;
            if (LoadingFinished != null) LoadingFinished();
            if (LoadFailed != null) LoadFailed(result);
            if (LoadCompleted != null) LoadCompleted(result);
            if (completed != null) completed(result);
        }

        private IEnumerator Fade(float target)
        {
            if (transitionCanvas == null) yield break;
            transitionCanvas.DOKill();
            if (transitionDuration <= 0f)
            {
                transitionCanvas.alpha = target;
                yield break;
            }
            transitionVersion++;
            int token = transitionVersion;
            bool done = false;
            transitionTween = DOTween.To(delegate { return transitionCanvas.alpha; }, delegate(float value) { transitionCanvas.alpha = value; }, target, transitionDuration)
                .SetUpdate(true)
                .OnComplete(delegate { if (token == transitionVersion) done = true; })
                .OnKill(delegate { done = true; });
            float elapsed = 0f;
            while (!done && elapsed < transitionDuration + 0.5f)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            transitionTween = null;
        }
    }
}
