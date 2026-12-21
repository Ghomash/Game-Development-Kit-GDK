using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PeakRallyTaskManagerV6
{
    public static class TaskDataManager
    {
        public static event Action OnDataChanged;
        public static event Action OnSaved;
        public static event Action<TaskChangeEvent> OnChanged { add => TaskEventBus.Changed += value; remove => TaskEventBus.Changed -= value; }

        private const int CurrentVersion = 8;
        private static TaskManagerData _data;
        private static bool _loaded;
        private static bool _saveQueued;
        private static double _saveAt;
        private const double SaveDebounceSeconds = 0.45;

#if UNITY_EDITOR
        // Project-scoped storage lives outside Assets so Unity does not import task data.
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string FilePath => Path.Combine(ProjectRoot, ".gdk", "TaskManager", "task-manager-data.json");
        private static string LegacyFilePath => Path.Combine(Application.dataPath, "Editor", "TaskManagerData.json");
#else
        private static string FilePath => Path.Combine(Application.persistentDataPath, "TaskManagerData.json");
        private static string LegacyFilePath => null;
#endif
        private static string BackupPath => FilePath + ".bak";
        private static string TempPath => FilePath + ".tmp";

        public static TaskManagerData Data { get { if (!_loaded) Load(); return _data; } }
        public static int CurrentDataVersion => CurrentVersion;

        public static bool Export(string path)
        {
            if (!_loaded) Load();
            try { EnsureDirectoryFor(path); File.WriteAllText(path, JsonUtility.ToJson(_data, true)); return true; }
            catch (Exception ex) { Debug.LogError($"[Task Manager] Export failed: {ex}"); return false; }
        }

        public static bool Import(string path)
        {
            var imported = TryRead(path);
            if (imported == null) return false;
            Migrate(imported); EnsureValidGraph(imported); _data = imported; _loaded = true; Save(); NotifyChanged(new TaskChangeEvent(TaskChangeKind.Unknown)); return true;
        }

        public static List<string> ValidateData()
        {
            if (!_loaded) Load();

            var errors = new List<string>();
            var ids = new HashSet<string>();
            var taskIds = new HashSet<string>();

            foreach (var board in _data.boards ?? new List<TaskBoard>())
            {
                if (board == null) { errors.Add("Null board"); continue; }
                if (string.IsNullOrWhiteSpace(board.id)) errors.Add("Board has an empty id.");
                else if (!ids.Add(board.id)) errors.Add("Duplicate entity id: " + board.id);

                foreach (var list in board.lists ?? new List<TaskList>())
                {
                    if (list == null) { errors.Add("Null list in board: " + board.id); continue; }
                    if (string.IsNullOrWhiteSpace(list.id)) errors.Add("List has an empty id.");
                    else if (!ids.Add(list.id)) errors.Add("Duplicate entity id: " + list.id);

                    foreach (var card in list.cards ?? new List<TaskCard>())
                    {
                        if (card == null) { errors.Add("Null task in list: " + list.id); continue; }
                        if (string.IsNullOrWhiteSpace(card.id)) errors.Add("Task has an empty id.");
                        else
                        {
                            if (!ids.Add(card.id)) errors.Add("Duplicate entity id: " + card.id);
                            if (!taskIds.Add(card.id)) errors.Add("Duplicate task id: " + card.id);
                        }
                        if (string.IsNullOrWhiteSpace(card.title)) errors.Add("Task has an empty title: " + card.id);

                        foreach (var dependency in card.dependencyTaskIds ?? new List<string>())
                        {
                            if (dependency == card.id) errors.Add("Self dependency: " + card.id);
                        }
                    }
                }
            }

            foreach (var board in _data.boards ?? new List<TaskBoard>())
            foreach (var list in board?.lists ?? new List<TaskList>())
            foreach (var card in list?.cards ?? new List<TaskCard>())
            foreach (var dependency in card?.dependencyTaskIds ?? new List<string>())
                if (!string.IsNullOrWhiteSpace(dependency) && !taskIds.Contains(dependency))
                    errors.Add("Missing dependency '" + dependency + "' referenced by task '" + card.id + "'.");

            return errors;
        }

        static TaskDataManager()
        {
#if UNITY_EDITOR
            EditorApplication.update -= PumpSaveQueue;
            EditorApplication.update += PumpSaveQueue;
            AssemblyReloadEvents.beforeAssemblyReload -= SaveOnReload;
            AssemblyReloadEvents.beforeAssemblyReload += SaveOnReload;
#endif
        }

        public static void Load()
        {
            _loaded = true;
            _data = TryRead(FilePath) ?? TryRead(BackupPath);

#if UNITY_EDITOR
            // One-time, non-destructive migration from the previous V6 location.
            bool migratedLegacyData = false;
            if (_data == null)
            {
                _data = TryRead(LegacyFilePath) ?? TryRead(LegacyFilePath + ".bak");
                migratedLegacyData = _data != null;
            }
#endif
            if (_data == null) _data = new TaskManagerData();
            Migrate(_data);
            EnsureValidGraph(_data);
#if UNITY_EDITOR
            if (migratedLegacyData) Save();
#endif
        }

        public static void MarkDirty(bool refresh = true)
        {
            QueueSave();
            if (refresh) NotifyChanged(new TaskChangeEvent(TaskChangeKind.Unknown));
        }

        public static void MarkChanged(TaskCard card, bool refresh = true, TaskChangeKind kind = TaskChangeKind.Updated)
        {
            card?.Touch();
            QueueSave();
            var list = FindList(card);
            var board = FindBoard(list);
            if (refresh) NotifyChanged(new TaskChangeEvent(kind, card, list, board));
        }

        public static void MarkListChanged(TaskList list, bool refresh = true)
        {
            QueueSave();
            var board = FindBoard(list);
            if (refresh) NotifyChanged(new TaskChangeEvent(TaskChangeKind.ListChanged, null, list, board));
        }

        public static void MarkBoardChanged(TaskBoard board, bool refresh = true)
        {
            QueueSave();
            if (refresh) NotifyChanged(new TaskChangeEvent(TaskChangeKind.BoardChanged, null, null, board));
        }

        public static void NotifyChanged(TaskChangeEvent evt)
        {
            TaskEventBus.Publish(evt);
            OnDataChanged?.Invoke();
        }

        public static void Save()
        {
            if (!_loaded) Load();
            if (_data == null) return;
            EnsureDirectory();
            var json = JsonUtility.ToJson(_data, true);
            try
            {
                File.WriteAllText(TempPath, json);
                if (File.Exists(FilePath))
                {
                    try
                    {
                        // Atomic replacement where supported; preserves the previous file as backup.
                        File.Replace(TempPath, FilePath, BackupPath);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(FilePath, BackupPath, true);
                        File.Copy(TempPath, FilePath, true);
                        File.Delete(TempPath);
                    }
                    catch (IOException)
                    {
                        // Some Unity/Mono platforms do not implement File.Replace consistently.
                        File.Copy(FilePath, BackupPath, true);
                        File.Copy(TempPath, FilePath, true);
                        File.Delete(TempPath);
                    }
                }
                else
                {
                    File.Move(TempPath, FilePath);
                }
                _saveQueued = false;
                OnSaved?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Task Manager] Save failed: {ex}");
                try { if (File.Exists(TempPath)) File.Delete(TempPath); } catch { }
            }
        }

        private static void QueueSave()
        {
#if UNITY_EDITOR
            _saveQueued = true;
            _saveAt = EditorApplication.timeSinceStartup + SaveDebounceSeconds;
#else
            Save();
#endif
        }

#if UNITY_EDITOR
        private static void PumpSaveQueue()
        {
            if (_saveQueued && EditorApplication.timeSinceStartup >= _saveAt) Save();
        }
        private static void SaveOnReload() { if (_loaded) Save(); }
#endif

        private static TaskList FindList(TaskCard card)
        {
            if (card == null || _data?.boards == null) return null;
            foreach (var board in _data.boards)
                foreach (var list in board?.lists ?? new List<TaskList>())
                    if (list?.cards != null && list.cards.Contains(card)) return list;
            return null;
        }

        private static TaskBoard FindBoard(TaskList list)
        {
            if (list == null || _data?.boards == null) return null;
            foreach (var board in _data.boards)
                if (board?.lists != null && board.lists.Contains(list)) return board;
            return null;
        }

        private static TaskManagerData TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var json = File.ReadAllText(path);
                return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<TaskManagerData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Task Manager] Invalid data '{path}': {ex.Message}");
                return null;
            }
        }

        private static void EnsureDirectory()
        {
            EnsureDirectoryFor(FilePath);
        }

        private static void EnsureDirectoryFor(string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static void EnsureValidGraph(TaskManagerData data)
        {
            if (data.boards == null) data.boards = new List<TaskBoard>();
            for (int b = 0; b < data.boards.Count; b++)
            {
                var board = data.boards[b] ?? new TaskBoard();
                data.boards[b] = board;
                if (string.IsNullOrEmpty(board.id)) board.id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(board.name)) board.name = $"Board {b + 1}";
                if (board.lists == null) board.lists = new List<TaskList>();
                if (board.globalLabels == null) board.globalLabels = new List<TaskLabel>();
                if (board.savedFilters == null) board.savedFilters = new List<TaskSavedFilter>();
                if (board.milestones == null) board.milestones = new List<TaskMilestone>();
                if (board.templates == null) board.templates = new List<TaskTemplate>();
                for (int l = 0; l < board.lists.Count; l++)
                {
                    var list = board.lists[l] ?? new TaskList();
                    board.lists[l] = list;
                    if (string.IsNullOrEmpty(list.id)) list.id = Guid.NewGuid().ToString("N");
                    if (string.IsNullOrWhiteSpace(list.name)) list.name = $"List {l + 1}";
                    if (list.cards == null) list.cards = new List<TaskCard>();
                    for (int c = 0; c < list.cards.Count; c++)
                    {
                        var card = list.cards[c] ?? new TaskCard();
                        list.cards[c] = card;
                        if (string.IsNullOrEmpty(card.id)) card.id = Guid.NewGuid().ToString("N");
                        if (string.IsNullOrWhiteSpace(card.title)) card.title = "Untitled Task";
                        card.checklist ??= new List<ChecklistItem>();
                        card.labels ??= new List<TaskLabel>();
                        card.attachments ??= new List<TaskAttachment>();
                        card.comments ??= new List<CommentEntry>();
                        card.dependencyTaskIds ??= new List<string>();
                        card.relatedTaskIds ??= new List<string>();
                        if (card.createdAtUtcTicks <= 0) card.createdAtUtcTicks = DateTime.UtcNow.Ticks;
                        if (card.updatedAtUtcTicks <= 0) card.updatedAtUtcTicks = card.createdAtUtcTicks;
                        card.order = c;
                    }
                }
            }
            if (string.IsNullOrEmpty(data.activeBoardId) || FindBoard(data.activeBoardId) == null)
                data.activeBoardId = data.boards.Count > 0 ? data.boards[0].id : null;
        }

        private static TaskBoard FindBoard(string id) => _data?.boards?.Find(b => b != null && b.id == id);

        private static void Migrate(TaskManagerData data)
        {
            if (data == null) return;
            if (data.dataVersion <= 0) data.dataVersion = 1;
            if (data.dataVersion < 4)
            {
                foreach (var board in data.boards ?? new List<TaskBoard>())
                foreach (var list in board?.lists ?? new List<TaskList>())
                foreach (var card in list?.cards ?? new List<TaskCard>())
                {
                    if (card == null) continue;
                    card.type = TaskType.Task;
                    card.dependencyTaskIds ??= new List<string>();
                }
                data.dataVersion = 4;
            }
            // Version 6 formalizes the project-scoped Task Manager repository.
            // The serialized task graph remains backward-compatible; no task data is discarded.
            if (data.dataVersion < 6)
            {
                data.boards ??= new List<TaskBoard>();
                data.activity ??= new List<TaskActivityEntry>();
                data.dataVersion = 6;
            }

            // Version 7 enriches existing Unity references with GUID/local-file identity
            // while preserving legacy GlobalObjectId and path fields.
            if (data.dataVersion < 7)
            {
                foreach (var board in data.boards ?? new List<TaskBoard>())
                foreach (var list in board?.lists ?? new List<TaskList>())
                foreach (var card in list?.cards ?? new List<TaskCard>())
                foreach (var attachment in card?.attachments ?? new List<TaskAttachment>())
                {
                    if (attachment == null) continue;
                    if (string.IsNullOrEmpty(attachment.attachmentId))
                        attachment.attachmentId = Guid.NewGuid().ToString("N");
                    if (string.IsNullOrEmpty(attachment.displayName))
                        attachment.displayName = Path.GetFileNameWithoutExtension(attachment.assetPath);
                    if (string.IsNullOrEmpty(attachment.assetGuid) ||
                        string.IsNullOrEmpty(attachment.resourceType.ToString()))
                    {
                        if (TaskAttachmentResolver.RefreshIdentity(attachment))
                            attachment.contentHash = TaskAttachmentResolver.ComputeFileHash(attachment.assetPath);
                    }
                }
                data.dataVersion = 7;
            }
            // Version 8 introduces stable per-task conversation identifiers.
            // Conversation transcripts remain in separate files and are created lazily.
            if (data.dataVersion < 8)
            {
                foreach (var board in data.boards ?? new List<TaskBoard>())
                foreach (var list in board?.lists ?? new List<TaskList>())
                foreach (var card in list?.cards ?? new List<TaskCard>())
                {
                    if (card == null) continue;
                    if (string.IsNullOrWhiteSpace(card.conversationId))
                        card.conversationId = Guid.NewGuid().ToString("N");
                    card.relatedTaskIds ??= new List<string>();
                    card.dependencyTaskIds ??= new List<string>();
                }
                data.dataVersion = 8;
            }

            if (data.templates == null) data.templates = new List<TaskTemplate>();
            if (data.workspaceProfiles == null) data.workspaceProfiles = new List<TaskWorkspaceProfile>();
            if (data.milestones == null) data.milestones = new List<TaskMilestone>();
            if (data.activity == null) data.activity = new List<TaskActivityEntry>();
            data.dataVersion = CurrentVersion;
        }
    }
}