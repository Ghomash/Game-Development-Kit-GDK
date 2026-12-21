using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public enum TaskPriority { Low, Medium, High, Critical }
    public enum TaskType { Task, Bug, Feature, Improvement, Art, Animation, Audio, Code, LevelDesign, QA, Optimization, TechDebt, Research }
    public enum BoardSortMode { Manual, Priority, DueDate, Title, Updated }
    public enum TaskCardDisplayMode { Summary, Detail, Checklist, All }
    public enum TaskViewDensity { Comfortable, Compact, Dense }
    public enum TaskStatusKind { Backlog, Ready, InProgress, Blocked, Review, QA, Done }
    public enum TaskMilestoneKind { Sprint, Release, Milestone }

    [Serializable]
    public class TaskLabel
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "Label";
        public Color color = new Color(0.35f, 0.65f, 0.95f);
    }

    [Serializable]
    public class ChecklistItem
    {
        public string id = Guid.NewGuid().ToString("N");
        public string text = "New item";
        public bool isDone;
    }

    public enum TaskAttachmentRole { Editable, Reference, Context }
    public enum TaskAttachmentPermission { ReadOnly, Editable }
    public enum TaskAttachmentResourceType { Unknown, Asset, SceneObject, Script, Prefab, Scene, Material, Texture, Audio, Animation, ScriptableObject, GameObject, Component }

    [Serializable]
    public class TaskAttachment
    {
        public string attachmentId = Guid.NewGuid().ToString("N");
        public string globalObjectIdString;
        public string assetGuid;
        public long localFileId;
        public string displayName;
        public string assetPath;
        public string lastKnownPath;
        public string contentHash;
        public int lineNumber = -1;
        public string scenePath;
        public string hierarchyPath;
        public string componentType;
        public TaskAttachmentRole role = TaskAttachmentRole.Reference;
        public TaskAttachmentPermission permission = TaskAttachmentPermission.ReadOnly;
        public TaskAttachmentResourceType resourceType = TaskAttachmentResourceType.Unknown;

        public UnityEngine.Object GetObject()
        {
#if UNITY_EDITOR
            return TaskAttachmentResolver.Resolve(this);
#else
            return null;
#endif
        }

        public bool IsValid() => GetObject() != null;

        public enum AttachmentType { Asset, SceneObject, Unknown }
        public AttachmentType GetAttachmentType()
        {
            if (resourceType == TaskAttachmentResourceType.SceneObject || !string.IsNullOrEmpty(scenePath))
                return AttachmentType.SceneObject;
            if (!string.IsNullOrEmpty(assetGuid) || !string.IsNullOrEmpty(assetPath))
                return AttachmentType.Asset;
            var obj = GetObject();
            if (obj == null) return AttachmentType.Unknown;
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.Contains(obj) ? AttachmentType.Asset : AttachmentType.SceneObject;
#else
            return AttachmentType.Unknown;
#endif
        }

        public static TaskAttachment FromObject(UnityEngine.Object obj, int lineNumber = -1)
        {
            if (obj == null) return null;
#if UNITY_EDITOR
            var id = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(obj);
            var path = UnityEditor.AssetDatabase.GetAssetPath(obj);
            string guid = null;
            long localId = 0;
            bool isAsset = UnityEditor.AssetDatabase.Contains(obj);
            if (isAsset)
                UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out guid, out localId);

            var go = obj as GameObject ?? (obj as Component)?.gameObject;
            var att = new TaskAttachment
            {
                globalObjectIdString = id.ToString(),
                assetGuid = guid,
                localFileId = localId,
                displayName = lineNumber >= 0 ? $"{obj.name}:{lineNumber}" : obj.name,
                assetPath = path,
                lastKnownPath = path,
                lineNumber = lineNumber,
                resourceType = TaskAttachmentResolver.GetResourceType(obj, isAsset),
                role = TaskAttachmentRole.Reference,
                permission = TaskAttachmentPermission.ReadOnly
            };
            if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                att.contentHash = TaskAttachmentResolver.ComputeFileHash(path);
            if (go != null)
            {
                if (go.scene.IsValid()) att.scenePath = go.scene.path;
                att.hierarchyPath = BuildHierarchyPath(go.transform);
                if (obj is Component component) att.componentType = component.GetType().FullName;
            }
            return att;
#else
            return null;
#endif
        }

