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
    /// Builds an isolated Stage 11 demo scene (boot/menu, popup/modal, loading overlay).
    /// Existing scenes are not modified; the demo scene is additive in Build Settings.
    /// </summary>
    public static class Stage11DemoBuilder
    {
        public const string ScenePath = "Assets/GameKit/Scenes/Stage11UIFlowDemo.unity";
        public const string SceneId = "stage11uiflowdemo";
        public const string ScreenRegistryPath = "Assets/GameKit/Project/Data/Stages8_14/UIScreenRegistry.asset";
        public const string SceneRegistryPath = "Assets/GameKit/Project/Data/Stages8_14/SceneRegistry.asset";

        [MenuItem("Ghomash/GDK/Samples & Demos/Build UI Flow Demo Scene")]
        public static void BuildDemoScene()
        {
            UIScreenRegistry screenRegistry = AssetDatabase.LoadAssetAtPath<UIScreenRegistry>(ScreenRegistryPath);
            SceneRegistry sceneRegistry = AssetDatabase.LoadAssetAtPath<SceneRegistry>(SceneRegistryPath);
            UIScreenDefinition home = screenRegistry == null ? null : screenRegistry.Find("stage11.home");
            UIScreenDefinition popup = screenRegistry == null ? null : screenRegistry.Find("stage11.popup");
            UIScreenDefinition modal = screenRegistry == null ? null : screenRegistry.Find("stage11.modal");
            if (home == null || popup == null || modal == null)
            {
                Debug.LogWarning("[GameKit][Stage11] Demo scene needs stage11.home/popup/modal definitions in " + ScreenRegistryPath);
                return;
            }

            Scene previousActive = SceneManager.GetActiveScene();
            Scene demoScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(demoScene);
            try
            {
                GameObject runtimeGo = new GameObject("GameKitRuntime");
                GameKitRuntime runtime = runtimeGo.AddComponent<GameKitRuntime>();
                UIFactory factory = runtimeGo.AddComponent<UIFactory>();
                UIFlowManager flow = runtimeGo.AddComponent<UIFlowManager>();
                GameSceneManager scenes = runtimeGo.AddComponent<GameSceneManager>();
                runtimeGo.AddComponent<GameStateManager>();

                GameObject eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule), typeof(UIInputNavigator));

                GameObject canvasGo = new GameObject("UICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                GameObject screensRoot = new GameObject("ScreensRoot", typeof(RectTransform));
                screensRoot.transform.SetParent(canvasGo.transform, false);
                Stretch(screensRoot.GetComponent<RectTransform>());

                Text statusText = CreateText(canvasGo.transform, "StatusText", "boot", new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(40f, -150f), new Vector2(-80f, 90f), 30, TextAnchor.MiddleCenter);

                GameObject loadingGo = new GameObject("LoadingOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
                loadingGo.transform.SetParent(canvasGo.transform, false);
                Stretch(loadingGo.GetComponent<RectTransform>());
                CanvasGroup loadingGroup = loadingGo.GetComponent<CanvasGroup>();
                loadingGroup.alpha = 0f;
                loadingGroup.blocksRaycasts = false;
                Image loadingImage = loadingGo.GetComponent<Image>();
                loadingImage.color = new Color(0f, 0f, 0f, 0.72f);
                CreateText(loadingGo.transform, "LoadingLabel", "Loading...", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 42, TextAnchor.MiddleCenter);

                GameObject buttonsGo = new GameObject("DemoButtons", typeof(RectTransform));
                buttonsGo.transform.SetParent(canvasGo.transform, false);
                RectTransform buttonsRect = buttonsGo.GetComponent<RectTransform>();
                buttonsRect.anchorMin = new Vector2(0.5f, 0f);
                buttonsRect.anchorMax = new Vector2(0.5f, 0f);
                buttonsRect.pivot = new Vector2(0.5f, 0f);
                buttonsRect.anchoredPosition = new Vector2(0f, 40f);
                buttonsRect.sizeDelta = new Vector2(1300f, 90f);
                HorizontalLayoutGroup layout = buttonsGo.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 12f;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = true;

                GameObject controllerGo = new GameObject("Stage11FlowDemoController");
                Stage11UIFlowDemoController controller = controllerGo.AddComponent<Stage11UIFlowDemoController>();

                CreateDemoButton(buttonsGo.transform, "Menu", controller.ShowMenu);
                CreateDemoButton(buttonsGo.transform, "Popup", controller.OpenPopup);
                CreateDemoButton(buttonsGo.transform, "Modal", controller.OpenModal);
                CreateDemoButton(buttonsGo.transform, "Back", controller.Back);
                CreateDemoButton(buttonsGo.transform, "Load Gameplay", controller.LoadGameplay);
                CreateDemoButton(buttonsGo.transform, "Cancel Load", controller.CancelLoading);

                SerializedObject factorySo = new SerializedObject(factory);
                factorySo.FindProperty("defaultParent").objectReferenceValue = screensRoot.GetComponent<RectTransform>();
                factorySo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject flowSo = new SerializedObject(flow);
                flowSo.FindProperty("registry").objectReferenceValue = screenRegistry;
                flowSo.FindProperty("initialScreenId").stringValue = "stage11.home";
                flowSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject scenesSo = new SerializedObject(scenes);
                scenesSo.FindProperty("registry").objectReferenceValue = sceneRegistry;
                scenesSo.FindProperty("transitionCanvas").objectReferenceValue = loadingGroup;
                scenesSo.FindProperty("transitionDuration").floatValue = 0.2f;
                scenesSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject controllerSo = new SerializedObject(controller);
                controllerSo.FindProperty("flow").objectReferenceValue = flow;
                controllerSo.FindProperty("scenes").objectReferenceValue = scenes;
                controllerSo.FindProperty("statusText").objectReferenceValue = statusText;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(demoScene);
                EditorSceneManager.SaveScene(demoScene, ScenePath);
                EnsureSceneInBuildSettings(ScenePath);
                RegisterDemoScene(sceneRegistry);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[GameKit][Stage11] Demo scene saved to " + ScenePath);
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

        private static void RegisterDemoScene(SceneRegistry registry)
        {
            if (registry == null) return;
            if (registry.scenes == null) registry.scenes = new List<SceneRegistryEntry>();
            bool found = false;
            for (int i = 0; i < registry.scenes.Count; i++)
            {
                SceneRegistryEntry entry = registry.scenes[i];
                if (entry == null) continue;
                if (string.Equals(entry.id, SceneId, System.StringComparison.Ordinal) || string.Equals(entry.scenePath, ScenePath, System.StringComparison.Ordinal))
                {
                    entry.id = SceneId;
                    entry.scenePath = ScenePath;
                    entry.mode = SceneLoadMode.Single;
                    found = true;
                    break;
                }
            }
            if (!found) registry.scenes.Add(new SceneRegistryEntry { id = SceneId, scenePath = ScenePath, mode = SceneLoadMode.Single });
            EditorUtility.SetDirty(registry);
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0];
            var list = new List<EditorBuildSettingsScene>(existing);
            bool found = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    list[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found) list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static Button CreateDemoButton(Transform parent, string label, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = new Color(0.18f, 0.35f, 0.62f, 1f);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
            CreateText(go.transform, "Label", label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
#endif
