#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class Stage11ValidationItem
    {
        public string assetPath;
        public string assetType;
        public string code;
        public string message;
    }

    [Serializable]
    public sealed class Stage11ValidationReport
    {
        public string generatedUtc;
        public int screenRegistryCount;
        public int screenDefinitionCount;
        public int sceneRegistryCount;
        public int buildSceneCount;
        public int issueCount;
        public List<Stage11ValidationItem> issues = new List<Stage11ValidationItem>();
    }

    /// <summary>
    /// Stage 11 editor tooling: validates UI screen registries/definitions and scene registries
    /// (duplicate IDs, missing prefabs/scenes, sorting/layer and build-settings issues).
    /// </summary>
    public static class Stage11AuthoringTools
    {
        public const string DataRoot = "Assets/GameKit/Project/Data";
        public const string ValidationReportPath = "Assets/GameKit/AI/Stage11_AuthoringValidationReport.json";
        public const string ScreenPrefabPath = "Assets/GameKit/Prefabs/UI/Stage11Screen.prefab";

        public static List<T> FindAssets<T>() where T : UnityEngine.Object
        {
            var result = new List<T>();
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" });
            var paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrWhiteSpace(path) && !paths.Contains(path)) paths.Add(path);
            }
            paths.Sort(StringComparer.Ordinal);
            for (int i = 0; i < paths.Count; i++)
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(paths[i]);
                if (asset != null) result.Add(asset);
            }
            return result;
        }

        /// <summary>Adds existing scene paths from registries to Build Settings without removing existing build scenes.</summary>
        [MenuItem("Ghomash/GDK/Build & Release/Register Scene Registry in Build Settings")]
        public static void EnsureRegisteredScenesInBuildSettings()
        {
            List<SceneRegistry> registries = FindAssets<SceneRegistry>();
            var paths = new List<string>();
            for (int i = 0; i < registries.Count; i++)
            {
                SceneRegistry registry = registries[i];
                if (registry == null || registry.scenes == null) continue;
                for (int s = 0; s < registry.scenes.Count; s++)
                {
                    SceneRegistryEntry entry = registry.scenes[s];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.scenePath)) continue;
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.scenePath) == null) continue;
                    if (!paths.Contains(entry.scenePath)) paths.Add(entry.scenePath);
                }
            }
            int added = EnsureScenePathsInBuildSettings(paths);
            AssetDatabase.SaveAssets();
            EditorApplication.ExecuteMenuItem("File/Save Project");
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][Stage11] Scene registry Build Settings sync complete: added/enabled=" + added + " registeredScenes=" + paths.Count);
        }

        public static int EnsureScenePathsInBuildSettings(IEnumerable<string> scenePaths)
        {
            if (scenePaths == null) return 0;
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0];
            var list = new List<EditorBuildSettingsScene>(existing);
            int changed = 0;
            foreach (string path in scenePaths)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;
                bool found = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && string.Equals(list[i].path, path, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        if (!list[i].enabled)
                        {
                            list[i] = new EditorBuildSettingsScene(list[i].path, true);
                            changed++;
                        }
                        break;
                    }
                }
                if (!found)
                {
                    list.Add(new EditorBuildSettingsScene(path, true));
                    changed++;
                }
            }
            if (changed > 0) EditorBuildSettings.scenes = list.ToArray();
            return changed;
        }

        public static bool IsSceneInBuildSettings(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return false;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes == null) return false;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null && string.Equals(scenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static Stage11ValidationReport ValidateAll()
        {
            var report = new Stage11ValidationReport { generatedUtc = DateTime.UtcNow.ToString("O") };
            List<UIScreenRegistry> registries = FindAssets<UIScreenRegistry>();
            List<UIScreenDefinition> definitions = FindAssets<UIScreenDefinition>();
            List<SceneRegistry> sceneRegistries = FindAssets<SceneRegistry>();
            report.screenRegistryCount = registries.Count;
            report.screenDefinitionCount = definitions.Count;
            report.sceneRegistryCount = sceneRegistries.Count;
            report.buildSceneCount = EditorBuildSettings.scenes == null ? 0 : EditorBuildSettings.scenes.Length;

            if (registries.Count == 0)
                Add(report, DataRoot, "UIScreenRegistry", "missing_screen_registry", "No UIScreenRegistry asset exists.");

            for (int i = 0; i < definitions.Count; i++)
            {
                UIScreenDefinition definition = definitions[i];
                string path = AssetDatabase.GetAssetPath(definition);
                AddIssues(report, path, "UIScreenDefinition", UIScreenValidator.Validate(new[] { definition }));
            }
            for (int i = 0; i < registries.Count; i++)
            {
                UIScreenRegistry registry = registries[i];
                string path = AssetDatabase.GetAssetPath(registry);
                if (registry == null || registry.screens == null || registry.screens.Count == 0)
                {
                    Add(report, path, "UIScreenRegistry", "empty_screen_registry", "UI screen registry has no screens.");
                    continue;
                }
                AddIssues(report, path, "UIScreenRegistry", UIScreenValidator.Validate(registry.screens));
            }

            if (sceneRegistries.Count == 0)
                Add(report, DataRoot, "SceneRegistry", "missing_scene_registry", "No SceneRegistry asset exists.");
            for (int i = 0; i < sceneRegistries.Count; i++)
            {
                SceneRegistry registry = sceneRegistries[i];
                string path = AssetDatabase.GetAssetPath(registry);
                AddIssues(report, path, "SceneRegistry", SceneRegistryValidator.Validate(registry, IsSceneInBuildSettings));
                if (registry == null || registry.scenes == null) continue;
                for (int s = 0; s < registry.scenes.Count; s++)
                {
                    SceneRegistryEntry entry = registry.scenes[s];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.scenePath)) continue;
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.scenePath) == null)
                        Add(report, path, "SceneRegistry", "missing_scene_asset", "Scene '" + entry.id + "' path '" + entry.scenePath + "' has no Scene asset.");
                }
            }

            report.issueCount = report.issues.Count;
            return report;
        }

        public static Stage11ValidationReport ValidateAllAndLog()
        {
            Stage11ValidationReport report = ValidateAll();
            string folder = Path.GetDirectoryName(ValidationReportPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(ValidationReportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ValidationReportPath);
            if (report.issueCount == 0)
                Debug.Log("[GameKit][Stage11] Authoring validation passed: screenRegistries=" + report.screenRegistryCount + " screens=" + report.screenDefinitionCount + " sceneRegistries=" + report.sceneRegistryCount + " buildScenes=" + report.buildSceneCount);
            else
                Debug.LogWarning("[GameKit][Stage11] Authoring validation found " + report.issueCount + " issue(s). See " + ValidationReportPath);
            return report;
        }

        private static void AddIssues(Stage11ValidationReport report, string path, string type, List<ValidationIssue> issues)
        {
            if (issues == null) return;
            for (int i = 0; i < issues.Count; i++)
            {
                ValidationIssue issue = issues[i];
                if (issue == null) continue;
                Add(report, path, type, issue.code, issue.message);
            }
        }

        private static void Add(Stage11ValidationReport report, string path, string type, string code, string message)
        {
            report.issues.Add(new Stage11ValidationItem { assetPath = path, assetType = type, code = code, message = message });
        }

        /// <summary>Creates a sample screen definition asset without overwriting existing assets.</summary>
        public static UIScreenDefinition CreateSampleScreenDefinitionAsset()
        {
            EnsureFolder(DataRoot);
            string path = AssetDatabase.GenerateUniqueAssetPath(DataRoot + "/Stage11_SampleScreen.asset");
            UIScreenDefinition definition = ScriptableObject.CreateInstance<UIScreenDefinition>();
            definition.id = "stage11.sample." + Guid.NewGuid().ToString("N").Substring(0, 8);
            definition.kind = UIScreenKind.Popup;
            definition.singleton = false;
            definition.sortingOrder = 10;
            definition.modal = false;
            definition.blocksInputUnderneath = true;
            definition.closeOnBack = true;
            definition.animationDuration = 0.12f;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPrefabPath);
            definition.prefab = prefab == null ? null : prefab.GetComponent<UIScreen>();
            AssetDatabase.CreateAsset(definition, path);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Selection.activeObject = definition;
            return definition;
        }

        public static SceneRegistry CreateSampleSceneRegistryAsset()
        {
            EnsureFolder(DataRoot);
            string path = AssetDatabase.GenerateUniqueAssetPath(DataRoot + "/Stage11_SampleSceneRegistry.asset");
            SceneRegistry registry = ScriptableObject.CreateInstance<SceneRegistry>();
            registry.scenes = new List<SceneRegistryEntry>();
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes != null)
            {
                for (int i = 0; i < scenes.Length && registry.scenes.Count < 4; i++)
                {
                    if (scenes[i] == null || string.IsNullOrWhiteSpace(scenes[i].path)) continue;
                    string id = Path.GetFileNameWithoutExtension(scenes[i].path).ToLowerInvariant();
                    registry.scenes.Add(new SceneRegistryEntry { id = id, scenePath = scenes[i].path, mode = SceneLoadMode.Single });
                }
            }
            AssetDatabase.CreateAsset(registry, path);
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            Selection.activeObject = registry;
            return registry;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    /// <summary>Stage 11 authoring window for screen/scene registries with readable details and validation.</summary>
    public sealed class Stage11AuthoringWindow : EditorWindow
    {
        private int tab;
        private Vector2 scroll;
        private UnityEngine.Object selected;
        private UnityEditor.Editor selectedEditor;
        private Stage11ValidationReport report;

        [MenuItem("Ghomash/GDK/Visual Design/UI Flow & Scene Authoring")]
        public static void Open()
        {
            Stage11AuthoringWindow window = GetWindow<Stage11AuthoringWindow>("Stage 11 Authoring");
            window.minSize = new Vector2(620f, 420f);
            window.Refresh();
            window.Show();
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Project/Validate UI Flow & Scene Registries")]
        public static void ValidateMenu()
        {
            Stage11AuthoringTools.ValidateAllAndLog();
        }

        [MenuItem("Assets/Create/Ghomash/GameKit/Stage 11/Sample Screen Definition")]
        public static void CreateSampleScreenMenu()
        {
            Stage11AuthoringTools.CreateSampleScreenDefinitionAsset();
        }

        [MenuItem("Assets/Create/Ghomash/GameKit/Stage 11/Sample Scene Registry")]
        public static void CreateSampleSceneRegistryMenu()
        {
            Stage11AuthoringTools.CreateSampleSceneRegistryAsset();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void OnDisable()
        {
            if (selectedEditor != null) DestroyImmediate(selectedEditor);
        }

        private void Refresh()
        {
            report = Stage11AuthoringTools.ValidateAll();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Screens", EditorStyles.toolbarButton)) tab = 0;
            if (GUILayout.Button("Scenes", EditorStyles.toolbarButton)) tab = 1;
            if (GUILayout.Button("Validation", EditorStyles.toolbarButton)) tab = 2;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Refresh();
            if (GUILayout.Button("Validate All", EditorStyles.toolbarButton))
            {
                Stage11AuthoringTools.ValidateAllAndLog();
                Refresh();
            }
            EditorGUILayout.EndHorizontal();

            if (tab == 0) DrawScreens();
            else if (tab == 1) DrawScenes();
            else DrawValidation();

            if (selected != null)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Inspector: " + AssetDatabase.GetAssetPath(selected), EditorStyles.boldLabel);
                if (selectedEditor == null || selectedEditor.target != selected)
                {
                    if (selectedEditor != null) DestroyImmediate(selectedEditor);
                    selectedEditor = UnityEditor.Editor.CreateEditor(selected);
                }
                selectedEditor.OnInspectorGUI();
            }
        }

        private void DrawScreens()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            List<UIScreenRegistry> registries = Stage11AuthoringTools.FindAssets<UIScreenRegistry>();
            EditorGUILayout.LabelField("UI Screen Registries (" + registries.Count + ")", EditorStyles.boldLabel);
            for (int i = 0; i < registries.Count; i++)
            {
                UIScreenRegistry registry = registries[i];
                if (GUILayout.Button("Select " + AssetDatabase.GetAssetPath(registry), EditorStyles.miniButton)) selected = registry;
                if (registry == null || registry.screens == null) continue;
                for (int s = 0; s < registry.screens.Count; s++)
                {
                    UIScreenDefinition definition = registry.screens[s];
                    if (definition == null) continue;
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(definition.id + "  kind=" + definition.kind + "  singleton=" + definition.singleton + "  order=" + definition.sortingOrder + "  back=" + definition.closeOnBack + "  prefab=" + (definition.prefab == null ? "<missing>" : definition.prefab.name), EditorStyles.miniLabel);
                    if (GUILayout.Button("Select", GUILayout.Width(60f))) selected = definition;
                    EditorGUILayout.EndHorizontal();
                }
            }
            List<UIScreenDefinition> defs = Stage11AuthoringTools.FindAssets<UIScreenDefinition>();
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("All Screen Definitions (" + defs.Count + ")", EditorStyles.boldLabel);
            for (int i = 0; i < defs.Count; i++)
            {
                UIScreenDefinition definition = defs[i];
                if (GUILayout.Button(definition.id + " (" + definition.kind + ")", EditorStyles.miniButton)) selected = definition;
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawScenes()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            List<SceneRegistry> registries = Stage11AuthoringTools.FindAssets<SceneRegistry>();
            EditorGUILayout.LabelField("Scene Registries (" + registries.Count + ")", EditorStyles.boldLabel);
            for (int i = 0; i < registries.Count; i++)
            {
                SceneRegistry registry = registries[i];
                if (GUILayout.Button("Select " + AssetDatabase.GetAssetPath(registry), EditorStyles.miniButton)) selected = registry;
                if (registry == null || registry.scenes == null) continue;
                for (int s = 0; s < registry.scenes.Count; s++)
                {
                    SceneRegistryEntry entry = registry.scenes[s];
                    if (entry == null) continue;
                    bool inBuild = Stage11AuthoringTools.IsSceneInBuildSettings(entry.scenePath);
                    EditorGUILayout.LabelField(entry.id + "  ->  " + entry.scenePath + "  mode=" + entry.mode + (inBuild ? string.Empty : "  [NOT IN BUILD]"), EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawValidation()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Validation Report", EditorStyles.boldLabel);
            if (report == null) Refresh();
            EditorGUILayout.LabelField("screenRegistries=" + report.screenRegistryCount + " screens=" + report.screenDefinitionCount + " sceneRegistries=" + report.sceneRegistryCount + " buildScenes=" + report.buildSceneCount + " issues=" + report.issueCount);
            for (int i = 0; i < report.issues.Count; i++)
            {
                Stage11ValidationItem issue = report.issues[i];
                EditorGUILayout.HelpBox(issue.code + ": " + issue.message + "\n" + issue.assetPath, MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