#if UNITY_EDITOR
        private static string BuildHierarchyPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
#endif

        public TaskAttachment Clone() => new TaskAttachment
        {
            attachmentId = attachmentId,
            globalObjectIdString = globalObjectIdString,
            assetGuid = assetGuid,
            localFileId = localFileId,
            displayName = displayName,
            assetPath = assetPath,
            lastKnownPath = lastKnownPath,
            contentHash = contentHash,
            lineNumber = lineNumber,
            scenePath = scenePath,
            hierarchyPath = hierarchyPath,
            componentType = componentType,
            role = role,
            permission = permission,
            resourceType = resourceType
        };

        public Texture2D GetThumbnail()
        {
#if UNITY_EDITOR
            var obj = GetObject();
            if (obj == null) return null;
            if (obj is Texture2D tex) return tex;
            if (obj is Sprite sprite) return sprite.texture;
            var preview = UnityEditor.AssetPreview.GetAssetPreview(obj);
            return preview != null ? preview : UnityEditor.AssetPreview.GetMiniThumbnail(obj);
#else
            return null;
#endif
        }
    }

    [Serializable]
    public class CommentEntry
    {
        public string id = Guid.NewGuid().ToString("N");
        public string author = "User";
        public string text;
        public string timestamp;
    }

    [Serializable]
    public class TaskCard
    {
        public string id = Guid.NewGuid().ToString("N");
        // Stable conversation identity; conversation content is stored separately from task board data.
        public string conversationId = "";
        public string title = "New Task";
        [TextArea] public string description = "";
        public TaskPriority priority = TaskPriority.Medium;
        public TaskType type = TaskType.Task;
        public string assignee = "";
        public float order;

        public long createdAtUtcTicks = DateTime.UtcNow.Ticks;
        public long updatedAtUtcTicks = DateTime.UtcNow.Ticks;

        public List<ChecklistItem> checklist = new List<ChecklistItem>();
        public List<TaskLabel> labels = new List<TaskLabel>();
        public string dueDate = "";
        public List<TaskAttachment> attachments = new List<TaskAttachment>();
        public List<CommentEntry> comments = new List<CommentEntry>();
        public List<string> dependencyTaskIds = new List<string>();

        public int estimateMinutes;
        public bool favorite;
        public bool archived;
        public bool showChecklistInBoard;
        public bool blocked;
        public string templateId = "";
        public string milestoneId = "";
        public string sprintId = "";
        public string statusOverride = "";
        public string sourceConsoleMessage = "";
        public string sourceStackTrace = "";
        public string sourceAssetPath = "";
        public string sourceScenePath = "";
        public List<string> relatedTaskIds = new List<string>();
        public int actualMinutes;
        public bool pinned;

        public int ChecklistDoneCount
        {
            get
            {
                if (checklist == null) return 0;
                int done = 0;
                foreach (var item in checklist) if (item != null && item.isDone) done++;
                return done;
            }
        }

        public float ChecklistProgress => checklist == null || checklist.Count == 0 ? 0f : ChecklistDoneCount / (float)checklist.Count;
        public bool IsFullyDone => checklist != null && checklist.Count > 0 && ChecklistDoneCount == checklist.Count;

        public DateTime CreatedAt => createdAtUtcTicks > 0 ? new DateTime(createdAtUtcTicks, DateTimeKind.Utc).ToLocalTime() : DateTime.Now;
        public DateTime UpdatedAt => updatedAtUtcTicks > 0 ? new DateTime(updatedAtUtcTicks, DateTimeKind.Utc).ToLocalTime() : CreatedAt;

        public void Touch()
        {
            if (createdAtUtcTicks <= 0) createdAtUtcTicks = DateTime.UtcNow.Ticks;
            updatedAtUtcTicks = DateTime.UtcNow.Ticks;
        }
    }

    [Serializable]
    public class TaskList
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "New List";
        public List<TaskCard> cards = new List<TaskCard>();
        public int wipLimit;
        public bool collapsed;
    }

    [Serializable]
    public class TaskBoard
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "New Board";
        public List<TaskList> lists = new List<TaskList>();
        public List<TaskLabel> globalLabels = new List<TaskLabel>();
        public BoardSortMode sortMode = BoardSortMode.Manual;
        public bool showThumbnails = true;
        public bool showSceneMarkers = true;
        public TaskCardDisplayMode cardDisplayMode = TaskCardDisplayMode.Summary;
        public TaskViewDensity cardDensity = TaskViewDensity.Comfortable;
        public bool showLabels = true;
        public bool showAssignee = true;
        public bool showEstimate = true;
        public bool showReferences = true;
        public bool showDueDate = true;
        public string workspaceProfileId = "";
        public List<TaskSavedFilter> savedFilters = new List<TaskSavedFilter>();
        public List<TaskMilestone> milestones = new List<TaskMilestone>();
        public List<TaskTemplate> templates = new List<TaskTemplate>();
    }

    [Serializable]
    public class TaskManagerData
    {
        public int dataVersion = 8;
        public List<TaskBoard> boards = new List<TaskBoard>();
        public string activeBoardId;
        public string activeUser = "User";
        public List<TaskTemplate> templates = new List<TaskTemplate>();
        public List<TaskWorkspaceProfile> workspaceProfiles = new List<TaskWorkspaceProfile>();
        public List<TaskMilestone> milestones = new List<TaskMilestone>();
        public List<TaskActivityEntry> activity = new List<TaskActivityEntry>();
    }

    [Serializable]
    public class TaskTemplateChecklist
    {
        public string text = "New step";
        public bool required;
    }

    [Serializable]
    public class TaskTemplate
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "New Template";
        public string description = "";
        public TaskType type = TaskType.Task;
        public TaskPriority priority = TaskPriority.Medium;
        public string defaultListName = "Backlog";
        public int estimateMinutes;
        public List<string> defaultLabels = new List<string>();
        public List<TaskTemplateChecklist> checklist = new List<TaskTemplateChecklist>();
        public string titleFormat = "{ObjectName}";
        public string descriptionFormat = "";
        public bool requireUnityReference;
    }

    [Serializable]
    public class TaskWorkspaceProfile
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "Custom Workspace";
        public string description = "";
        public List<string> boardNames = new List<string>();
        public List<string> defaultLists = new List<string>();
        public List<string> templateIds = new List<string>();
        public List<string> labelNames = new List<string>();
    }

    [Serializable]
    public class TaskSavedFilter
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "My Filter";
        public string query = "";
    }

    [Serializable]
    public class TaskMilestone
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "New Milestone";
        public TaskMilestoneKind kind = TaskMilestoneKind.Milestone;
        public string startDate = "";
        public string endDate = "";
        public string version = "";
        public bool closed;
    }

    [Serializable]
    public class TaskActivityEntry
    {
        public string id = Guid.NewGuid().ToString("N");
        public string taskId = "";
        public string action = "Updated";
        public string message = "";
        public string author = "User";
        public string timestamp = "";
    }

    [Serializable]
    public class TaskGameProjectTemplate
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "Game Project";
        public string description = "";
        public List<string> boards = new List<string>();
        public List<string> lists = new List<string>();
        public List<TaskTemplate> templates = new List<TaskTemplate>();
        public List<TaskLabel> labels = new List<TaskLabel>();
    }
}
