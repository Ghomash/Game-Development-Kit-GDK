using System;
using System.Collections.Generic;
using System.Linq;

namespace PeakRallyTaskManagerV6
{
    /// <summary>
    /// Repository facade for the existing TaskBoard/TaskList/TaskCard model.
    /// Keeps persistence and change notifications in TaskDataManager so existing
    /// V6 UI, history, and integrations remain compatible.
    /// </summary>
    public static class TaskRepository
    {
        public static IReadOnlyList<TaskBoard> GetBoards()
        {
            return TaskDataManager.Data.boards.AsReadOnly();
        }

        public static TaskBoard GetBoard(string boardId)
        {
            if (string.IsNullOrWhiteSpace(boardId)) return null;
            return TaskDataManager.Data.boards.FirstOrDefault(b => b != null && b.id == boardId);
        }

        public static TaskCard GetTask(string taskId)
        {
            if (string.IsNullOrWhiteSpace(taskId)) return null;
            return EnumerateCards().FirstOrDefault(c => c.id == taskId);
        }

        public static IReadOnlyList<TaskCard> GetTasks(string boardId = null, bool includeArchived = false)
        {
            IEnumerable<TaskCard> cards = EnumerateCards(boardId);
            if (!includeArchived) cards = cards.Where(c => !c.archived);
            return cards.ToList().AsReadOnly();
        }

        public static TaskBoard CreateBoard(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Board name cannot be empty.", nameof(name));

            TaskHistory.CaptureBeforeChange();
            var board = new TaskBoard { name = name.Trim() };
            TaskDataManager.Data.boards.Add(board);
            if (string.IsNullOrEmpty(TaskDataManager.Data.activeBoardId))
                TaskDataManager.Data.activeBoardId = board.id;

            TaskDataManager.MarkBoardChanged(board);
            return board;
        }

        public static TaskList CreateList(string boardId, string name)
        {
            var board = RequireBoard(boardId);
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("List name cannot be empty.", nameof(name));

            TaskHistory.CaptureBeforeChange();
            var list = new TaskList { name = name.Trim() };
            board.lists.Add(list);
            TaskDataManager.MarkListChanged(list);
            return list;
        }

        public static TaskCard CreateTask(
            string boardId,
            string listId,
            string title,
            string description = "",
            TaskPriority priority = TaskPriority.Medium,
            TaskType type = TaskType.Task)
        {
            RequireList(boardId, listId);
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Task title cannot be empty.", nameof(title));

            var card = new TaskCard
            {
                title = title.Trim(),
                description = description ?? string.Empty,
                priority = priority,
                type = type
            };
            return AddTask(boardId, listId, card, "Task created.");
        }

        public static TaskCard AddTask(string boardId, string listId, TaskCard card, string activityMessage = "Task created.")
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            var list = RequireList(boardId, listId);
            if (string.IsNullOrWhiteSpace(card.title))
                throw new ArgumentException("Task title cannot be empty.", nameof(card));
            if (string.IsNullOrWhiteSpace(card.id)) card.id = Guid.NewGuid().ToString("N");
            if (GetTask(card.id) != null)
                throw new InvalidOperationException("A task with the same id already exists.");

            TaskHistory.CaptureBeforeChange();
            EnsureCollections(card);
            card.order = list.cards.Count;
            card.Touch();
            list.cards.Add(card);
            TaskActivityService.Add(card, "Created", activityMessage);
            TaskDataManager.MarkChanged(card, true, TaskChangeKind.Created);
            return card;
        }

        public static bool UpdateTask(string taskId, Action<TaskCard> update)
        {
            if (update == null) throw new ArgumentNullException(nameof(update));
            var card = GetTask(taskId);
            if (card == null) return false;

            TaskHistory.CaptureBeforeChange();
            var stableId = card.id;
            var createdAt = card.createdAtUtcTicks;
            update(card);
            card.id = stableId;
            card.createdAtUtcTicks = createdAt;
            if (string.IsNullOrWhiteSpace(card.title)) card.title = "Untitled Task";
            EnsureCollections(card);
            card.Touch();
            TaskActivityService.Add(card, "Updated", "Task details updated.");
            TaskDataManager.MarkChanged(card);
            return true;
        }

