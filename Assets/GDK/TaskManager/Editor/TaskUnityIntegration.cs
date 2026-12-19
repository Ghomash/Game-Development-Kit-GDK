using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PeakRallyTaskManagerV6
{
    [InitializeOnLoad]
    public static class TaskUnityIntegration
    {
        private static string lastError = "";
        private static string lastStack = "";
        static TaskUnityIntegration()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += HierarchyMenuMarker;
            Editor.finishedDefaultHeaderGUI += InspectorHeader;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                lastError = condition ?? "Console Error";
                lastStack = stackTrace ?? "";
            }
        }

        [MenuItem("Tools/Task Manager/Unity/Create Task from Selection")]
        public static void CreateFromSelection() { CreateFromSelection(TaskType.Task); }
        [MenuItem("Tools/Task Manager/Unity/Create Bug from Selection")]
        public static void CreateBugFromSelection() { CreateFromSelection(TaskType.Bug); }
        [MenuItem("Tools/Task Manager/Unity/Create Feature from Selection")]
        public static void CreateFeatureFromSelection() { CreateFromSelection(TaskType.Feature); }
        [MenuItem("Tools/Task Manager/Unity/Create Art Task from Selection")]
        public static void CreateArtFromSelection() { CreateFromSelection(TaskType.Art); }
        [MenuItem("Tools/Task Manager/Unity/Create QA Task from Selection")]
        public static void CreateQAFromSelection() { CreateFromSelection(TaskType.QA); }
        [MenuItem("Tools/Task Manager/Unity/Create Bug from Latest Console Error")]
        public static void CreateBugFromConsole()
        {
            var w = TaskManagerWindow.ShowOrGet();
            if (string.IsNullOrWhiteSpace(lastError)) { EditorUtility.DisplayDialog("Task Manager", "No console error has been captured yet.", "OK"); return; }
            var card = w.CreateTaskFromTemplateOrType(TaskType.Bug, lastError, Selection.activeObject);
            if (card != null) { card.sourceConsoleMessage = lastError; card.sourceStackTrace = lastStack; TaskDataManager.MarkChanged(card); }
        }

        private static void CreateFromSelection(TaskType type)
        {
            var obj = Selection.activeObject;
            var w = TaskManagerWindow.ShowOrGet();
            w.CreateTaskWithAttachment(obj, type);
        }

        private static void HierarchyMenuMarker(EntityId instanceID, Rect selectionRect)
        {
            // Subtle visual marker for selected objects linked to a task. Heavy drawing is avoided here for performance.
            var obj = EditorUtility.EntityIdToObject(instanceID);
            if (obj == null) return;
            if (Selection.activeEntityId == instanceID) GUI.Label(new Rect(selectionRect.xMax - 26, selectionRect.y, 24, 16), "✓");
        }

        private static void InspectorHeader(Editor editor)
        {
            if (editor == null || Selection.activeObject == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+ Task", EditorStyles.miniButtonLeft, GUILayout.Width(58))) CreateFromSelection(TaskType.Task);
            if (GUILayout.Button("🐛", EditorStyles.miniButtonMid, GUILayout.Width(28))) CreateFromSelection(TaskType.Bug);
            if (GUILayout.Button("Tasks", EditorStyles.miniButtonRight, GUILayout.Width(45))) TaskManagerWindow.ShowOrGet();
            GUILayout.EndHorizontal();
        }
    }

    public static class TaskContextUtility
    {
        public static string SceneName(UnityEngine.Object obj)
        {
            var go = obj as GameObject ?? (obj as Component)?.gameObject;
            return go != null && go.scene.IsValid() ? go.scene.name : "";
        }

        public static string ComponentName(UnityEngine.Object obj) => obj is Component c ? c.GetType().Name : "";
        public static string ObjectName(UnityEngine.Object obj) => obj != null ? obj.name : "Selection";
    }
}