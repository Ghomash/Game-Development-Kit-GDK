#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Builds an isolated Stage 12 audio/feedback/pooling demo scene using authored project assets.
    /// Existing scenes are not modified; the new demo scene is additive in Build Settings and scene registry.
    /// </summary>
    public static class Stage12DemoBuilder
    {
        public const string ScenePath = "Assets/GameKit/Scenes/Stage12AudioFeedbackDemo.unity";
        public const string SceneId = "stage12audiofeedbackdemo";
        public const string PooledPrefabPath = "Assets/GameKit/Prefabs/Stage12/Stage12PooledMarker.prefab";
        public const string AudioCatalogPath = "Assets/GameKit/Project/Data/AudioCatalog.asset";
        public const string FeedbackLibraryPath = "Assets/GameKit/Project/Data/FeedbackLibrary.asset";
        public const string SceneRegistryPath = "Assets/GameKit/Project/Data/Stages8_14/SceneRegistry.asset";

        [MenuItem("Ghomash/GDK/Samples & Demos/Build Audio & Feedback Demo Scene")]
        public static void BuildDemoScene()
        {
            AudioCatalog catalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(AudioCatalogPath);
            FeedbackLibrary library = AssetDatabase.LoadAssetAtPath<FeedbackLibrary>(FeedbackLibraryPath);
            if (catalog == null || library == null)
            {
                Debug.LogWarning("[GameKit][Stage12] Demo scene needs AudioCatalog and FeedbackLibrary assets. Run Stage 12/Setup Audio & Feedback Assets first.");
                return;
            }
            AudioCue ambientCue = catalog.Find("ambient_nature");
            AudioCue loopCue = catalog.Find("ui_loop");
            AudioClip musicClip = catalog.Find("success") != null ? catalog.Find("success").clip : null;
            GameObject pooledPrefab = EnsurePooledPrefab();
            SceneRegistry sceneRegistry = AssetDatabase.LoadAssetAtPath<SceneRegistry>(SceneRegistryPath);

            Scene previousActive = SceneManager.GetActiveScene();
            Scene demoScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(demoScene);
            try
            {
                GameObject cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                Camera camera = cameraGo.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
                camera.orthographic = true;
                cameraGo.transform.position = new Vector3(0f, 0f, -10f);

                GameObject runtimeGo = new GameObject("GameKitRuntime");
                GameKitRuntime runtime = runtimeGo.AddComponent<GameKitRuntime>();
                AudioManager audioManager = runtimeGo.AddComponent<AudioManager>();
                FeedbackManager feedbackManager = runtimeGo.AddComponent<FeedbackManager>();
                PlayerSettingsSystem settings = runtimeGo.AddComponent<PlayerSettingsSystem>();
                HapticService haptics = runtimeGo.AddComponent<HapticService>();
                ObjectPoolService pool = runtimeGo.AddComponent<ObjectPoolService>();
                runtimeGo.AddComponent<FeelService>();

                GameObject eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

                GameObject canvasGo = new GameObject("DemoCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                CreateText(canvasGo.transform, "Title", "Stage 12 - Audio, Feedback & Pooling Demo", new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(-120f, 56f), 34, TextAnchor.MiddleCenter);

                GameObject targetGo = new GameObject("FeedbackTarget", typeof(RectTransform), typeof(Image));
                targetGo.transform.SetParent(canvasGo.transform, false);
                RectTransform targetRect = targetGo.GetComponent<RectTransform>();
                targetRect.anchorMin = new Vector2(0f, 0.5f);
                targetRect.anchorMax = new Vector2(0f, 0.5f);
                targetRect.pivot = new Vector2(0.5f, 0.5f);
                targetRect.anchoredPosition = new Vector2(210f, 0f);
                targetRect.sizeDelta = new Vector2(160f, 160f);
                targetGo.GetComponent<Image>().color = new Color(0.25f, 0.62f, 0.9f, 1f);
                CreateText(targetGo.transform, "TargetLabel", "Target", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, 24, TextAnchor.MiddleCenter);

                Text statusText = CreateText(canvasGo.transform, "StatusText", "ready", new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(-120f, 70f), 24, TextAnchor.MiddleCenter);

                GameObject buttonsGo = new GameObject("DemoButtons", typeof(RectTransform), typeof(GridLayoutGroup));
                buttonsGo.transform.SetParent(canvasGo.transform, false);
                RectTransform buttonsRect = buttonsGo.GetComponent<RectTransform>();
                buttonsRect.anchorMin = new Vector2(0.5f, 0f);
                buttonsRect.anchorMax = new Vector2(0.5f, 0f);
                buttonsRect.pivot = new Vector2(0.5f, 0f);
                buttonsRect.anchoredPosition = new Vector2(0f, 40f);
                buttonsRect.sizeDelta = new Vector2(1600f, 260f);
                GridLayoutGroup grid = buttonsGo.GetComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(220f, 56f);
                grid.spacing = new Vector2(12f, 10f);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 7;
                grid.childAlignment = TextAnchor.MiddleCenter;

                GameObject controllerGo = new GameObject("Stage12DemoController");
                Stage12AudioFeedbackDemoController controller = controllerGo.AddComponent<Stage12AudioFeedbackDemoController>();

                CreateDemoButton(buttonsGo.transform, "Click", controller.TriggerClick);
                CreateDemoButton(buttonsGo.transform, "Success", controller.TriggerSuccess);
                CreateDemoButton(buttonsGo.transform, "Failure", controller.TriggerFailure);
                CreateDemoButton(buttonsGo.transform, "Reward", controller.TriggerReward);
                CreateDemoButton(buttonsGo.transform, "Warning", controller.TriggerWarning);
                CreateDemoButton(buttonsGo.transform, "Damage", controller.TriggerDamage);
                CreateDemoButton(buttonsGo.transform, "Music", controller.ToggleMusic);
                CreateDemoButton(buttonsGo.transform, "Ambient", controller.ToggleAmbient);
                CreateDemoButton(buttonsGo.transform, "Loop SFX", controller.ToggleLoopSfx);
                CreateDemoButton(buttonsGo.transform, "Mute", controller.ToggleMute);
                CreateDemoButton(buttonsGo.transform, "Master +", controller.StepMasterVolume);
                CreateDemoButton(buttonsGo.transform, "SFX +", controller.StepSfxVolume);
                CreateDemoButton(buttonsGo.transform, "Reduced Motion", controller.ToggleReducedMotion);
                CreateDemoButton(buttonsGo.transform, "Haptics", controller.ToggleHaptics);
                CreateDemoButton(buttonsGo.transform, "Pool Burst", controller.PoolBurst);

                SerializedObject audioSo = new SerializedObject(audioManager);
                audioSo.FindProperty("catalog").objectReferenceValue = catalog;
                audioSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject feedbackSo = new SerializedObject(feedbackManager);
                feedbackSo.FindProperty("library").objectReferenceValue = library;
                feedbackSo.FindProperty("targetCamera").objectReferenceValue = camera;
                feedbackSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject controllerSo = new SerializedObject(controller);
                controllerSo.FindProperty("audioManager").objectReferenceValue = audioManager;
                controllerSo.FindProperty("feedbackManager").objectReferenceValue = feedbackManager;
                controllerSo.FindProperty("settings").objectReferenceValue = settings;
                controllerSo.FindProperty("hapticService").objectReferenceValue = haptics;
                controllerSo.FindProperty("poolService").objectReferenceValue = pool;
                controllerSo.FindProperty("feedbackTarget").objectReferenceValue = targetGo.transform;
                controllerSo.FindProperty("statusText").objectReferenceValue = statusText;
                controllerSo.FindProperty("ambientCue").objectReferenceValue = ambientCue;
                controllerSo.FindProperty("loopCue").objectReferenceValue = loopCue;
                controllerSo.FindProperty("musicClip").objectReferenceValue = musicClip;
                controllerSo.FindProperty("pooledPrefab").objectReferenceValue = pooledPrefab;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(demoScene);
                EditorSceneManager.SaveScene(demoScene, ScenePath);
                EnsureSceneInBuildSettings(ScenePath);
                RegisterDemoScene(sceneRegistry);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[GameKit][Stage12] Demo scene saved to " + ScenePath + " (musicClip=" + (musicClip == null ? "missing" : musicClip.name) +
                    ", ambientCue=" + (ambientCue == null ? "missing" : ambientCue.id) + ", loopCue=" + (loopCue == null ? "missing" : loopCue.id) + ").");
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded)
                {
                    EditorSceneManager.SetActiveScene(previousActive);
                    if (demoScene.IsValid() && demoScene.isLoaded) EditorSceneManager.CloseScene(demoScene, true);
                }
            }
        }

        public static GameObject EnsurePooledPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PooledPrefabPath);
            if (existing != null) return existing;
            string directory = Path.GetDirectoryName(PooledPrefabPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            GameObject marker = new GameObject("Stage12PooledMarker");
            marker.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(marker, PooledPrefabPath);
            Object.DestroyImmediate(marker);
            AssetDatabase.SaveAssets();
            return prefab;
        }

        private static void RegisterDemoScene(SceneRegistry registry)
        {
            if (registry == null) return;
            if (registry.scenes == null) registry.scenes = new List<SceneRegistryEntry>();
            for (int i = 0; i < registry.scenes.Count; i++)
            {
                SceneRegistryEntry entry = registry.scenes[i];
                if (entry == null) continue;
                if (string.Equals(entry.id, SceneId, System.StringComparison.Ordinal) || string.Equals(entry.scenePath, ScenePath, System.StringComparison.Ordinal))
                {
                    entry.id = SceneId;
                    entry.scenePath = ScenePath;
                    entry.mode = SceneLoadMode.Single;
                    EditorUtility.SetDirty(registry);
                    return;
                }
            }
            registry.scenes.Add(new SceneRegistryEntry { id = SceneId, scenePath = ScenePath, mode = SceneLoadMode.Single });
            EditorUtility.SetDirty(registry);
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0];
            var list = new List<EditorBuildSettingsScene>(existing);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    list[i].enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static Button CreateDemoButton(Transform parent, string label, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = new Color(0.18f, 0.35f, 0.62f, 1f);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
            CreateText(go.transform, "Label", label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 20, TextAnchor.MiddleCenter);
            return button;
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, int fontSize, TextAnchor alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one)
            {
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            Text text = go.GetComponent<Text>();
            text.text = content;
            text.alignment = alignment;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return text;
        }
    }
}
#endif
