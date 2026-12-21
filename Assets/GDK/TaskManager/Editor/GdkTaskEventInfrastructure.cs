#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public enum GdkTaskEventType
    {
        TaskCreated, TaskUpdated, TaskDeleted, AttachmentAdded, AttachmentChanged,
        ConversationMessageAdded, ContextRefreshRequested
    }

    public enum GdkTaskEventStatus { Pending, Processing, Completed, Failed }

    [Serializable]
    public class GdkTaskEvent
    {
        public string id = Guid.NewGuid().ToString("N");
        public string taskId = "";
        public GdkTaskEventType type;
        public GdkTaskEventStatus status = GdkTaskEventStatus.Pending;
        public string createdAtUtc = DateTime.UtcNow.ToString("o");
        public string updatedAtUtc = DateTime.UtcNow.ToString("o");
        public int attempts;
        public string payload = "";
        public string lastError = "";
    }

    [Serializable]
    internal class GdkTaskEventQueueData
    {
        public int schemaVersion = 1;
        public List<GdkTaskEvent> events = new List<GdkTaskEvent>();
    }

    /// <summary>
    /// Durable project-scoped event queue. Events are retained for audit and can be
    /// retried after Unity restarts. Consumers must acknowledge successful processing.
    /// </summary>
    public static class GdkTaskEventQueue
    {
        private const int MaxRetainedEvents = 3000;
        private static readonly object Sync = new object();

        private static string RootPath => Path.Combine(
            Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
            ".gdk", "TaskManager", "events");
        private static string QueuePath => Path.Combine(RootPath, "event-queue.json");
        private static string TempPath => QueuePath + ".tmp";
        private static GdkTaskEventQueueData cache;

        public static event Action<GdkTaskEvent> EventEnqueued;

        public static GdkTaskEvent Enqueue(string taskId, GdkTaskEventType type, string payload = "")
        {
            if (string.IsNullOrWhiteSpace(taskId)) throw new ArgumentException("Task id is required.", nameof(taskId));
            lock (Sync)
            {
                var data = LoadInternal();
                var item = new GdkTaskEvent { taskId = taskId, type = type, payload = payload ?? "" };
                data.events.Add(item);
                Trim(data);
                SaveInternal(data);
                EventEnqueued?.Invoke(Clone(item));
                return Clone(item);
            }
        }

        public static List<GdkTaskEvent> GetPending(int limit = 50)
        {
            lock (Sync)
                return LoadInternal().events
                    .Where(e => e != null && e.status == GdkTaskEventStatus.Pending)
                    .OrderBy(e => e.createdAtUtc).Take(Mathf.Max(1, limit)).Select(Clone).ToList();
        }

        public static bool TryMarkProcessing(string eventId)
        {
            return Update(eventId, e =>
            {
                e.status = GdkTaskEventStatus.Processing;
                e.attempts++;
                e.updatedAtUtc = DateTime.UtcNow.ToString("o");
                e.lastError = "";
            });
        }

        public static bool Complete(string eventId)
        {
            return Update(eventId, e =>
            {
                e.status = GdkTaskEventStatus.Completed;
                e.updatedAtUtc = DateTime.UtcNow.ToString("o");
                e.lastError = "";
            });
        }

        public static bool Fail(string eventId, string error)
        {
            return Update(eventId, e =>
            {
                e.status = GdkTaskEventStatus.Failed;
                e.updatedAtUtc = DateTime.UtcNow.ToString("o");
                e.lastError = error ?? "Unknown processing error";
            });
        }

        public static int RetryFailed(string taskId = null)
        {
            lock (Sync)
            {
                var data = LoadInternal();
                int count = 0;
                foreach (var e in data.events)
                {
                    if (e == null || e.status != GdkTaskEventStatus.Failed) continue;
                    if (!string.IsNullOrEmpty(taskId) && e.taskId != taskId) continue;
                    e.status = GdkTaskEventStatus.Pending;
                    e.updatedAtUtc = DateTime.UtcNow.ToString("o");
                    e.lastError = "";
                    count++;
                }
                if (count > 0) SaveInternal(data);
                return count;
            }
        }

        public static GdkTaskEvent RequestContextRefresh(string taskId, string reason = "Manual context refresh")
        {
            return Enqueue(taskId, GdkTaskEventType.ContextRefreshRequested, reason);
        }

        public static List<GdkTaskEvent> GetRecent(int limit = 100)
        {
            lock (Sync)
                return LoadInternal().events.OrderByDescending(e => e.createdAtUtc)
                    .Take(Mathf.Max(1, limit)).Select(Clone).ToList();
        }

        private static bool Update(string id, Action<GdkTaskEvent> update)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            lock (Sync)
            {
                var data = LoadInternal();
                var item = data.events.FirstOrDefault(e => e != null && e.id == id);
                if (item == null) return false;
                update(item);
                SaveInternal(data);
                return true;
            }
        }

        private static GdkTaskEventQueueData LoadInternal()
        {
            if (cache != null) return cache;
            cache = new GdkTaskEventQueueData();
            try
            {
                if (File.Exists(QueuePath))
                {
                    var parsed = JsonUtility.FromJson<GdkTaskEventQueueData>(File.ReadAllText(QueuePath));
                    if (parsed != null) cache = parsed;
                }
            }
            catch (Exception ex) { Debug.LogWarning("[GDK Task Events] Queue read failed: " + ex.Message); }
            cache.events ??= new List<GdkTaskEvent>();
            // A crash during processing must not strand an event permanently.
            foreach (var item in cache.events)
                if (item != null && item.status == GdkTaskEventStatus.Processing)
                    item.status = GdkTaskEventStatus.Pending;
            return cache;
        }

        private static void SaveInternal(GdkTaskEventQueueData data)
        {
            try
            {
                Directory.CreateDirectory(RootPath);
                File.WriteAllText(TempPath, JsonUtility.ToJson(data, true));
                if (File.Exists(QueuePath))
                {
                    try { File.Replace(TempPath, QueuePath, QueuePath + ".bak"); }
                    catch
                    {
                        File.Copy(QueuePath, QueuePath + ".bak", true);
                        File.Copy(TempPath, QueuePath, true);
                        File.Delete(TempPath);
                    }
                }
                else File.Move(TempPath, QueuePath);
                cache = data;
            }
            catch (Exception ex)
            {
                Debug.LogError("[GDK Task Events] Queue write failed: " + ex);
                try { if (File.Exists(TempPath)) File.Delete(TempPath); } catch { }
                throw;
            }
        }

        private static void Trim(GdkTaskEventQueueData data)
        {
            if (data.events.Count <= MaxRetainedEvents) return;
            int remove = data.events.Count - MaxRetainedEvents;
            var completed = data.events.Where(e => e != null && e.status == GdkTaskEventStatus.Completed)
                .OrderBy(e => e.createdAtUtc).Take(remove).ToList();
            foreach (var e in completed) data.events.Remove(e);
        }

        private static GdkTaskEvent Clone(GdkTaskEvent e)
        {
            return e == null ? null : JsonUtility.FromJson<GdkTaskEvent>(JsonUtility.ToJson(e));
        }
    }

    /// <summary>Registers Task Manager lifecycle changes as durable events.</summary>
    [InitializeOnLoad]
    public static class GdkTaskEventBridge
    {
        static GdkTaskEventBridge()
        {
            TaskEventBus.Changed -= OnTaskChanged;
            TaskEventBus.Changed += OnTaskChanged;
        }

        private static void OnTaskChanged(TaskChangeEvent evt)
        {
            if (evt.Card == null || string.IsNullOrWhiteSpace(evt.Card.id)) return;
            GdkTaskEventType type;
            switch (evt.Kind)
            {
                case TaskChangeKind.Created: type = GdkTaskEventType.TaskCreated; break;
                case TaskChangeKind.Deleted: type = GdkTaskEventType.TaskDeleted; break;
                case TaskChangeKind.Updated:
                case TaskChangeKind.Moved: type = GdkTaskEventType.TaskUpdated; break;
                default: return;
            }

            try { GdkTaskEventQueue.Enqueue(evt.Card.id, type, evt.Kind.ToString()); }
            catch (Exception ex) { Debug.LogError("[GDK Task Events] Could not record task event: " + ex.Message); }
        }
    }

    public interface IGdkTaskEventProcessor
    {
        /// <summary>Asynchronously process an event and invoke completion exactly once.</summary>
        void Process(GdkTaskEvent taskEvent, Action<bool, string> completed);
    }

    /// <summary>Dispatches one durable event at a time and acknowledges only after async completion.</summary>
    [InitializeOnLoad]
    public static class GdkTaskEventDispatcher
    {
        private static IGdkTaskEventProcessor processor;
        private static bool pumping;
        private static double nextPump;
        public static event Action<GdkTaskEvent> EventReady;

        static GdkTaskEventDispatcher()
        {
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
        }

        public static void RegisterProcessor(IGdkTaskEventProcessor value) { processor = value; }
        public static void UnregisterProcessor(IGdkTaskEventProcessor value)
        {
            if (ReferenceEquals(processor, value)) processor = null;
        }

        public static void PumpNow()
        {
            if (pumping || processor == null) return;
            var item = GdkTaskEventQueue.GetPending(1).FirstOrDefault();
            if (item == null || !GdkTaskEventQueue.TryMarkProcessing(item.id)) return;

            pumping = true;
            var activeProcessor = processor;
            try
            {
                EventReady?.Invoke(item);
                activeProcessor.Process(item, (success, error) =>
                {
                    try
                    {
                        if (success) GdkTaskEventQueue.Complete(item.id);
                        else GdkTaskEventQueue.Fail(item.id, string.IsNullOrWhiteSpace(error) ? "Processor failed without an error message." : error);
                    }
                    catch (Exception ex) { Debug.LogException(ex); }
                    finally
                    {
                        pumping = false;
                        nextPump = EditorApplication.timeSinceStartup + 0.25;
                    }
                });
            }
            catch (Exception ex)
            {
                GdkTaskEventQueue.Fail(item.id, ex.ToString());
                Debug.LogException(ex);
                pumping = false;
            }
        }

        private static void Pump()
        {
            if (processor == null || pumping || EditorApplication.timeSinceStartup < nextPump) return;
            nextPump = EditorApplication.timeSinceStartup + 1.0;
            PumpNow();
        }
    }

    }
#endif
