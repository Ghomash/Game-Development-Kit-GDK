#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    [Serializable]
    public class TaskConversation
    {
        public int schemaVersion = 1;
        public string taskId = "";
        public string conversationId = "";
        public List<TaskConversationMessage> messages = new List<TaskConversationMessage>();
    }

    [Serializable]
    public class TaskConversationMessage
    {
        public string id = Guid.NewGuid().ToString("N");
        public string role = "user";
        public string content = "";
        public string createdAtUtc = DateTime.UtcNow.ToString("o");
        public List<string> referencedTaskIds = new List<string>();
    }

    /// <summary>
    /// Stores one durable transcript per task, independently of board JSON.
    /// Writes atomically and never deletes task data when a transcript is missing.
    /// </summary>
    public static class TaskConversationRepository
    {
        public static event Action<string> ConversationChanged;

        private static string RootPath
        {
            get
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                return Path.Combine(projectRoot, ".gdk", "TaskManager", "conversations");
            }
        }

        private static string GetPath(string taskId)
        {
            if (string.IsNullOrWhiteSpace(taskId) || taskId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Invalid task id.", nameof(taskId));
            return Path.Combine(RootPath, taskId + ".json");
        }

        public static TaskConversation Load(string taskId)
        {
            var task = TaskRepository.GetTask(taskId);
            if (task == null) return null;

            if (string.IsNullOrWhiteSpace(task.conversationId))
            {
                task.conversationId = Guid.NewGuid().ToString("N");
                TaskDataManager.MarkChanged(task, true);
            }

            var path = GetPath(taskId);
            if (File.Exists(path))
            {
                try
                {
                    var json = File.ReadAllText(path);
                    var loaded = JsonUtility.FromJson<TaskConversation>(json);
                    if (loaded != null && loaded.taskId == taskId &&
                        loaded.conversationId == task.conversationId)
                    {
                        loaded.messages ??= new List<TaskConversationMessage>();
                        return loaded;
                    }
                    Debug.LogWarning("[Task Manager] Conversation metadata mismatch; starting an empty transcript.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Task Manager] Could not read conversation: " + ex.Message);
                }
            }

            var conversation = new TaskConversation
            {
                taskId = taskId,
                conversationId = task.conversationId
            };
            Save(conversation);
            return conversation;
        }

        public static bool Save(TaskConversation conversation)
        {
            if (conversation == null || string.IsNullOrWhiteSpace(conversation.taskId)) return false;
            try
            {
                Directory.CreateDirectory(RootPath);
                var path = GetPath(conversation.taskId);
                var temp = path + ".tmp";
                var backup = path + ".bak";
                File.WriteAllText(temp, JsonUtility.ToJson(conversation, true));
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, backup); }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(path, backup, true);
                        File.Copy(temp, path, true);
                        File.Delete(temp);
                    }
                    catch (IOException)
                    {
                        File.Copy(path, backup, true);
                        File.Copy(temp, path, true);
                        File.Delete(temp);
                    }
                }
                else File.Move(temp, path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[Task Manager] Conversation save failed: " + ex);
                return false;
            }
        }

        public static bool AddMessage(string taskId, string role, string content, IList<string> referencedTaskIds = null)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            var conversation = Load(taskId);
            if (conversation == null) return false;

            var message = new TaskConversationMessage
            {
                role = string.IsNullOrWhiteSpace(role) ? "user" : role.Trim(),
                content = content.Trim()
            };
            if (referencedTaskIds != null)
                foreach (var id in referencedTaskIds)
                    if (!string.IsNullOrWhiteSpace(id) && !message.referencedTaskIds.Contains(id))
                        message.referencedTaskIds.Add(id);

            conversation.messages.Add(message);
            bool saved = Save(conversation);
            if (saved)
            {
                ConversationChanged?.Invoke(taskId);
                try { GdkTaskEventQueue.Enqueue(taskId, GdkTaskEventType.ConversationMessageAdded, message.id); }
                catch (Exception ex) { Debug.LogError("[Task Manager] Could not enqueue conversation event: " + ex.Message); }
            }
            return saved;
        }
    }

    public enum TaskRelationshipKind { Related, DependsOn }

    /// <summary>Uses the existing relatedTaskIds/dependencyTaskIds fields as the canonical graph.</summary>
    public static class TaskRelationshipService
    {
        public static bool Link(string sourceTaskId, string targetTaskId, TaskRelationshipKind kind)
        {
            if (string.IsNullOrWhiteSpace(sourceTaskId) || string.IsNullOrWhiteSpace(targetTaskId) ||
                sourceTaskId == targetTaskId) return false;

            var source = TaskRepository.GetTask(sourceTaskId);
            var target = TaskRepository.GetTask(targetTaskId);
            if (source == null || target == null) return false;

            var ids = kind == TaskRelationshipKind.DependsOn
                ? (source.dependencyTaskIds ??= new List<string>())
                : (source.relatedTaskIds ??= new List<string>());

            if (ids.Contains(targetTaskId)) return false;
            if (kind == TaskRelationshipKind.DependsOn && WouldCreateCycle(sourceTaskId, targetTaskId))
                return false;

            TaskHistory.CaptureBeforeChange();
            ids.Add(targetTaskId);
            source.Touch();
            TaskDataManager.MarkChanged(source, true);
            return true;
        }

        public static bool Unlink(string sourceTaskId, string targetTaskId, TaskRelationshipKind kind)
        {
            var source = TaskRepository.GetTask(sourceTaskId);
            if (source == null) return false;
            var ids = kind == TaskRelationshipKind.DependsOn ? source.dependencyTaskIds : source.relatedTaskIds;
            if (ids == null || !ids.Contains(targetTaskId)) return false;

            TaskHistory.CaptureBeforeChange();
            ids.Remove(targetTaskId);
            source.Touch();
            TaskDataManager.MarkChanged(source, true);
            return true;
        }

        public static List<TaskCard> GetRelated(string taskId)
        {
            var task = TaskRepository.GetTask(taskId);
            var result = new List<TaskCard>();
            if (task == null) return result;
            foreach (var id in task.relatedTaskIds ?? new List<string>())
            {
                var linked = TaskRepository.GetTask(id);
                if (linked != null) result.Add(linked);
            }
            return result;
        }

        public static List<TaskCard> GetDependencies(string taskId)
        {
            var task = TaskRepository.GetTask(taskId);
            var result = new List<TaskCard>();
            if (task == null) return result;
            foreach (var id in task.dependencyTaskIds ?? new List<string>())
            {
                var linked = TaskRepository.GetTask(id);
                if (linked != null) result.Add(linked);
            }
            return result;
        }

        private static bool WouldCreateCycle(string sourceId, string targetId)
        {
            // Adding source -> target as a dependency is invalid if target already depends
            // (directly or transitively) on source.
            var visited = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(targetId);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (id == sourceId) return true;
                if (!visited.Add(id)) continue;
                var card = TaskRepository.GetTask(id);
                foreach (var dependency in card?.dependencyTaskIds ?? new List<string>())
                    if (!string.IsNullOrWhiteSpace(dependency)) stack.Push(dependency);
            }
            return false;
        }
    }
}
#endif
