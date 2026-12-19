using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public enum TaskManagerTheme
    {
        Editor,
        Slate,
        HighContrast
    }

    /// <summary>
    /// Personal editor preferences for the Task Manager UI.
    /// These do not alter task data and are stored per Unity editor/user.
    /// </summary>
    public static class TaskManagerPreferences
    {
        private const string Prefix = "PeakRally.TaskManagerV6.";

        private const string ThemeKey = Prefix + "Theme";
        private const string ThumbnailKey = Prefix + "ShowUnityThumbnails";
        private const string DescriptionKey = Prefix + "ShowDescriptions";
        private const string LabelsKey = Prefix + "ShowLabels";
        private const string DueDateKey = Prefix + "ShowDueDates";
        private const string AutoCompactKey = Prefix + "AutoCompact";
        private const string CompactThresholdKey = Prefix + "CompactThreshold";
        private const string DenseThresholdKey = Prefix + "DenseThreshold";
        private const string ColumnWidthKey = Prefix + "ColumnWidth";
        private const string InspectorWidthKey = Prefix + "InspectorWidth";
        private const string ConfirmDeleteKey = Prefix + "ConfirmDelete";
        private const string RememberInspectorKey = Prefix + "RememberInspector";
        private const string InspectorVisibleKey = Prefix + "InspectorVisible";

        public static event Action OnChanged;

        public static TaskManagerTheme Theme
        {
            get => (TaskManagerTheme)EditorPrefs.GetInt(ThemeKey, (int)TaskManagerTheme.Slate);
            set { EditorPrefs.SetInt(ThemeKey, (int)value); Changed(); }
        }

        public static bool ShowUnityThumbnails
        {
            get => EditorPrefs.GetBool(ThumbnailKey, true);
            set { EditorPrefs.SetBool(ThumbnailKey, value); Changed(); }
        }

        public static bool ShowDescriptions
        {
            get => EditorPrefs.GetBool(DescriptionKey, false);
            set { EditorPrefs.SetBool(DescriptionKey, value); Changed(); }
        }

        public static bool ShowLabels
        {
            get => EditorPrefs.GetBool(LabelsKey, true);
            set { EditorPrefs.SetBool(LabelsKey, value); Changed(); }
        }

        public static bool ShowDueDates
        {
            get => EditorPrefs.GetBool(DueDateKey, true);
            set { EditorPrefs.SetBool(DueDateKey, value); Changed(); }
        }

        public static bool AutoCompact
        {
            get => EditorPrefs.GetBool(AutoCompactKey, true);
            set { EditorPrefs.SetBool(AutoCompactKey, value); Changed(); }
        }

        public static int CompactThreshold
        {
            get => Mathf.Clamp(EditorPrefs.GetInt(CompactThresholdKey, 8), 4, 30);
            set { EditorPrefs.SetInt(CompactThresholdKey, Mathf.Clamp(value, 4, 30)); Changed(); }
        }

        public static int DenseThreshold
        {
            get => Mathf.Clamp(EditorPrefs.GetInt(DenseThresholdKey, 14), 6, 50);
            set { EditorPrefs.SetInt(DenseThresholdKey, Mathf.Clamp(value, 6, 50)); Changed(); }
        }

        public static float ColumnWidth
        {
            get => Mathf.Clamp(EditorPrefs.GetFloat(ColumnWidthKey, 300f), 250f, 420f);
            set { EditorPrefs.SetFloat(ColumnWidthKey, Mathf.Clamp(value, 250f, 420f)); Changed(); }
        }

        public static float InspectorWidth
        {
            get => Mathf.Clamp(EditorPrefs.GetFloat(InspectorWidthKey, 390f), 300f, 560f);
            set { EditorPrefs.SetFloat(InspectorWidthKey, Mathf.Clamp(value, 300f, 560f)); Changed(); }
        }

        public static bool ConfirmDelete
        {
            get => EditorPrefs.GetBool(ConfirmDeleteKey, true);
            set { EditorPrefs.SetBool(ConfirmDeleteKey, value); Changed(); }
        }

        public static bool RememberInspector
        {
            get => EditorPrefs.GetBool(RememberInspectorKey, false);
            set { EditorPrefs.SetBool(RememberInspectorKey, value); Changed(); }
        }

        public static bool InspectorVisible
        {
            get => EditorPrefs.GetBool(InspectorVisibleKey, true);
            set { EditorPrefs.SetBool(InspectorVisibleKey, value); Changed(); }
        }

        public static Color WindowBackground => Theme switch
        {
            TaskManagerTheme.HighContrast => new Color(0.055f, 0.06f, 0.065f),
            TaskManagerTheme.Slate => new Color(0.075f, 0.085f, 0.10f),
            _ => new Color(0.09f, 0.095f, 0.10f)
        };

        public static Color ToolbarBackground => Theme switch
        {
            TaskManagerTheme.HighContrast => new Color(0.12f, 0.13f, 0.145f),
            TaskManagerTheme.Slate => new Color(0.105f, 0.115f, 0.135f),
            _ => new Color(0.12f, 0.125f, 0.135f)
        };

        public static Color PanelBackground => Theme switch
        {
            TaskManagerTheme.HighContrast => new Color(0.105f, 0.115f, 0.13f),
            TaskManagerTheme.Slate => new Color(0.105f, 0.115f, 0.135f),
            _ => new Color(0.115f, 0.12f, 0.13f)
        };

        public static void Reset()
        {
            foreach (var key in new[]
            {
                ThemeKey, ThumbnailKey, DescriptionKey, LabelsKey, DueDateKey, AutoCompactKey,
                CompactThresholdKey, DenseThresholdKey, ColumnWidthKey, InspectorWidthKey,
                ConfirmDeleteKey, RememberInspectorKey, InspectorVisibleKey
            }) EditorPrefs.DeleteKey(key);
            Changed();
        }

        private static void Changed() => OnChanged?.Invoke();
    }

    public sealed class TaskManagerSettingsWindow : EditorWindow
    {
        public static void ShowWindow()
        {
            var w = GetWindow<TaskManagerSettingsWindow>(true, "Task Manager Settings");
            w.minSize = new Vector2(500, 560);
            w.ShowUtility();
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = 14;
            root.style.paddingRight = 14;
            root.style.paddingTop = 12;
            root.style.paddingBottom = 12;
            root.style.backgroundColor = TaskManagerPreferences.WindowBackground;

            root.Add(new Label("Task Manager Settings")
            {
                style = { fontSize = 17, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 2 }
            });
            root.Add(new Label("Personal UI and Unity workflow preferences")
            {
                style = { fontSize = 10, color = new Color(0.55f, 0.59f, 0.65f), marginBottom = 10 }
            });

            AddAppearance(root);
            AddLayout(root);
            AddBehavior(root);
            AddUnity(root);
            AddFooter(root);
        }

        private void AddAppearance(VisualElement root)
        {
            var fold = Fold("Appearance", true);
            var theme = new EnumField("Theme", TaskManagerPreferences.Theme);
            theme.RegisterValueChangedCallback(e => TaskManagerPreferences.Theme = (TaskManagerTheme)e.newValue);
            fold.Add(theme);
            fold.Add(Toggle("Show Unity thumbnails on cards", TaskManagerPreferences.ShowUnityThumbnails, v => TaskManagerPreferences.ShowUnityThumbnails = v));
            fold.Add(Toggle("Show descriptions in cards", TaskManagerPreferences.ShowDescriptions, v => TaskManagerPreferences.ShowDescriptions = v));
            fold.Add(Toggle("Show labels in cards", TaskManagerPreferences.ShowLabels, v => TaskManagerPreferences.ShowLabels = v));
            fold.Add(Toggle("Show task inspector", TaskManagerPreferences.InspectorVisible, v => TaskManagerPreferences.InspectorVisible = v));
            fold.Add(Toggle("Show due dates in cards", TaskManagerPreferences.ShowDueDates, v => TaskManagerPreferences.ShowDueDates = v));
            root.Add(fold);
        }

        private void AddLayout(VisualElement root)
        {
            var fold = Fold("Layout & Density", true);
            var column = new SliderInt("List width", 250, 420) { value = Mathf.RoundToInt(TaskManagerPreferences.ColumnWidth) };
            column.RegisterValueChangedCallback(e => TaskManagerPreferences.ColumnWidth = e.newValue);
            fold.Add(column);
            var inspector = new SliderInt("Inspector width", 300, 560) { value = Mathf.RoundToInt(TaskManagerPreferences.InspectorWidth) };
            inspector.RegisterValueChangedCallback(e => TaskManagerPreferences.InspectorWidth = e.newValue);
            fold.Add(inspector);
            fold.Add(Toggle("Auto compact busy lists", TaskManagerPreferences.AutoCompact, v => TaskManagerPreferences.AutoCompact = v));
            var compact = new IntegerField("Compact from task count") { value = TaskManagerPreferences.CompactThreshold };
            compact.RegisterValueChangedCallback(e => TaskManagerPreferences.CompactThreshold = e.newValue);
            fold.Add(compact);
            var dense = new IntegerField("Dense from task count") { value = TaskManagerPreferences.DenseThreshold };
            dense.RegisterValueChangedCallback(e => TaskManagerPreferences.DenseThreshold = e.newValue);
            fold.Add(dense);
            root.Add(fold);
        }

        private void AddBehavior(VisualElement root)
        {
            var fold = Fold("Behavior", false);
            fold.Add(Toggle("Confirm permanent task deletion", TaskManagerPreferences.ConfirmDelete, v => TaskManagerPreferences.ConfirmDelete = v));
            fold.Add(Toggle("Remember inspector visibility", TaskManagerPreferences.RememberInspector, v => TaskManagerPreferences.RememberInspector = v));
            fold.Add(new Label("Tip: use Ctrl+Alt+K for Quick Capture and Ctrl+Alt+F to focus Search.")
            {
                style = { fontSize = 10, color = new Color(0.52f, 0.57f, 0.63f), marginTop = 6, whiteSpace = WhiteSpace.Normal }
            });
            root.Add(fold);
        }

        private void AddUnity(VisualElement root)
        {
            var fold = Fold("Unity Integration", true);
            fold.Add(new Label("Tasks can carry stable Unity references, thumbnails, scene markers and object context.\nDrag a GameObject, prefab, Sprite or script directly into a task.")
            {
                style = { fontSize = 10, color = new Color(0.55f, 0.59f, 0.65f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
            });
            fold.Add(new Button(() => TaskManagerWindow.ShowOrGet()) { text = "Open Task Manager" });
            root.Add(fold);
        }

        private void AddFooter(VisualElement root)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 10 } };
            var save = new Button(() => TaskDataManager.Save()) { text = "Save now" };
            save.style.flexGrow = 1;
            row.Add(save);
            var reset = new Button(() =>
            {
                if (!EditorUtility.DisplayDialog("Reset Task Manager Settings", "Reset personal Task Manager UI preferences?", "Reset", "Cancel")) return;
                TaskManagerPreferences.Reset();
                CreateGUI();
            }) { text = "Reset UI settings" };
            reset.style.marginLeft = 6;
            row.Add(reset);
            root.Add(row);
        }

        private static Foldout Fold(string title, bool open) => new Foldout
        {
            text = title,
            value = open,
            style = { marginTop = 6, marginBottom = 4 }
        };

        private static Toggle Toggle(string text, bool value, Action<bool> setter)
        {
            var t = new Toggle(text) { value = value };
            t.RegisterValueChangedCallback(e => setter(e.newValue));
            return t;
        }
    }
}
