#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    /// <summary>Application service for adding, removing and maintaining Task attachments.</summary>
    public static class TaskAttachmentService
    {
        public static bool TryAdd(TaskCard task, UnityEngine.Object resource, out TaskAttachment attachment)
        {
            attachment = null;
            if (task == null || resource == null) return false;

            var candidate = TaskAttachment.FromObject(resource);
            if (candidate == null) return false;

            task.attachments ??= new List<TaskAttachment>();
            bool exists = task.attachments.Any(existing => existing != null &&
                ((!string.IsNullOrEmpty(candidate.assetGuid) &&
                  existing.assetGuid == candidate.assetGuid &&
                  existing.localFileId == candidate.localFileId) ||
                 (!string.IsNullOrEmpty(candidate.globalObjectIdString) &&
                  existing.globalObjectIdString == candidate.globalObjectIdString)));

            if (exists) return false;
            task.attachments.Add(candidate);
            attachment = candidate;
            try { GdkTaskEventQueue.Enqueue(task.id, GdkTaskEventType.AttachmentAdded, candidate.attachmentId); }
            catch (Exception ex) { Debug.LogError("[Task Manager] Could not enqueue attachment event: " + ex.Message); }
            return true;
        }

        public static bool Remove(TaskCard task, TaskAttachment attachment)
        {
            return task?.attachments != null && attachment != null && task.attachments.Remove(attachment);
        }

        public static bool Refresh(TaskAttachment attachment)
        {
            bool refreshed = TaskAttachmentResolver.RefreshIdentity(attachment);
            if (refreshed)
            {
                var task = TaskRepository.GetTasks(includeArchived: true)
                    .FirstOrDefault(t => t != null && t.attachments != null && t.attachments.Contains(attachment));
                if (task != null)
                {
                    try { GdkTaskEventQueue.Enqueue(task.id, GdkTaskEventType.AttachmentChanged, attachment.attachmentId); }
                    catch (Exception ex) { Debug.LogError("[Task Manager] Could not enqueue attachment refresh event: " + ex.Message); }
                }
            }
            return refreshed;
        }

        public static int CountMissing(IEnumerable<TaskAttachment> attachments)
        {
            return (attachments ?? Enumerable.Empty<TaskAttachment>())
                .Count(a => a == null || TaskAttachmentResolver.GetState(a) == TaskAttachmentState.Missing);
        }

        public static void SetRole(TaskAttachment attachment, TaskAttachmentRole role)
        {
            if (attachment != null) attachment.role = role;
        }

        public static void SetPermission(TaskAttachment attachment, TaskAttachmentPermission permission)
        {
            if (attachment != null) attachment.permission = permission;
        }
    }
}
#endif
