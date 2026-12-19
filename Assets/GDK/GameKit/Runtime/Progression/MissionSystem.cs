using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Event-driven mission system with typed objectives, schedules, prerequisites, idempotent event
    /// processing and a transactional claim flow backed by RewardGrantService.
    /// </summary>
    public sealed class MissionSystem : GameKitServiceBehaviour, IGameKitValidatedSaveParticipant
    {
        public const string Key = "missions";
        public const int CurrentSchemaVersion = 2;

        [SerializeField] private List<MissionDefinition> definitions = new List<MissionDefinition>();
        [SerializeField] private MissionCatalog catalog;

        private readonly List<MissionDefinition> activeDefinitions = new List<MissionDefinition>();
        private readonly Dictionary<string, MissionDefinition> definitionById = new Dictionary<string, MissionDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, MissionProgress> progress = new Dictionary<string, MissionProgress>(StringComparer.Ordinal);
        private readonly HashSet<string> processedEventIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<GameplayEvent> pendingEvents = new List<GameplayEvent>();
        private MissionState state = new MissionState();
        private IGameClock clock = new SystemGameClock();
        private ProgressionSystem hookedProgression;
        private InventorySystem hookedInventory;
        private bool eventGateOpen;
        private bool definitionsReady;
        private bool subscribed;
        private bool restoring;

        public string SaveKey { get { return Key; } }
        public string LastClaimError { get; private set; }
        public string LastActivationError { get; private set; }
        public string LastRestoreError { get; private set; }
        public event Action<MissionDefinition, MissionProgress> Progressed;
        public event Action<MissionDefinition> Claimed;
        public event Action<MissionDefinition> Completed;
        public event Action<MissionDefinition, MissionStateKind> StateChanged;

        public IReadOnlyList<MissionDefinition> Definitions { get { return activeDefinitions; } }
        public IGameClock Clock { get { return clock; } }
        public bool HasLoadedDefinitions { get { return definitionsReady; } }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }

        public void SetDefinitions(IEnumerable<MissionDefinition> value)
        {
            definitions.Clear();
            if (value != null) definitions.AddRange(value);
            definitionsReady = true;
            RebuildDefinitions();
            if (!restoring)
            {
                RefreshAllSchedules();
                EvaluateAll(null, false);
                if (eventGateOpen) FlushPendingEvents();
            }
        }

        public void SetCatalog(MissionCatalog value)
        {
            catalog = value;
            definitionsReady = value != null || definitions.Count > 0;
            RebuildDefinitions();
            if (!restoring)
            {
                RefreshAllSchedules();
                EvaluateAll(null, false);
                if (eventGateOpen) FlushPendingEvents();
            }
        }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            if (catalog != null || definitions.Count > 0) definitionsReady = true;
            RebuildDefinitions();
            EnsureSubscriptions();
            HookProgression();
            HookInventory();
            if (Application.isPlaying) StartCoroutine(OpenGateNextFrame());
            else OpenEventGate();
        }

        private void Start()
        {
            EnsureSubscriptions();
            HookProgression();
            HookInventory();
            RefreshAllSchedules();
            EvaluateAll(null, false);
        }

        private void OnDestroy()
        {
            if (subscribed && Runtime != null)
            {
                Runtime.Events.Unsubscribe<GameplayEvent>(HandleBusEvent);
                subscribed = false;
            }
            UnhookProgression();
            UnhookInventory();
        }

        private IEnumerator OpenGateNextFrame()
        {
            yield return null;
            OpenEventGate();
        }

        private void OpenEventGate()
        {
            eventGateOpen = true;
            FlushPendingEvents();
        }

        private void EnsureSubscriptions()
        {
            if (subscribed || Runtime == null) return;
            Runtime.Events.Subscribe<GameplayEvent>(HandleBusEvent);
            subscribed = true;
        }

        private void HookProgression()
        {
            ProgressionSystem found = GetService<ProgressionSystem>();
            if (ReferenceEquals(found, hookedProgression)) return;
            UnhookProgression();
            hookedProgression = found;
            if (hookedProgression == null) return;
            hookedProgression.LevelChanged += HandleProgressionInteracted;
            hookedProgression.Unlocked += HandleProgressionUnlocked;
        }

        private void UnhookProgression()
        {
            if (hookedProgression == null) return;
            hookedProgression.LevelChanged -= HandleProgressionInteracted;
            hookedProgression.Unlocked -= HandleProgressionUnlocked;
            hookedProgression = null;
        }

        private void HookInventory()
        {
            InventorySystem found = GetService<InventorySystem>();
            if (ReferenceEquals(found, hookedInventory)) return;
            UnhookInventory();
            hookedInventory = found;
            if (hookedInventory != null) hookedInventory.Changed += HandleInventoryChanged;
        }

        private void UnhookInventory()
        {
            if (hookedInventory == null) return;
            hookedInventory.Changed -= HandleInventoryChanged;
            hookedInventory = null;
        }

        private void HandleProgressionInteracted(int previousLevel, int level) { EvaluateAll(null, false); }
        private void HandleProgressionUnlocked(string id) { EvaluateAll(null, false); }
        private void HandleInventoryChanged(string id, int previousAmount, int amount) { EvaluateAll(null, false); }

        private void RebuildDefinitions(bool ensureProgress = true)
        {
            activeDefinitions.Clear();
            definitionById.Clear();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            AddDefinitions(definitions, seen);
            if (catalog != null) AddDefinitions(catalog.missions, seen);
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                MissionDefinition definition = activeDefinitions[i];
                if (!ensureProgress) continue;
                if (!progress.ContainsKey(definition.id))
                {
                    MissionProgress created = CreateProgress(definition);
                    progress.Add(definition.id, created);
                    state.missions.Add(created);
                }
            }
        }

        private void AddDefinitions(List<MissionDefinition> source, HashSet<string> seen)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                MissionDefinition definition = source[i];
                if (definition == null || string.IsNullOrWhiteSpace(definition.id) || !seen.Add(definition.id)) continue;
                activeDefinitions.Add(definition);
                definitionById[definition.id] = definition;
            }
            activeDefinitions.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
        }

        private MissionProgress CreateProgress(MissionDefinition definition)
        {
            MissionProgress created = new MissionProgress
            {
                id = definition.id,
                state = definition.autoActivate ? MissionStateKind.Active : MissionStateKind.Locked,
                objectives = new List<ObjectiveProgress>()
            };
            if (definition.objectives != null)
            {
                for (int i = 0; i < definition.objectives.Count; i++)
                {
                    ObjectiveDefinition objective = definition.objectives[i];
                    if (objective != null) created.objectives.Add(new ObjectiveProgress { id = objective.id });
                }
            }
            return created;
        }

        public MissionDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            MissionDefinition definition;
            return definitionById.TryGetValue(id, out definition) ? definition : null;
        }

        public MissionProgress GetProgress(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureProgress(id);
            MissionProgress value;
            return progress.TryGetValue(id, out value) ? value : null;
        }

        private MissionProgress EnsureProgress(string id)
        {
            MissionProgress current;
            if (progress.TryGetValue(id, out current)) return current;
            MissionDefinition definition = Find(id);
            if (definition == null) return null;
            current = CreateProgress(definition);
            progress[id] = current;
            state.missions.Add(current);
            return current;
        }

        public MissionStateKind GetState(string id)
        {
            MissionProgress current = GetProgress(id);
            return current == null ? MissionStateKind.Locked : current.state;
        }

        public bool IsComplete(string id)
        {
            MissionDefinition definition = Find(id);
            MissionProgress current = GetProgress(id);
            if (definition == null || current == null) return false;
            if (current.claimed || current.completed || current.state == MissionStateKind.Completed || current.state == MissionStateKind.Claimed) return true;
            if (!definition.HasObjectives && current.value >= definition.target) return true;
            return false;
        }

        /// <summary>UI query: true only when the mission is complete and its reward has not been claimed.</summary>
        public bool CanClaim(string id)
        {
            MissionDefinition definition = Find(id);
            MissionProgress current = GetProgress(id);
            if (definition == null || current == null) return false;
            RefreshSchedule(definition, current);
            if (current.claimed || current.state == MissionStateKind.Claimed || current.state == MissionStateKind.Expired) return false;
            if (current.completed || current.state == MissionStateKind.Completed) return true;
            return !definition.HasObjectives && current.value >= Math.Max(0.0001f, definition.target);
        }

        // ---- Event entry points ---------------------------------------------------------------

        /// <summary>Legacy numeric report for objective-less missions (retained for existing mini-games).</summary>
        public void Report(string id, float amount = 1f)
        {
            MissionDefinition definition = Find(id);
            if (definition == null) return;
            long delta = amount <= 0f ? 0L : Math.Max(1L, (long)Math.Round(amount));
            if (!definition.HasObjectives)
            {
                MissionProgress current = EnsureProgress(id);
                RefreshSchedule(definition, current);
                ApplyLegacyProgress(definition, current, delta);
                return;
            }
            // Compatibility for callers that still report a mission id directly: apply to the first
            // objective with an empty eventId. Locked/completed states are respected by EvaluateMission.
            for (int i = 0; i < definition.objectives.Count; i++)
            {
                ObjectiveDefinition objective = definition.objectives[i];
                if (objective == null || objective.type != ObjectiveType.Event || !string.IsNullOrEmpty(objective.eventId)) continue;
                MissionProgress current = EnsureProgress(id);
                RefreshSchedule(definition, current);
                if (current.claimed || current.state == MissionStateKind.Expired || current.state == MissionStateKind.Completed || current.state == MissionStateKind.Claimed) return;
                EnsureActivation(definition, current);
                if (current.state == MissionStateKind.Locked) return;
                float before = current.value;
                ObjectiveProgress op = FindObjectiveProgress(current, objective.id, true);
                if (op == null || op.completed) return;
                op.value = Aggregate(objective, op.value, delta);
                op.completed = op.value >= Math.Max(1L, objective.target);
                EvaluateMission(definition, current, before, true);
                break;
            }
        }

        public void ReportEvent(GameplayEvent gameplayEvent)
        {
            if (string.IsNullOrWhiteSpace(gameplayEvent.eventId)) return;
            if (!eventGateOpen || !definitionsReady || restoring)
            {
                pendingEvents.Add(gameplayEvent);
                return;
            }
            ProcessEvent(gameplayEvent);
        }

        public void FlushPendingEvents()
        {
            if (!eventGateOpen || !definitionsReady || restoring || pendingEvents.Count == 0) return;
            GameplayEvent[] copy = pendingEvents.ToArray();
            pendingEvents.Clear();
            for (int i = 0; i < copy.Length; i++) ProcessEvent(copy[i]);
        }

        private void HandleBusEvent(GameplayEvent payload)
        {
            ReportEvent(payload);
        }

        private bool TryRegisterEventId(string uniqueId)
        {
            if (string.IsNullOrWhiteSpace(uniqueId)) return true;
            if (!processedEventIds.Add(uniqueId)) return false;
            if (state.processedEventIds == null) state.processedEventIds = new List<string>();
            state.processedEventIds.Add(uniqueId);
            return true;
        }

        private void ProcessEvent(GameplayEvent gameplayEvent)
        {
            if (restoring || !definitionsReady || string.IsNullOrWhiteSpace(gameplayEvent.eventId)) return;
            if (!TryRegisterEventId(gameplayEvent.uniqueId)) return;

            // Recalculate schedules/external objectives first so activation state is deterministic.
            EvaluateAll(null, false);

            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                MissionDefinition definition = activeDefinitions[i];
                if (!definition.HasObjectives) continue;
                MissionProgress current = EnsureProgress(definition.id);
                if (current.claimed || current.state == MissionStateKind.Claimed || current.state == MissionStateKind.Expired ||
                    current.state == MissionStateKind.Completed || current.state == MissionStateKind.Locked) continue;
                ApplyEventToObjectives(definition, current, gameplayEvent);
            }

            // Propagate prerequisite unlocks and external objective changes (CompleteMission, OwnItem, ...).
            EvaluateAll(null, true);
        }

        private void ApplyEventToObjectives(MissionDefinition definition, MissionProgress current, GameplayEvent gameplayEvent)
        {
            float before = current.value;
            bool matched = false;
            for (int i = 0; i < definition.objectives.Count; i++)
            {
                ObjectiveDefinition objective = definition.objectives[i];
                if (objective == null || objective.type != ObjectiveType.Event) continue;
                if (!string.Equals(objective.eventId, gameplayEvent.eventId, StringComparison.Ordinal)) continue;
                ObjectiveProgress op = FindObjectiveProgress(current, objective.id, true);
                if (op == null || op.completed) continue;
                long delta = Math.Max(0L, gameplayEvent.amount);
                if (delta == 0L) continue;
                op.value = Aggregate(objective, op.value, delta);
                op.completed = op.value >= Math.Max(1L, objective.target);
                matched = true;
            }
            if (matched) EvaluateMission(definition, current, before, true);
        }

        private long Aggregate(ObjectiveDefinition objective, long current, long incoming)
        {
            switch (objective.aggregation)
            {
                case ObjectiveAggregation.Max: return Math.Max(current, incoming);
                case ObjectiveAggregation.SetLatest: return incoming;
                default:
                    if (current > long.MaxValue - incoming) return long.MaxValue;
                    return current + incoming;
            }
        }

        private void ApplyLegacyProgress(MissionDefinition definition, MissionProgress current, long delta)
        {
            if (current.claimed || current.state == MissionStateKind.Expired || current.state == MissionStateKind.Completed ||
                current.state == MissionStateKind.Claimed || current.completed) return;
            EnsureActivation(definition, current);
            if (current.state == MissionStateKind.Locked) return;
            float before = current.value;
            float target = Math.Max(0.0001f, definition.target);
            current.value = Mathf.Min(target, current.value + delta);
            if (current.value >= target)
            {
                current.value = target;
                CompleteMission(definition, current, before);
                return;
            }
            if (current.value > 0f && current.state == MissionStateKind.Active)
                SetState(definition, current, MissionStateKind.InProgress);
            if (!Mathf.Approximately(before, current.value)) RaiseProgress(definition, current, before, current.value);
        }

        private void SetState(MissionDefinition definition, MissionProgress current, MissionStateKind next)
        {
            if (current.state == next) return;
            current.state = next;
            if (!restoring && StateChanged != null) StateChanged(definition, next);
        }

        private void EnsureActivation(MissionDefinition definition, MissionProgress current)
        {
            if (current.claimed || current.state == MissionStateKind.Claimed || current.state == MissionStateKind.Expired) return;
            if (current.state == MissionStateKind.Completed && current.completed) return;

            long now = EffectiveNowTicks();
            if (definition.missionType == MissionType.LimitedTime && !IsInsideLimitedWindow(definition, now))
            {
                long startTicks, endTicks;
                bool hasStart = GameClockFormat.TryParseUtc(definition.startUtc, out startTicks);
                bool hasEnd = GameClockFormat.TryParseUtc(definition.endUtc, out endTicks);
                if (hasEnd && now >= endTicks)
                {
                    if (!current.completed && !current.claimed) SetState(definition, current, MissionStateKind.Expired);
                }
                else if (hasStart && now < startTicks && !current.completed)
                {
                    SetState(definition, current, MissionStateKind.Locked);
                }
                return;
            }

            if (!PrerequisitesMet(definition))
            {
                if (current.state != MissionStateKind.Locked && !current.completed) SetState(definition, current, MissionStateKind.Locked);
                return;
            }

            if (!definition.autoActivate) return;
            if (!IsInsideLimitedWindow(definition, now)) return;
            if (current.state == MissionStateKind.Locked)
            {
                if (current.completed) SetState(definition, current, MissionStateKind.Completed);
                else if (HasAnyProgress(current)) SetState(definition, current, MissionStateKind.InProgress);
                else SetState(definition, current, MissionStateKind.Active);
            }
        }

        private static bool IsInsideLimitedWindow(MissionDefinition definition, long nowTicks)
        {
            if (definition.missionType != MissionType.LimitedTime) return true;
            long startTicks, endTicks;
            bool hasStart = GameClockFormat.TryParseUtc(definition.startUtc, out startTicks);
            bool hasEnd = GameClockFormat.TryParseUtc(definition.endUtc, out endTicks);
            if (hasStart && nowTicks < startTicks) return false;
            if (hasEnd && nowTicks >= endTicks) return false;
            return true;
        }

        /// <summary>Explicitly activates a mission authored with autoActivate=false (or an eligible locked mission).</summary>
        public bool Activate(string id)
        {
            LastActivationError = string.Empty;
            MissionDefinition definition = Find(id);
            MissionProgress current = GetProgress(id);
            if (definition == null || current == null) { LastActivationError = "Mission not found."; return false; }
            RefreshSchedule(definition, current);
            if (current.claimed || current.state == MissionStateKind.Claimed) { LastActivationError = "Mission is already claimed."; return false; }
            if (current.state == MissionStateKind.Expired) { LastActivationError = "Mission is expired."; return false; }
            if (current.state == MissionStateKind.Completed || current.completed) { LastActivationError = "Mission is already complete."; return false; }
            if (!PrerequisitesMet(definition)) { LastActivationError = "Mission prerequisites are not met."; return false; }
            if (!IsInsideLimitedWindow(definition, EffectiveNowTicks())) { LastActivationError = "Mission is outside its active time window."; return false; }
            if (current.state == MissionStateKind.Active || current.state == MissionStateKind.InProgress) return true;

            MissionStateKind prior = current.state;
            MissionStateKind target = HasAnyProgress(current) ? MissionStateKind.InProgress : MissionStateKind.Active;
            current.state = target;
            try { SaveIfPresent(); }
            catch (Exception exception)
            {
                current.state = prior;
                LastActivationError = "Saving mission activation failed: " + exception.Message;
                return false;
            }
            if (prior != target && StateChanged != null) StateChanged(definition, target);
            EvaluateMission(definition, current, current.value, true);
            return true;
        }

        private bool PrerequisitesMet(MissionDefinition definition)
        {
            if (definition.prerequisites == null) return true;
            for (int i = 0; i < definition.prerequisites.Count; i++)
            {
                string pre = definition.prerequisites[i];
                if (string.IsNullOrWhiteSpace(pre)) continue;
                if (!IsComplete(pre)) return false;
            }
            return true;
        }

        private bool HasAnyProgress(MissionProgress current)
        {
            if (current.value > 0f) return true;
            if (current.objectives != null)
                for (int i = 0; i < current.objectives.Count; i++)
                    if (current.objectives[i] != null && current.objectives[i].value > 0L) return true;
            return false;
        }

        private ObjectiveProgress FindObjectiveProgress(MissionProgress current, string objectiveId, bool create)
        {
            if (current.objectives == null) current.objectives = new List<ObjectiveProgress>();
            for (int i = 0; i < current.objectives.Count; i++)
            {
                ObjectiveProgress op = current.objectives[i];
                if (op != null && string.Equals(op.id, objectiveId, StringComparison.Ordinal)) return op;
            }
            if (!create) return null;
            ObjectiveProgress created = new ObjectiveProgress { id = objectiveId };
            current.objectives.Add(created);
            return created;
        }

        /// <summary>Deterministic recalculation hook for UI/tests after external state changes.</summary>
        public void EvaluateAll() { EvaluateAll(null, true); }

        private void EvaluateAll(GameplayEvent? gameplayEvent, bool raiseEvents)
        {
            RefreshAllSchedules();
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                MissionDefinition definition = activeDefinitions[i];
                MissionProgress current = EnsureProgress(definition.id);
                float before = current.value;
                EnsureActivation(definition, current);
                EvaluateMission(definition, current, before, raiseEvents);
            }
        }

        private void EvaluateMission(MissionDefinition definition, MissionProgress current, float beforeValue, bool raiseProgressEvent)
        {
            if (current.claimed || current.state == MissionStateKind.Expired) return;
            if (current.state == MissionStateKind.Completed && current.completed) return;
            if (!definition.HasObjectives) return;
            EnsureActivation(definition, current);
            if (current.state == MissionStateKind.Locked) return;

            bool allComplete = definition.objectives.Count > 0;
            long externalSum = 0L;
            long targetSum = 0L;
            bool anyProgress = false;
            for (int i = 0; i < definition.objectives.Count; i++)
            {
                ObjectiveDefinition objective = definition.objectives[i];
                if (objective == null) { allComplete = false; continue; }
                ObjectiveProgress op = FindObjectiveProgress(current, objective.id, true);
                long external = ExternalValue(objective);
                if (external >= 0L)
                {
                    long updated = objective.aggregation == ObjectiveAggregation.Max ? Math.Max(op.value, external) : external;
                    op.value = updated;
                }
                long objectiveTarget = Math.Max(1L, objective.target);
                if (op.value > 0L) anyProgress = true;
                op.completed = op.value >= objectiveTarget;
                if (!op.completed) allComplete = false;
                externalSum += Math.Min(op.value, objectiveTarget);
                targetSum += objectiveTarget;
            }
            if (definition.objectives.Count == 0) allComplete = false;

            float target = Math.Max(0.0001f, definition.target);
            current.value = targetSum > 0L ? target * ((float)externalSum / targetSum) : 0f;
            if (allComplete)
            {
                current.value = target;
                CompleteMission(definition, current, beforeValue);
                return;
            }

            if (current.state == MissionStateKind.Active && (anyProgress || current.value > 0f))
                SetState(definition, current, MissionStateKind.InProgress);
            else if (current.state == MissionStateKind.InProgress && !anyProgress && current.value <= 0f)
                SetState(definition, current, MissionStateKind.Active);

            if (raiseProgressEvent && !Mathf.Approximately(beforeValue, current.value))
                RaiseProgress(definition, current, beforeValue, current.value);
        }

        private void CompleteMission(MissionDefinition definition, MissionProgress current, float beforeValue)
        {
            bool firstCompletion = !current.completed;
            current.completed = true;
            if (firstCompletion || current.completedUtcTicks <= 0L) current.completedUtcTicks = EffectiveNowTicks();
            SetState(definition, current, MissionStateKind.Completed);
            if (!firstCompletion || restoring) return;
            RaiseProgress(definition, current, beforeValue, current.value);
            if (Completed != null) Completed(definition);
            PublishGameplayEvent(GameplayEvents.MissionCompleted, 1L, "mission-complete:" + definition.id + ":" + current.cycle);
        }

        private void PublishGameplayEvent(string eventId, long amount, string uniqueId)
        {
            GameplayEvent payload = new GameplayEvent(eventId, amount, uniqueId);
            if (Runtime != null) Runtime.Events.Publish(payload);
            else GameplayEvents.Publish(payload);
        }

        private void RaiseProgress(MissionDefinition definition, MissionProgress current, float beforeValue, float afterValue)
        {
            if (restoring) return;
            GameKitEvents.RaiseMissionProgressed(definition.id, beforeValue, afterValue);
            if (Progressed != null) Progressed(definition, current);
        }

        /// <summary>Returns -1 when the objective is event-driven, otherwise the current externally queried value.</summary>
        private long ExternalValue(ObjectiveDefinition objective)
        {
            switch (objective.type)
            {
                case ObjectiveType.ReachLevel:
                {
                    ProgressionSystem progression = GetService<ProgressionSystem>();
                    if (progression != null) return progression.Level;
                    XpSystem xp = GetService<XpSystem>();
                    return xp == null ? 0L : xp.Level;
                }
                case ObjectiveType.UnlockContent:
                {
                    ProgressionSystem progression = GetService<ProgressionSystem>();
                    return progression != null && progression.IsUnlocked(objective.unlockId) ? 1L : 0L;
                }
                case ObjectiveType.OwnItem:
                {
                    InventorySystem inventory = GetService<InventorySystem>();
                    return inventory == null ? 0L : inventory.Get(objective.itemId);
                }
                case ObjectiveType.CompleteMission:
                    return IsComplete(objective.missionId) ? 1L : 0L;
                default:
                    return -1L;
            }
        }

        // ---- Schedule -------------------------------------------------------------------------

        private long EffectiveNowTicks()
        {
            long now = clock.UtcNowTicks;
            if (now < state.lastSeenUtcTicks) return state.lastSeenUtcTicks;
            state.lastSeenUtcTicks = now;
            return now;
        }

        private void RefreshAllSchedules()
        {
            long now = EffectiveNowTicks();
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                MissionDefinition definition = activeDefinitions[i];
                MissionProgress current = EnsureProgress(definition.id);
                RefreshSchedule(definition, current, now);
            }
        }

        private void RefreshSchedule(MissionDefinition definition, MissionProgress current) { RefreshSchedule(definition, current, EffectiveNowTicks()); }

        private void RefreshSchedule(MissionDefinition definition, MissionProgress current, long nowTicks)
        {
            if (current.claimed && definition.IsRepeatable)
            {
                long cooldown = Math.Max(0, definition.repeatCooldownSeconds) * TimeSpan.TicksPerSecond;
                if (nowTicks - current.claimedUtcTicks >= cooldown)
                    ResetProgress(definition, current, current.periodKey, true);
            }

            if (definition.missionType == MissionType.Daily || definition.missionType == MissionType.Weekly)
            {
                string key = definition.missionType == MissionType.Daily ? GameClockFormat.DayKey(nowTicks) : GameClockFormat.IsoWeekKey(nowTicks);
                if (string.IsNullOrEmpty(current.periodKey))
                {
                    current.periodKey = key;
                }
                else if (!string.Equals(current.periodKey, key, StringComparison.Ordinal))
                {
                    ResetProgress(definition, current, key, true);
                }
            }
            else if (definition.missionType == MissionType.LimitedTime)
            {
                long startTicks, endTicks;
                bool hasStart = GameClockFormat.TryParseUtc(definition.startUtc, out startTicks);
                bool hasEnd = GameClockFormat.TryParseUtc(definition.endUtc, out endTicks);
                if (hasStart && nowTicks < startTicks)
                {
                    if (!current.completed && !current.claimed) SetState(definition, current, MissionStateKind.Locked);
                    return;
                }
                if (hasEnd && nowTicks >= endTicks)
                {
                    if (current.completed && !current.claimed) SetState(definition, current, MissionStateKind.Completed);
                    else if (!current.claimed) SetState(definition, current, MissionStateKind.Expired);
                    return;
                }
                // Inside the window: EnsureActivation handles explicit activation, autoActivate=false
                // missions and prerequisite gating. Never auto-activate here.
            }
        }

        private void ResetProgress(MissionDefinition definition, MissionProgress current, string periodKey, bool incrementCycle)
        {
            current.claimed = false;
            current.completed = false;
            current.value = 0f;
            current.completedUtcTicks = 0L;
            current.claimedUtcTicks = 0L;
            current.periodKey = periodKey;
            if (current.objectives != null)
            {
                for (int i = 0; i < current.objectives.Count; i++)
                {
                    if (current.objectives[i] == null) continue;
                    current.objectives[i].value = 0L;
                    current.objectives[i].completed = false;
                }
            }
            if (incrementCycle) current.cycle++;
            SetState(definition, current, definition.autoActivate ? MissionStateKind.Active : MissionStateKind.Locked);
        }

        // ---- Claiming -------------------------------------------------------------------------

        public bool Claim(string id)
        {
            LastClaimError = string.Empty;
            MissionDefinition definition = Find(id);
            MissionProgress current = GetProgress(id);
            if (definition == null || current == null) { LastClaimError = "Mission not found."; return false; }
            RefreshSchedule(definition, current);
            if (!definition.HasObjectives && current.value >= definition.target && !current.completed && !current.claimed)
            {
                current.value = Math.Max(0.0001f, definition.target);
                CompleteMission(definition, current, 0f);
            }
            if (current.claimed) { LastClaimError = "Mission reward is already claimed."; return false; }
            if (current.state != MissionStateKind.Completed && !current.completed)
            {
                LastClaimError = "Mission is not complete.";
                return false;
            }
            RewardGrantService grants = GetService<RewardGrantService>();
            if (grants == null) { LastClaimError = "RewardGrantService is missing."; return false; }
            string transactionId = "mission:" + definition.id + ":" + (current.periodKey ?? "permanent") + ":" + current.cycle;
            List<Reward> rewardList = new List<Reward>();
            if (definition.rewards != null)
                for (int i = 0; i < definition.rewards.Count; i++)
                    if (definition.rewards[i] != null) rewardList.Add(definition.rewards[i]);
            if (rewardList.Count == 0 && definition.reward != null) rewardList.Add(definition.reward);
            if (rewardList.Count == 0) { LastClaimError = "Mission has no reward configured."; return false; }

            bool granted;
            if (rewardList.Count == 1)
            {
                if (grants.IsGranted(transactionId)) granted = true;
                else
                {
                    try { granted = grants.Grant(transactionId, rewardList[0]); }
                    catch (Exception exception) { LastClaimError = exception.Message; granted = false; }
                }
            }
            else
            {
                if (AllBatchRewardsGranted(grants, transactionId, rewardList.Count)) granted = true;
                else
                {
                    try { grants.Grant(transactionId, rewardList); }
                    catch (Exception exception) { LastClaimError = exception.Message; }
                    granted = AllBatchRewardsGranted(grants, transactionId, rewardList.Count);
                }
            }
            if (!granted)
            {
                if (string.IsNullOrEmpty(LastClaimError)) LastClaimError = "Reward grant failed.";
                return false;
            }

            bool priorClaimed = current.claimed;
            bool priorCompleted = current.completed;
            MissionStateKind priorState = current.state;
            long priorClaimedTicks = current.claimedUtcTicks;
            current.claimed = true;
            current.completed = true;
            current.claimedUtcTicks = EffectiveNowTicks();
            current.state = MissionStateKind.Claimed;
            try
            {
                SaveIfPresent();
            }
            catch (Exception exception)
            {
                current.claimed = priorClaimed;
                current.completed = priorCompleted;
                current.state = priorState;
                current.claimedUtcTicks = priorClaimedTicks;
                LastClaimError = "Saving mission claim failed: " + exception.Message;
                return false;
            }
            if (priorState != MissionStateKind.Claimed && StateChanged != null) StateChanged(definition, MissionStateKind.Claimed);
            if (Claimed != null) Claimed(definition);
            if (definition.IsRepeatable && definition.repeatCooldownSeconds <= 0)
            {
                ResetProgress(definition, current, current.periodKey, true);
                EvaluateMission(definition, current, 0f, false);
            }
            return true;
        }

        private static bool AllBatchRewardsGranted(RewardGrantService grants, string transactionId, int count)
        {
            for (int i = 0; i < count; i++)
                if (!grants.IsGranted(transactionId + ":" + i)) return false;
            return true;
        }

        private void SaveIfPresent()
        {
            SaveSystem save = GetService<SaveSystem>();
            if (save != null) save.Save();
        }

        // ---- Persistence ----------------------------------------------------------------------

        public string CaptureJson()
        {
            state.schemaVersion = CurrentSchemaVersion;
            state.missions = new List<MissionProgress>();
            foreach (KeyValuePair<string, MissionProgress> pair in progress)
            {
                if (pair.Value == null) continue;
                if (pair.Value.objectives == null) pair.Value.objectives = new List<ObjectiveProgress>();
                state.missions.Add(pair.Value);
            }
            if (state.processedEventIds == null) state.processedEventIds = new List<string>();
            return JsonUtility.ToJson(state);
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            MissionState parsed;
            return TryParseState(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            MissionState parsed;
            string error;
            if (!TryParseState(json, out parsed, out error))
            {
                LastRestoreError = error ?? string.Empty;
                Debug.LogWarning("[GameKit] Mission restore rejected: " + error);
                return;
            }
            state = parsed;
            progress.Clear();
            processedEventIds.Clear();
            for (int i = 0; i < state.processedEventIds.Count; i++)
                if (!string.IsNullOrEmpty(state.processedEventIds[i])) processedEventIds.Add(state.processedEventIds[i]);
            RebuildDefinitions(false);
            for (int i = 0; i < state.missions.Count; i++)
            {
                MissionProgress restored = state.missions[i];
                if (restored == null || string.IsNullOrEmpty(restored.id)) continue;
                if (!definitionById.ContainsKey(restored.id)) continue;
                if (restored.objectives == null) restored.objectives = new List<ObjectiveProgress>();
                progress[restored.id] = restored;
            }
            RebuildDefinitions();
            LastRestoreError = string.Empty;
            restoring = true;
            try
            {
                RefreshAllSchedules();
                EvaluateAll(null, false);
            }
            finally
            {
                restoring = false;
            }
            eventGateOpen = true;
            FlushPendingEvents();
        }

        private static bool TryParseState(string json, out MissionState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "Mission save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<MissionState>(json); }
            catch (Exception exception) { error = "Mission save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "Mission save is empty."; return false; }
            if (json.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) < 0) parsed.schemaVersion = 0;
            if (parsed.schemaVersion < 0 || parsed.schemaVersion > CurrentSchemaVersion)
            {
                error = "Mission save schema version " + parsed.schemaVersion + " is not supported.";
                parsed = null;
                return false;
            }
            if (json.IndexOf("\"missions\"", StringComparison.Ordinal) < 0)
            { error = "Mission save is missing missions."; parsed = null; return false; }
            if (parsed.missions == null) { error = "Mission save is missing missions."; return false; }
            if (parsed.lastSeenUtcTicks < 0L) { error = "Mission save has a negative last-seen timestamp."; parsed = null; return false; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.missions.Count; i++)
            {
                MissionProgress p = parsed.missions[i];
                if (p == null) { error = "Mission save contains a null progress entry."; parsed = null; return false; }
                if (string.IsNullOrWhiteSpace(p.id)) { error = "Mission save contains an empty mission id."; parsed = null; return false; }
                if (!ids.Add(p.id)) { error = "Mission save contains duplicate mission '" + p.id + "'."; parsed = null; return false; }
                if (p.cycle < 0) { error = "Mission '" + p.id + "' has a negative cycle."; parsed = null; return false; }
                if (!Enum.IsDefined(typeof(MissionStateKind), p.state)) { error = "Mission '" + p.id + "' has an unknown state."; parsed = null; return false; }
                if (p.completedUtcTicks < 0L || p.claimedUtcTicks < 0L) { error = "Mission '" + p.id + "' has a negative timestamp."; parsed = null; return false; }
                if (p.objectives == null) p.objectives = new List<ObjectiveProgress>();
                var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < p.objectives.Count; j++)
                {
                    ObjectiveProgress objective = p.objectives[j];
                    if (objective == null || string.IsNullOrWhiteSpace(objective.id) || objective.value < 0L || !objectiveIds.Add(objective.id))
                    { error = "Mission '" + p.id + "' has an invalid objective progress entry."; parsed = null; return false; }
                }
                if (parsed.schemaVersion < CurrentSchemaVersion && p.state == MissionStateKind.Locked && (p.claimed || p.value > 0f))
                {
                    p.state = p.claimed ? MissionStateKind.Claimed : MissionStateKind.InProgress;
                }
            }
            if (parsed.processedEventIds == null) parsed.processedEventIds = new List<string>();
            var eventIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.processedEventIds.Count; i++)
            {
                string eventId = parsed.processedEventIds[i];
                if (string.IsNullOrWhiteSpace(eventId) || !eventIds.Add(eventId))
                { error = "Mission save contains an invalid processed event id."; parsed = null; return false; }
            }
            if (parsed.schemaVersion < CurrentSchemaVersion && !string.IsNullOrWhiteSpace(json) && json.IndexOf("\"missions\"", StringComparison.Ordinal) >= 0 && json.IndexOf("\"value\"", StringComparison.Ordinal) >= 0)
            {
                // Legacy v0/v1 saves only had id/value/claimed. Mark claimed entries as Claimed.
                for (int i = 0; i < parsed.missions.Count; i++)
                {
                    MissionProgress p = parsed.missions[i];
                    if (p.claimed) { p.completed = true; p.state = MissionStateKind.Claimed; }
                }
            }
            parsed.schemaVersion = CurrentSchemaVersion;
            return true;
        }
    }
}
