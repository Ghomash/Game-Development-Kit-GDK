using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public sealed class LiveOpsEventDefinition
    {
        public string id;
        public string titleKey;
        public string startUtc;
        public string endUtc;
        public bool enabled = true;
        public List<string> contentIds = new List<string>();
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/LiveOps Schedule")]
    public sealed class LiveOpsScheduleDefinition : ScriptableObject
    {
        public List<LiveOpsEventDefinition> events = new List<LiveOpsEventDefinition>();
    }

    public static class LiveOpsValidator
    {
        public static List<ValidationIssue> Validate(LiveOpsScheduleDefinition schedule)
        {
            var issues = new List<ValidationIssue>();
            if (schedule == null) { issues.Add(new ValidationIssue { code = "missing_schedule", message = "LiveOps schedule is missing." }); return issues; }
            if (schedule.events == null) return issues;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < schedule.events.Count; i++)
            {
                LiveOpsEventDefinition entry = schedule.events[i];
                if (entry == null) { issues.Add(new ValidationIssue { code = "null_event", message = "LiveOps event " + i + " is null.", assetId = schedule.name }); continue; }
                string label = string.IsNullOrWhiteSpace(entry.id) ? "<missing>" : entry.id;
                if (string.IsNullOrWhiteSpace(entry.id)) issues.Add(new ValidationIssue { code = "invalid_event_id", message = "LiveOps event " + i + " needs an id.", assetId = schedule.name });
                else if (!ids.Add(entry.id)) issues.Add(new ValidationIssue { code = "duplicate_event_id", message = "Duplicate LiveOps event id '" + entry.id + "'.", assetId = entry.id });
                long start, end;
                bool startOk = GameClockFormat.TryParseUtc(entry.startUtc, out start);
                bool endOk = GameClockFormat.TryParseUtc(entry.endUtc, out end);
                if (!startOk) issues.Add(new ValidationIssue { code = "invalid_start", message = "LiveOps event '" + label + "' has invalid startUtc.", assetId = entry.id });
                if (!endOk) issues.Add(new ValidationIssue { code = "invalid_end", message = "LiveOps event '" + label + "' has invalid endUtc.", assetId = entry.id });
                if (startOk && endOk && end <= start) issues.Add(new ValidationIssue { code = "invalid_window", message = "LiveOps event '" + label + "' endUtc must be after startUtc.", assetId = entry.id });
                if (entry.contentIds != null)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int j = 0; j < entry.contentIds.Count; j++)
                    {
                        string content = entry.contentIds[j];
                        if (string.IsNullOrWhiteSpace(content)) issues.Add(new ValidationIssue { code = "empty_content", message = "LiveOps event '" + label + "' has an empty content id.", assetId = entry.id });
                        else if (!seen.Add(content)) issues.Add(new ValidationIssue { code = "duplicate_content", message = "LiveOps event '" + label + "' lists content '" + content + "' more than once.", assetId = entry.id });
                    }
                }
            }
            return issues;
        }
    }

    [Serializable]
    public sealed class LiveOpsState
    {
        public int schemaVersion = LiveOpsService.CurrentSchemaVersion;
        public long lastSeenUtcTicks;
    }

    /// <summary>
    /// UTC LiveOps windows with monotonic seen-time guard so a client clock rollback cannot
    /// re-activate expired events. Client time is not an anti-cheat boundary.
    /// </summary>
    public sealed class LiveOpsService : GameKitServiceBehaviour, IGameKitValidatedSaveParticipant
    {
        public const string Key = "liveops_state";
        public const int CurrentSchemaVersion = 1;
        [SerializeField] private LiveOpsScheduleDefinition schedule;
        private LiveOpsState state = new LiveOpsState();
        private IGameClock clock = new SystemGameClock();
        private readonly List<LiveOpsEventDefinition> active = new List<LiveOpsEventDefinition>();

        public string SaveKey { get { return Key; } }
        public bool ClockRollbackDetected { get; private set; }
        public LiveOpsScheduleDefinition Schedule { get { return schedule; } }
        public IReadOnlyList<LiveOpsEventDefinition> ActiveEvents { get { return active; } }
        public event Action<IReadOnlyList<LiveOpsEventDefinition>> ActiveEventsChanged;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            Evaluate();
        }

        public void SetSchedule(LiveOpsScheduleDefinition value) { schedule = value; Evaluate(); }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); Evaluate(); }

        public long EffectiveUtcTicks
        {
            get
            {
                long now = clock.UtcNowTicks;
                if (now < state.lastSeenUtcTicks) { ClockRollbackDetected = true; return state.lastSeenUtcTicks; }
                ClockRollbackDetected = false;
                state.lastSeenUtcTicks = now;
                return now;
            }
        }

        public void Evaluate()
        {
            long now = EffectiveUtcTicks;
            List<LiveOpsEventDefinition> next = new List<LiveOpsEventDefinition>();
            if (schedule != null && schedule.events != null)
            {
                for (int i = 0; i < schedule.events.Count; i++)
                {
                    LiveOpsEventDefinition entry = schedule.events[i];
                    if (entry == null || !entry.enabled) continue;
                    if (IsActiveAt(entry, now)) next.Add(entry);
                }
            }
            bool changed = next.Count != active.Count;
            if (!changed)
                for (int i = 0; i < next.Count; i++) if (!ReferenceEquals(next[i], active[i])) { changed = true; break; }
            active.Clear();
            active.AddRange(next);
            if (changed && ActiveEventsChanged != null) ActiveEventsChanged(active);
        }

        private static bool IsActiveAt(LiveOpsEventDefinition entry, long nowTicks)
        {
            long start, end;
            if (!GameClockFormat.TryParseUtc(entry.startUtc, out start) || !GameClockFormat.TryParseUtc(entry.endUtc, out end)) return false;
            return end > start && nowTicks >= start && nowTicks < end;
        }

        public bool IsEventActive(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            Evaluate();
            for (int i = 0; i < active.Count; i++) if (active[i] != null && string.Equals(active[i].id, id, StringComparison.Ordinal)) return true;
            return false;
        }

        public LiveOpsEventDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id) || schedule == null || schedule.events == null) return null;
            for (int i = 0; i < schedule.events.Count; i++)
                if (schedule.events[i] != null && string.Equals(schedule.events[i].id, id, StringComparison.Ordinal)) return schedule.events[i];
            return null;
        }

        public string CaptureJson() { return JsonUtility.ToJson(state); }

        public bool ValidateSavedJson(string json, out string error)
        {
            LiveOpsState parsed;
            return TryParse(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            LiveOpsState parsed;
            string error;
            if (!TryParse(json, out parsed, out error))
            {
                Debug.LogWarning("[GameKit] LiveOps restore rejected: " + error);
                return;
            }
            state = parsed;
            Evaluate();
        }

        private static bool TryParse(string json, out LiveOpsState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "LiveOps save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<LiveOpsState>(json); }
            catch (Exception exception) { error = "LiveOps save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "LiveOps save is empty."; return false; }
            if (parsed.schemaVersion != CurrentSchemaVersion) { error = "LiveOps save schema version is not supported."; parsed = null; return false; }
            if (parsed.lastSeenUtcTicks < 0L) { error = "LiveOps save has negative lastSeen timestamp."; parsed = null; return false; }
            return true;
        }
    }
}
