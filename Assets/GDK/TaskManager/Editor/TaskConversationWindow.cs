#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    /// <summary>Dedicated per-task conversation workspace with cross-task references.</summary>
    public class TaskConversationWindow : EditorWindow
    {
        private string taskId;
        private string draft = "";
        private string targetTaskId = "";
        private string messageReferenceTaskId = "";
        private TaskRelationshipKind relationshipKind = TaskRelationshipKind.Related;
        private Vector2 messageScroll;
        private Vector2 relationScroll;
        private TaskConversation conversation;
        private TaskCard task;

        public static void Open(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            var window = GetWindow<TaskConversationWindow>();
            window.titleContent = new GUIContent("Task Conversation");
            window.minSize = new Vector2(460, 420);
            window.SetTask(id);
            window.Show();
            window.Focus();
        }

        private void SetTask(string id)
        {
            taskId = id;
            task = TaskRepository.GetTask(taskId);
            conversation = TaskConversationRepository.Load(taskId);
            draft = "";
            Repaint();
        }

        private void OnEnable()
        {
            TaskDataManager.OnChanged += OnTaskDataChanged;
            TaskConversationRepository.ConversationChanged += OnConversationChanged;
        }

        private void OnDisable()
        {
            TaskDataManager.OnChanged -= OnTaskDataChanged;
            TaskConversationRepository.ConversationChanged -= OnConversationChanged;
        }

        private void OnTaskDataChanged(TaskChangeEvent evt)
        {
            if (string.IsNullOrEmpty(taskId)) return;
            task = TaskRepository.GetTask(taskId);
            if (task == null) { conversation = null; return; }
            Repaint();
        }

        private void OnConversationChanged(string changedTaskId)
        {
            if (changedTaskId != taskId) return;
            conversation = TaskConversationRepository.Load(taskId);
            Repaint();
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(taskId))
            {
                EditorGUILayout.HelpBox("Open this window from a task's Workspace.", MessageType.Info);
                return;
            }

            task = TaskRepository.GetTask(taskId);
            if (task == null)
            {
                EditorGUILayout.HelpBox("The task no longer exists.", MessageType.Warning);
                return;
            }

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label(task.title, EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("AI Context", EditorStyles.toolbarButton, GUILayout.Width(78)))
                TaskContextPreviewWindow.Open(taskId);
            if (GUILayout.Button("Analyze", EditorStyles.toolbarButton, GUILayout.Width(62)))
            {
                try { GdkTaskEventQueue.RequestContextRefresh(taskId, "Manual analysis requested from Task Conversation"); }
                catch (Exception ex) { Debug.LogError("[Task Manager AI] Could not queue analysis: " + ex.Message); }
            }
            if (GUILayout.Button("AI Settings", EditorStyles.toolbarButton, GUILayout.Width(78)))
                TaskAISettingsWindow.OpenWindow();
            if (GUILayout.Button("Execution", EditorStyles.toolbarButton, GUILayout.Width(72)))
                TaskExecutionWindow.Open(taskId);
            if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60)))
                conversation = TaskConversationRepository.Load(taskId);
            EditorGUILayout.EndHorizontal();

            conversation ??= TaskConversationRepository.Load(taskId);
            DrawRelationships();
            DrawAIPlan();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Conversation", EditorStyles.boldLabel);
            messageScroll = EditorGUILayout.BeginScrollView(messageScroll, GUILayout.ExpandHeight(true));
            if (conversation != null && conversation.messages != null)
            {
                foreach (var message in conversation.messages)
                {
                    if (message == null) continue;
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(message.role) ? "Message" : message.role.ToUpperInvariant(), EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (DateTime.TryParse(message.createdAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var time))
                        GUILayout.Label(time.ToLocalTime().ToString("g"), EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.LabelField(message.content ?? "", EditorStyles.wordWrappedLabel);
                    if (message.referencedTaskIds != null && message.referencedTaskIds.Count > 0)
                    {
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.Label("References:", GUILayout.Width(65));
                        foreach (var refId in message.referencedTaskIds)
                        {
                            var referenced = TaskRepository.GetTask(refId);
                            if (GUILayout.Button(referenced != null ? referenced.title : refId, EditorStyles.linkLabel))
                                Open(refId);
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                    EditorGUILayout.EndVertical();
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.LabelField("New message", EditorStyles.boldLabel);
            draft = EditorGUILayout.TextArea(draft, GUILayout.MinHeight(65));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Reference", GUILayout.Width(58));
            if (GUILayout.Button(GetTaskLabel(messageReferenceTaskId), EditorStyles.popup))
                ShowTaskPicker(id => messageReferenceTaskId = id, taskId);
            if (GUILayout.Button("Clear", GUILayout.Width(48))) messageReferenceTaskId = "";
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(draft)))
            {
                if (GUILayout.Button("Send Message", GUILayout.Width(120), GUILayout.Height(26)))
                {
                    var refs = string.IsNullOrEmpty(messageReferenceTaskId)
                        ? null : new System.Collections.Generic.List<string> { messageReferenceTaskId };
                    if (TaskConversationRepository.AddMessage(taskId, "user", draft, refs))
                    {
                        draft = "";
                        messageReferenceTaskId = "";
                        conversation = TaskConversationRepository.Load(taskId);
                        messageScroll.y = float.MaxValue;
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawAIPlan()
        {
            var record = TaskAIPlanRepository.Load(taskId);
            if (record == null || record.analysis == null) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("AI Draft Plan: " + (string.IsNullOrEmpty(record.analysis.planTitle) ? task.title : record.analysis.planTitle), EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label(record.status, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrWhiteSpace(record.analysis.planSummary))
                EditorGUILayout.LabelField(record.analysis.planSummary, EditorStyles.wordWrappedLabel);
            foreach (var step in record.analysis.steps ?? new System.Collections.Generic.List<TaskAIPlanStep>())
            {
                if (step == null) continue;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(step.title + "  [" + step.risk + "]", EditorStyles.boldLabel);
                if (!string.IsNullOrWhiteSpace(step.description))
                    EditorGUILayout.LabelField(step.description, EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrWhiteSpace(step.targetFiles))
                    EditorGUILayout.LabelField("Target files: " + step.targetFiles, EditorStyles.miniLabel);
                if (!string.IsNullOrWhiteSpace(step.expectedResult))
                    EditorGUILayout.LabelField("Expected: " + step.expectedResult, EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
            }
            if (!string.IsNullOrWhiteSpace(record.analysis.riskNotes))
                EditorGUILayout.HelpBox(record.analysis.riskNotes, MessageType.Warning);
            EditorGUILayout.HelpBox("Draft only. Phase 5 does not execute this plan or modify project files.", MessageType.Info);
            EditorGUILayout.EndVertical();
        }

        private void DrawRelationships()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Related tasks & dependencies", EditorStyles.boldLabel);

            var related = TaskRelationshipService.GetRelated(taskId);
            var dependencies = TaskRelationshipService.GetDependencies(taskId);
            relationScroll = EditorGUILayout.BeginScrollView(relationScroll, GUILayout.MaxHeight(100));
            DrawRelationList("Related", related, TaskRelationshipKind.Related);
            DrawRelationList("Depends on", dependencies, TaskRelationshipKind.DependsOn);
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            targetTaskId = EditorGUILayout.TextField(targetTaskId, GUILayout.MinWidth(100));
            if (GUILayout.Button("Pick", GUILayout.Width(42)))
                ShowTaskPicker(id => targetTaskId = id, taskId);
            relationshipKind = (TaskRelationshipKind)EditorGUILayout.EnumPopup(relationshipKind, GUILayout.Width(105));
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(targetTaskId)))
            {
                if (GUILayout.Button("Link", GUILayout.Width(55)))
                {
                    if (TaskRelationshipService.Link(taskId, targetTaskId.Trim(), relationshipKind))
                    {
                        targetTaskId = "";
                        GUI.FocusControl(null);
                    }
                    else EditorUtility.DisplayDialog("Task Manager", "Could not create this relationship. Check the task ID, duplicate links and dependency cycles.", "OK");
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Paste a Task ID to link it. Related links are informational; DependsOn links are checked for dependency cycles.", MessageType.None);
            EditorGUILayout.EndVertical();
        }

        private static string GetTaskLabel(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Choose task...";
            var card = TaskRepository.GetTask(id);
            return card != null ? card.title : id;
        }

        private static void ShowTaskPicker(Action<string> onSelected, string excludeTaskId)
        {
            var menu = new GenericMenu();
            foreach (var card in TaskRepository.GetTasks(includeArchived: true))
            {
                if (card == null || card.id == excludeTaskId) continue;
                var capturedId = card.id;
                var path = string.IsNullOrWhiteSpace(card.title) ? capturedId : card.title;
                menu.AddItem(new GUIContent(path), false, () => onSelected?.Invoke(capturedId));
            }
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("No other tasks"));
            menu.ShowAsContext();
        }

        private void DrawRelationList(string label, System.Collections.Generic.List<TaskCard> cards, TaskRelationshipKind kind)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            if (cards.Count == 0)
            {
                EditorGUILayout.LabelField("None", EditorStyles.miniLabel);
                return;
            }

            foreach (var card in cards)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(card.title, EditorStyles.linkLabel))
                    Open(card.id);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Unlink", EditorStyles.miniButton, GUILayout.Width(55)))
                    TaskRelationshipService.Unlink(taskId, card.id, kind);
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
#endif
