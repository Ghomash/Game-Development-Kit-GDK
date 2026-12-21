#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    [Serializable]
    public class TaskContextAttachment
    {
        public string attachmentId = "";
        public string displayName = "";
        public string resourceType = "";
        public string role = "";
        public string permission = "";
        public string state = "";
        public string assetPath = "";
        public string componentType = "";
        public string hierarchyPath = "";
        public string textContent = "";
        public bool contentTruncated;
    }

    [Serializable]
    public class TaskContextRelatedTask
    {
        public string taskId = "";
        public string title = "";
        public string description = "";
        public string relation = "";
        public string status = "";
    }

    [Serializable]
    public class TaskContextSnapshot
    {
        public int schemaVersion = 1;
        public string generatedAtUtc = DateTime.UtcNow.ToString("o");
        public string taskId = "";
        public string title = "";
        public string description = "";
        public string priority = "";
        public string type = "";
        public string assignee = "";
        public string dueDate = "";
        public string sourceList = "";
        public string sourceBoard = "";
        public List<string> labels = new List<string>();
        public List<string> checklist = new List<string>();
        public List<TaskContextAttachment> attachments = new List<TaskContextAttachment>();
        public List<TaskContextRelatedTask> relatedTasks = new List<TaskContextRelatedTask>();
        public List<TaskConversationMessage> recentMessages = new List<TaskConversationMessage>();
        public List<string> warnings = new List<string>();
    }

    /// <summary>
    /// Builds a bounded, serializable context package for a future AI provider.
    /// It gathers only task-scoped information and never executes project changes.
    /// </summary>
    public static class TaskContextBuilder
    {
        public const int DefaultMaxCharacters = 24000;
        private const int MaxTextPerAttachment = 8000;
        private const int MaxRecentMessages = 20;

        public static TaskContextSnapshot Build(string taskId, int maxCharacters = DefaultMaxCharacters)
        {
            var task = TaskRepository.GetTask(taskId);
            if (task == null) return null;

            var snapshot = new TaskContextSnapshot
            {
                taskId = task.id,
                title = task.title ?? "",
                description = task.description ?? "",
                priority = task.priority.ToString(),
                type = task.type.ToString(),
                assignee = task.assignee ?? "",
                dueDate = task.dueDate ?? ""
            };

            FindLocation(taskId, out snapshot.sourceBoard, out snapshot.sourceList);

            foreach (var label in task.labels ?? new List<TaskLabel>())
                if (label != null && !string.IsNullOrWhiteSpace(label.name))
                    snapshot.labels.Add(label.name);

            foreach (var item in task.checklist ?? new List<ChecklistItem>())
                if (item != null)
                    snapshot.checklist.Add((item.isDone ? "[x] " : "[ ] ") + (item.text ?? ""));

            foreach (var attachment in task.attachments ?? new List<TaskAttachment>())
            {
                if (attachment == null) continue;
                snapshot.attachments.Add(BuildAttachment(attachment, snapshot.warnings));
            }

            AddRelations(snapshot, task.relatedTaskIds, "Related");
            AddRelations(snapshot, task.dependencyTaskIds, "DependsOn");

            try
            {
                var conversation = TaskConversationRepository.Load(taskId);
                if (conversation?.messages != null)
                {
                    snapshot.recentMessages = conversation.messages
                        .Where(m => m != null)
                        .OrderByDescending(m => m.createdAtUtc)
                        .Take(MaxRecentMessages)
                        .Reverse()
                        .Select(CloneMessage).ToList();

                    foreach (var message in snapshot.recentMessages)
                        AddRelations(snapshot, message.referencedTaskIds, "MessageReference");
                }
            }
            catch (Exception ex) { snapshot.warnings.Add("Conversation could not be loaded: " + ex.Message); }

            EnforceBudget(snapshot, Mathf.Max(2000, maxCharacters));
            return snapshot;
        }

        public static string BuildText(string taskId, int maxCharacters = DefaultMaxCharacters)
        {
            var snapshot = Build(taskId, maxCharacters);
            return snapshot == null ? "" : ToPromptText(snapshot, maxCharacters);
        }

        public static string ToPromptText(TaskContextSnapshot context, int maxCharacters = DefaultMaxCharacters)
        {
            if (context == null) return "";
            var sb = new StringBuilder();
            Append(sb, "TASK CONTEXT", 100, maxCharacters);
            Append(sb, "Task ID: " + context.taskId, 300, maxCharacters);
            Append(sb, "Title: " + context.title, 500, maxCharacters);
            Append(sb, "Type: " + context.type + " | Priority: " + context.priority, 300, maxCharacters);
            Append(sb, "Board/List: " + context.sourceBoard + " / " + context.sourceList, 500, maxCharacters);
            Append(sb, "Assignee: " + context.assignee + " | Due: " + context.dueDate, 300, maxCharacters);
            Append(sb, "Description:\n" + context.description, 5000, maxCharacters);

            if (context.labels.Count > 0) Append(sb, "Labels: " + string.Join(", ", context.labels), 1000, maxCharacters);
            if (context.checklist.Count > 0) Append(sb, "Checklist:\n- " + string.Join("\n- ", context.checklist), 2500, maxCharacters);

            foreach (var a in context.attachments)
            {
                Append(sb, "\nATTACHMENT: " + a.displayName, 500, maxCharacters);
                Append(sb, "Type: " + a.resourceType + " | Role: " + a.role + " | Permission: " + a.permission + " | State: " + a.state, 500, maxCharacters);
                Append(sb, "Path: " + a.assetPath, 500, maxCharacters);
                if (!string.IsNullOrEmpty(a.componentType)) Append(sb, "Component: " + a.componentType, 300, maxCharacters);
                if (!string.IsNullOrEmpty(a.hierarchyPath)) Append(sb, "Hierarchy: " + a.hierarchyPath, 500, maxCharacters);
                if (!string.IsNullOrEmpty(a.textContent)) Append(sb, "Text content:\n" + a.textContent, MaxTextPerAttachment, maxCharacters);
                if (a.contentTruncated) Append(sb, "[Attachment text truncated]", 100, maxCharacters);
            }

            foreach (var r in context.relatedTasks)
                Append(sb, "RELATED TASK [" + r.relation + "]: " + r.title + " (" + r.taskId + ")\n" + r.description, 1200, maxCharacters);

            foreach (var m in context.recentMessages)
            {
                string refs = m.referencedTaskIds == null || m.referencedTaskIds.Count == 0
                    ? "" : " | References: " + string.Join(", ", m.referencedTaskIds);
                Append(sb, "CONVERSATION [" + m.role + "]: " + m.content + refs, 1500, maxCharacters);
            }

            foreach (var warning in context.warnings)
                Append(sb, "CONTEXT WARNING: " + warning, 500, maxCharacters);

            return sb.ToString();
        }

        private static TaskContextAttachment BuildAttachment(TaskAttachment a, List<string> warnings)
        {
            var state = TaskAttachmentResolver.GetState(a);
            var result = new TaskContextAttachment
            {
                attachmentId = a.attachmentId ?? "",
                displayName = a.displayName ?? "",
                resourceType = a.resourceType.ToString(),
                role = a.role.ToString(),
                permission = a.permission.ToString(),
                state = state.ToString(),
                assetPath = ResolvePath(a),
                componentType = a.componentType ?? "",
                hierarchyPath = a.hierarchyPath ?? ""
            };

            if (state == TaskAttachmentState.Missing)
            {
                warnings.Add("Attachment is missing or unresolved: " + result.displayName);
                return result;
            }

            // Only text-like assets are read into context. Binary assets are represented by metadata.
            if (a.role == TaskAttachmentRole.Context || a.role == TaskAttachmentRole.Editable)
            {
                var path = result.assetPath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path) &&
                    (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".shader", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".compute", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        var content = File.ReadAllText(path);
                        result.contentTruncated = content.Length > MaxTextPerAttachment;
                        result.textContent = result.contentTruncated ? content.Substring(0, MaxTextPerAttachment) : content;
                    }
                    catch (Exception ex) { warnings.Add("Could not read attachment '" + result.displayName + "': " + ex.Message); }
                }
            }
            return result;
        }

        private static string ResolvePath(TaskAttachment attachment)
        {
            if (!string.IsNullOrEmpty(attachment.assetGuid))
            {
                var path = AssetDatabase.GUIDToAssetPath(attachment.assetGuid);
                if (!string.IsNullOrEmpty(path))
                    return Path.GetFullPath(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path));
            }
            if (!string.IsNullOrEmpty(attachment.assetPath))
                return Path.GetFullPath(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), attachment.assetPath));
            if (!string.IsNullOrEmpty(attachment.lastKnownPath))
                return attachment.lastKnownPath;
            return "";
        }

        private static void AddRelations(TaskContextSnapshot snapshot, List<string> ids, string relation)
        {
            foreach (var id in ids ?? new List<string>())
            {
                var linked = TaskRepository.GetTask(id);
                if (linked == null)
                {
                    snapshot.warnings.Add("Referenced task could not be found: " + id);
                    continue;
                }
                snapshot.relatedTasks.Add(new TaskContextRelatedTask
                {
                    taskId = linked.id,
                    title = linked.title ?? "",
                    description = linked.description ?? "",
                    relation = relation,
                    status = linked.statusOverride ?? ""
                });
            }
        }

        private static void FindLocation(string taskId, out string boardName, out string listName)
        {
            boardName = "";
            listName = "";
            foreach (var board in TaskDataManager.Data.boards ?? new List<TaskBoard>())
            foreach (var list in board?.lists ?? new List<TaskList>())
            if (list?.cards != null && list.cards.Any(c => c != null && c.id == taskId))
            {
                boardName = board.name ?? "";
                listName = list.name ?? "";
                return;
            }
        }

        private static TaskConversationMessage CloneMessage(TaskConversationMessage m)
        {
            return new TaskConversationMessage
            {
                id = m.id, role = m.role, content = m.content,
                createdAtUtc = m.createdAtUtc,
                referencedTaskIds = m.referencedTaskIds == null ? new List<string>() : new List<string>(m.referencedTaskIds)
            };
        }

        private static void EnforceBudget(TaskContextSnapshot context, int maxCharacters)
        {
            // Deterministic trimming: older messages first, then attachment text.
            while (ToPromptText(context, maxCharacters + 1).Length > maxCharacters && context.recentMessages.Count > 0)
                context.recentMessages.RemoveAt(0);
            foreach (var a in context.attachments)
            {
                if (ToPromptText(context, maxCharacters + 1).Length <= maxCharacters) break;
                if (!string.IsNullOrEmpty(a.textContent))
                {
                    a.textContent = a.textContent.Length > 1000 ? a.textContent.Substring(0, 1000) : "";
                    a.contentTruncated = true;
                }
            }
        }

        private static void Append(StringBuilder sb, string text, int sectionLimit, int totalLimit)
        {
            if (sb.Length >= totalLimit) return;
            text = text ?? "";
            int available = Math.Min(sectionLimit, totalLimit - sb.Length - 1);
            if (available <= 0) return;
            if (text.Length > available) text = text.Substring(0, available) + "…";
            sb.AppendLine(text);
        }
    }

    public class TaskContextPreviewWindow : EditorWindow
    {
        private string taskId;
        private string preview = "";
        private Vector2 scroll;

        public static void Open(string id)
        {
            var window = GetWindow<TaskContextPreviewWindow>("Task Context Preview");
            window.taskId = id;
            window.minSize = new Vector2(520, 420);
            window.Refresh();
            window.Show();
        }

        private void Refresh()
        {
            preview = TaskContextBuilder.BuildText(taskId);
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Context Preview", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Refresh();
            if (GUILayout.Button("Copy", EditorStyles.toolbarButton)) EditorGUIUtility.systemCopyBuffer = preview ?? "";
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("This is the bounded context package that a future AI Gateway consumer can receive. No AI request or project modification is performed in this phase.", MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(preview ?? "", GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
