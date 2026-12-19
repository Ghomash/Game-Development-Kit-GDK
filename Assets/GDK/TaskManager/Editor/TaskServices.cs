using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public static class TaskActivityService
    {
        public static void Add(TaskCard card, string action, string message = null)
        {
            if (card == null) return;
            var data = TaskDataManager.Data;
            if (data.activity == null) data.activity = new List<TaskActivityEntry>();
            data.activity.Add(new TaskActivityEntry
            {
                taskId = card.id,
                action = action ?? "Updated",
                message = message ?? "",
                author = string.IsNullOrWhiteSpace(data.activeUser) ? "User" : data.activeUser,
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            if (data.activity.Count > 1000) data.activity.RemoveRange(0, data.activity.Count - 1000);
        }

        public static IEnumerable<TaskActivityEntry> ForTask(TaskCard card, int count = 25)
        {
            if (card == null || TaskDataManager.Data.activity == null) return Enumerable.Empty<TaskActivityEntry>();
            return TaskDataManager.Data.activity.Where(a => a != null && a.taskId == card.id).OrderByDescending(a => a.timestamp).Take(count);
        }
    }

    public static class TaskTemplateService
    {
        public static void EnsureDefaults(TaskManagerData data)
        {
            if (data.templates == null) data.templates = new List<TaskTemplate>();
            foreach (var t in Defaults())
                if (!data.templates.Any(x => x != null && string.Equals(x.name, t.name, StringComparison.OrdinalIgnoreCase))) data.templates.Add(t);
        }

        public static TaskTemplate Find(string id)
        {
            EnsureDefaults(TaskDataManager.Data);
            return TaskDataManager.Data.templates.FirstOrDefault(t => t != null && t.id == id);
        }

        public static TaskCard CreateCard(TaskTemplate t, string objectName = "", string sceneName = "", string componentName = "")
        {
            t = t ?? Defaults().First();
            var card = new TaskCard
            {
                title = Expand(t.titleFormat, objectName, sceneName, componentName),
                description = Expand(t.descriptionFormat, objectName, sceneName, componentName),
                type = t.type,
                priority = t.priority,
                estimateMinutes = t.estimateMinutes,
                templateId = t.id
            };
            foreach (var item in t.checklist ?? new List<TaskTemplateChecklist>())
                card.checklist.Add(new ChecklistItem { text = item.text, isDone = false });
            return card;
        }

        private static string Expand(string value, string objectName, string sceneName, string componentName)
        {
            return (value ?? "")
                .Replace("{ObjectName}", objectName ?? "")
                .Replace("{SceneName}", sceneName ?? "")
                .Replace("{ComponentName}", componentName ?? "")
                .Replace("{Date}", DateTime.Now.ToString("yyyy-MM-dd"))
                .Replace("{User}", TaskDataManager.Data.activeUser ?? "User");
        }

        public static List<TaskTemplate> Defaults()
        {
            return new List<TaskTemplate>
            {
                new TaskTemplate { name = "Bug Report", type = TaskType.Bug, priority = TaskPriority.High, titleFormat = "Fix {ObjectName}", descriptionFormat = "Expected:\n\nActual:\n\nReproduction steps:\n", defaultListName = "Backlog", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Reproduce issue", required = true }, new TaskTemplateChecklist { text = "Identify cause", required = true }, new TaskTemplateChecklist { text = "Implement fix", required = true }, new TaskTemplateChecklist { text = "Regression test", required = true }, new TaskTemplateChecklist { text = "Verify", required = true } } },
                new TaskTemplate { name = "Feature", type = TaskType.Feature, priority = TaskPriority.Medium, titleFormat = "Implement {ObjectName}", defaultListName = "Ready", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Define acceptance criteria", required = true }, new TaskTemplateChecklist { text = "Prototype", required = false }, new TaskTemplateChecklist { text = "Implement", required = true }, new TaskTemplateChecklist { text = "QA", required = true } } },
                new TaskTemplate { name = "Vehicle Physics Bug", type = TaskType.Bug, priority = TaskPriority.High, titleFormat = "Vehicle physics: {ObjectName}", descriptionFormat = "Surface:\nSlope:\nSpeed:\nExpected:\nActual:\n", defaultListName = "Backlog", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Reproduce on flat", required = true }, new TaskTemplateChecklist { text = "Reproduce on slope", required = true }, new TaskTemplateChecklist { text = "Check physics values", required = true }, new TaskTemplateChecklist { text = "Fix", required = true }, new TaskTemplateChecklist { text = "Test mobile", required = true } } },
                new TaskTemplate { name = "Art Asset", type = TaskType.Art, priority = TaskPriority.Medium, titleFormat = "Create {ObjectName}", defaultListName = "Backlog", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Concept", required = true }, new TaskTemplateChecklist { text = "Create asset", required = true }, new TaskTemplateChecklist { text = "Import settings", required = true }, new TaskTemplateChecklist { text = "Integrate in game", required = true }, new TaskTemplateChecklist { text = "QA", required = true } } },
                new TaskTemplate { name = "Level Design", type = TaskType.LevelDesign, priority = TaskPriority.Medium, titleFormat = "Level work: {ObjectName}", defaultListName = "Ready", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Blockout", required = true }, new TaskTemplateChecklist { text = "Gameplay pass", required = true }, new TaskTemplateChecklist { text = "Visual pass", required = false }, new TaskTemplateChecklist { text = "Performance pass", required = true }, new TaskTemplateChecklist { text = "QA", required = true } } },
                new TaskTemplate { name = "Performance Issue", type = TaskType.Optimization, priority = TaskPriority.High, titleFormat = "Optimize {ObjectName}", descriptionFormat = "Before:\nFPS:\nCPU:\nGPU:\nMemory:\nAfter:\n", defaultListName = "Backlog", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Profile", required = true }, new TaskTemplateChecklist { text = "Identify bottleneck", required = true }, new TaskTemplateChecklist { text = "Optimize", required = true }, new TaskTemplateChecklist { text = "Compare before/after", required = true } } },
                new TaskTemplate { name = "QA Test", type = TaskType.QA, priority = TaskPriority.Medium, titleFormat = "QA: {ObjectName}", defaultListName = "QA", checklist = new List<TaskTemplateChecklist> { new TaskTemplateChecklist { text = "Happy path", required = true }, new TaskTemplateChecklist { text = "Edge cases", required = true }, new TaskTemplateChecklist { text = "Mobile test", required = false }, new TaskTemplateChecklist { text = "Pass / Fail recorded", required = true } } }
            };
        }
    }

    public static class TaskWorkspaceService
    {
        public static void EnsureProfiles(TaskManagerData data)
        {
            if (data.workspaceProfiles == null) data.workspaceProfiles = new List<TaskWorkspaceProfile>();
            if (data.workspaceProfiles.Count > 0) return;
            data.workspaceProfiles.Add(MakeProfile("2D Game", "Backlog|Ready|In Progress|Review|QA|Done", "Gameplay|Art|Levels|UI|Audio|QA|Bugs|Optimization"));
            data.workspaceProfiles.Add(MakeProfile("3D Game", "Backlog|Ready|In Progress|Review|QA|Done", "Gameplay|Art|Levels|Lighting|Audio|QA|Bugs|Optimization"));
            data.workspaceProfiles.Add(MakeProfile("Racing Game", "Backlog|Ready|In Progress|Review|QA|Done", "Vehicles|Physics|Levels|Art|UI|Audio|QA|Bugs|Optimization"));
            data.workspaceProfiles.Add(MakeProfile("Mobile Game", "Backlog|Ready|In Progress|Review|QA|Done", "Gameplay|UI|Art|Monetization|Analytics|Performance|QA|Bugs"));
        }

        private static TaskWorkspaceProfile MakeProfile(string name, string lists, string boards)
        {
            return new TaskWorkspaceProfile
            {
                name = name,
                defaultLists = lists.Split('|').ToList(),
                boardNames = boards.Split('|').ToList()
            };
        }

        public static TaskBoard CreateBoardFromProfile(TaskWorkspaceProfile profile, string projectName)
        {
            var board = TaskManagerWindow.CreateGameDevTemplate(projectName);
            board.lists.Clear();
            foreach (var listName in profile.defaultLists) board.lists.Add(new TaskList { name = listName });
            LabelPresetLibrary.AddMissingToBoard(board);
            board.templates = TaskTemplateService.Defaults();
            board.workspaceProfileId = profile.id;
            return board;
        }
    }

    public static class TaskProjectBootstrapService
    {
        public static void CreateWorkspace(TaskWorkspaceProfile profile, string projectName)
        {
            if (profile == null) return;
            var board = TaskWorkspaceService.CreateBoardFromProfile(profile, string.IsNullOrWhiteSpace(projectName) ? profile.name : projectName);
            TaskDataManager.Data.boards.Add(board);
            TaskDataManager.Data.activeBoardId = board.id;
            TaskDataManager.MarkBoardChanged(board);
        }
    }

    public static class TaskSelectionService
    {
        private static readonly HashSet<string> Selected = new HashSet<string>();
        public static IReadOnlyCollection<string> Ids => Selected;
        public static bool Contains(TaskCard card) => card != null && Selected.Contains(card.id);
        public static void Toggle(TaskCard card)
        {
            if (card == null) return;
            if (!Selected.Add(card.id)) Selected.Remove(card.id);
        }
        public static void Clear() => Selected.Clear();
    }
}