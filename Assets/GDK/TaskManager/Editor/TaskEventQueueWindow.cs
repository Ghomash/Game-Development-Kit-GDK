#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public class TaskEventQueueWindow : EditorWindow
    {
        private Vector2 scroll;
        private string filterTaskId = "";

        [MenuItem("Tools/Task Manager/Event Queue")]
        public static void OpenWindow()
        {
            var window = GetWindow<TaskEventQueueWindow>("Task Event Queue");
            window.minSize = new Vector2(620, 360);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Durable Task Events", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Pump Dispatcher", EditorStyles.toolbarButton))
                GdkTaskEventDispatcher.PumpNow();
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Repaint();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Events are persisted under .gdk/TaskManager/events. They remain pending until a processor is registered by the AI integration phase. This window does not send data to an AI model.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Task ID filter", GUILayout.Width(75));
            filterTaskId = EditorGUILayout.TextField(filterTaskId);
            if (GUILayout.Button("Retry Failed", GUILayout.Width(100)))
            {
                int count = GdkTaskEventQueue.RetryFailed(string.IsNullOrWhiteSpace(filterTaskId) ? null : filterTaskId.Trim());
                Debug.Log("[GDK Task Events] Re-queued " + count + " failed event(s).");
            }
            EditorGUILayout.EndHorizontal();

            var events = GdkTaskEventQueue.GetRecent(250);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var item in events)
            {
                if (item == null) continue;
                if (!string.IsNullOrWhiteSpace(filterTaskId) &&
                    (item.taskId ?? "").IndexOf(filterTaskId.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(item.type.ToString(), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                var old = GUI.color;
                GUI.color = item.status == GdkTaskEventStatus.Completed ? new Color(0.55f, 0.85f, 0.6f) :
                    item.status == GdkTaskEventStatus.Failed ? new Color(0.95f, 0.55f, 0.5f) :
                    new Color(0.9f, 0.8f, 0.45f);
                GUILayout.Label(item.status.ToString(), EditorStyles.miniBoldLabel);
                GUI.color = old;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.SelectableLabel("Task: " + item.taskId + " | Event: " + item.id, EditorStyles.miniLabel, GUILayout.Height(18));
                EditorGUILayout.LabelField("Created: " + item.createdAtUtc + " | Attempts: " + item.attempts, EditorStyles.miniLabel);
                if (!string.IsNullOrEmpty(item.payload)) EditorGUILayout.LabelField("Payload: " + item.payload, EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrEmpty(item.lastError))
                    EditorGUILayout.HelpBox(item.lastError, MessageType.Warning);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