        public static bool ArchiveTask(string taskId, bool archived = true)
        {
            var card = GetTask(taskId);
            if (card == null) return false;

            TaskHistory.CaptureBeforeChange();
            card.archived = archived;
            card.Touch();
            TaskActivityService.Add(card, archived ? "Archived" : "Restored");
            TaskDataManager.MarkChanged(card);
            return true;
        }

        public static bool DeleteTask(string taskId)
        {
            if (string.IsNullOrWhiteSpace(taskId)) return false;
            var location = FindTaskLocation(taskId);
            if (location.Card == null) return false;

            TaskHistory.CaptureBeforeChange();
            location.List.cards.Remove(location.Card);
            for (int i = 0; i < location.List.cards.Count; i++)
                if (location.List.cards[i] != null) location.List.cards[i].order = i;

            // Remove dangling graph edges so dependency validation remains meaningful.
            foreach (var card in EnumerateCards())
            {
                int removedDependencies = card.dependencyTaskIds?.RemoveAll(id => id == taskId) ?? 0;
                int removedRelations = card.relatedTaskIds?.RemoveAll(id => id == taskId) ?? 0;
                if (removedDependencies > 0 || removedRelations > 0) card.Touch();
            }

            TaskDataManager.MarkListChanged(location.List, false);
            TaskDataManager.NotifyChanged(new TaskChangeEvent(
                TaskChangeKind.Deleted, location.Card, location.List, location.Board));
            return true;
        }

        public static bool MoveTask(string taskId, string targetBoardId, string targetListId)
        {
            var source = FindTaskLocation(taskId);
            if (source.Card == null) return false;
            var targetList = RequireList(targetBoardId, targetListId);
            if (source.List == targetList) return true;

            TaskHistory.CaptureBeforeChange();
            source.List.cards.Remove(source.Card);
            for (int i = 0; i < source.List.cards.Count; i++)
                if (source.List.cards[i] != null) source.List.cards[i].order = i;

            source.Card.order = targetList.cards.Count;
            source.Card.Touch();
            targetList.cards.Add(source.Card);

            TaskDataManager.MarkListChanged(source.List, false);
            TaskDataManager.MarkListChanged(targetList, false);
            var targetBoard = GetBoard(targetBoardId);
            if (source.Board != targetBoard)
                TaskDataManager.NotifyChanged(new TaskChangeEvent(TaskChangeKind.Unknown));
            else
                TaskDataManager.NotifyChanged(new TaskChangeEvent(
                    TaskChangeKind.Moved, source.Card, targetList, targetBoard));
            return true;
        }

        public static List<string> Validate()
        {
            return TaskDataManager.ValidateData();
        }

        private static void EnsureCollections(TaskCard card)
        {
            card.checklist ??= new List<ChecklistItem>();
            card.labels ??= new List<TaskLabel>();
            card.attachments ??= new List<TaskAttachment>();
            card.comments ??= new List<CommentEntry>();
            card.dependencyTaskIds ??= new List<string>();
            card.relatedTaskIds ??= new List<string>();
        }

        private static IEnumerable<TaskCard> EnumerateCards(string boardId = null)
        {
            IEnumerable<TaskBoard> boards = TaskDataManager.Data.boards;
            if (!string.IsNullOrWhiteSpace(boardId))
                boards = boards.Where(b => b != null && b.id == boardId);

            foreach (var board in boards)
                foreach (var list in board?.lists ?? new List<TaskList>())
                    foreach (var card in list?.cards ?? new List<TaskCard>())
                        if (card != null) yield return card;
        }

        private static TaskBoard RequireBoard(string boardId)
        {
            var board = GetBoard(boardId);
            if (board == null) throw new ArgumentException("Board was not found.", nameof(boardId));
            return board;
        }

        private static TaskList RequireList(string boardId, string listId)
        {
            var board = RequireBoard(boardId);
            var list = board.lists.FirstOrDefault(l => l != null && l.id == listId);
            if (list == null) throw new ArgumentException("List was not found in the selected board.", nameof(listId));
            return list;
        }

        private static (TaskBoard Board, TaskList List, TaskCard Card) FindTaskLocation(string taskId)
        {
            foreach (var board in TaskDataManager.Data.boards)
                foreach (var list in board?.lists ?? new List<TaskList>())
                {
                    var card = list?.cards?.FirstOrDefault(c => c != null && c.id == taskId);
                    if (card != null) return (board, list, card);
                }
            return (null, null, null);
        }
    }
}
