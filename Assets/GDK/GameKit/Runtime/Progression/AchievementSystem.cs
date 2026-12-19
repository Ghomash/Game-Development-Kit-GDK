using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Event-driven achievements with idempotent unlock timestamps, objective progress, tiers and
    /// explicit reward claiming separated from unlock detection.
    /// </summary>
    public sealed class AchievementSystem : GameKitServiceBehaviour, IGameKitValidatedSaveParticipant
    {
        public const string Key = "achievements";
        public const int CurrentSchemaVersion = 2;

        [SerializeField] private List<AchievementDefinition> definitions = new List<AchievementDefinition>();
        [SerializeField] private MissionCatalog catalog;

        private readonly List<AchievementDefinition> activeDefinitions = new List<AchievementDefinition>();
        private readonly Dictionary<string, AchievementDefinition> definitionById = new Dictionary<string, AchievementDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, AchievementProgress> progress = new Dictionary<string, AchievementProgress>(StringComparer.Ordinal);
        private readonly HashSet<string> processedEventIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<GameplayEvent> pendingEvents = new List<GameplayEvent>();
        private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> unlockingIds = new HashSet<string>(StringComparer.Ordinal);
        private AchievementState state = new AchievementState();
        private IGameClock clock = new SystemGameClock();
        private ProgressionSystem hookedProgression;
        private MissionSystem hookedMissions;
        private InventorySystem hookedInventory;
        private bool eventGateOpen;
        private bool definitionsReady;
        private bool subscribed;

        private struct RewardGrantEntry
        {
            public string transactionId;
            public Reward reward;
        }

        public string SaveKey { get { return Key; } }
        public string LastRestoreError { get; private set; }
        public string LastClaimError { get; private set; }
        public string LastRewardError { get; private set; }
        public bool HasLoadedDefinitions { get { return definitionsReady; } }
        public event Action<AchievementDefinition> Unlocked;
        public event Action<AchievementDefinition> Progressed;
        public event Action<AchievementDefinition, bool> Claimed;
        public event Action<AchievementDefinition, int, AchievementTier> TierReached;

        public IReadOnlyList<AchievementDefinition> Definitions { get { return activeDefinitions; } }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }

        public void SetDefinitions(IEnumerable<AchievementDefinition> value)
        {
            definitions.Clear();
            if (value != null) definitions.AddRange(value);
            definitionsReady = definitions.Count > 0 || catalog != null;
            RebuildDefinitions();
            if (eventGateOpen) FlushPendingEvents();
        }

        public void SetCatalog(MissionCatalog value)
        {
            catalog = value;
            definitionsReady = value != null || definitions.Count > 0;
            RebuildDefinitions();
            if (eventGateOpen) FlushPendingEvents();
        }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            definitionsReady = catalog != null || definitions.Count > 0;
            RebuildDefinitions();
            EnsureSubscriptions();
            HookProgression();
            HookMissions();
            HookInventory();
            if (Application.isPlaying) StartCoroutine(OpenGateNextFrame());
            else OpenEventGate();
        }

        private void Start()
        {
            EnsureSubscriptions();
            HookProgression();
            HookMissions();
            HookInventory();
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
            UnhookMissions();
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
            hookedProgression.LevelChanged += HandleProgressionChanged;
            hookedProgression.Unlocked += HandleProgressionUnlocked;
        }

        private void UnhookProgression()
        {
            if (hookedProgression == null) return;
            hookedProgression.LevelChanged -= HandleProgressionChanged;
            hookedProgression.Unlocked -= HandleProgressionUnlocked;
            hookedProgression = null;
        }

        private void HookMissions()
        {
            MissionSystem found = GetService<MissionSystem>();
            if (ReferenceEquals(found, hookedMissions)) return;
            UnhookMissions();
            hookedMissions = found;
            if (hookedMissions != null) hookedMissions.Completed += HandleMissionCompleted;
        }

        private void UnhookMissions()
        {
            if (hookedMissions == null) return;
            hookedMissions.Completed -= HandleMissionCompleted;
            hookedMissions = null;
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

        private void HandleProgressionChanged(int previousLevel, int level) { EvaluateAll(null, false); }
        private void HandleProgressionUnlocked(string id) { EvaluateAll(null, false); }
        private void HandleMissionCompleted(MissionDefinition definition) { EvaluateAll(null, false); }
        private void HandleInventoryChanged(string id, int previousAmount, int amount) { EvaluateAll(null, false); }

        private void RebuildDefinitions()
        {
            activeDefinitions.Clear();
            definitionById.Clear();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            AddDefinitions(definitions, seen);
            if (catalog != null) AddDefinitions(catalog.achievements, seen);
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                AchievementDefinition definition = activeDefinitions[i];
                AchievementProgress current;
                if (!progress.TryGetValue(definition.id, out current) || current == null)
                {
                    current = new AchievementProgress { id = definition.id, objectives = new List<ObjectiveProgress>() };
                    progress[definition.id] = current;
                }
                if (current.objectives == null) current.objectives = new List<ObjectiveProgress>();
                if (definition.objectives != null)
                    for (int j = 0; j < definition.objectives.Count; j++)
                        if (definition.objectives[j] != null) FindObjectiveProgress(current, definition.objectives[j].id, true);
            }
        }

        private void AddDefinitions(List<AchievementDefinition> source, HashSet<string> seen)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                AchievementDefinition definition = source[i];
                if (definition == null || string.IsNullOrWhiteSpace(definition.id) || !seen.Add(definition.id)) continue;
                activeDefinitions.Add(definition);
                definitionById[definition.id] = definition;
            }
        }

        public AchievementDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            AchievementDefinition definition;
            return definitionById.TryGetValue(id, out definition) ? definition : null;
        }

        public bool IsUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (unlocked.Contains(id)) return true;
            AchievementProgress current;
            return progress.TryGetValue(id, out current) && current != null && current.unlocked;
        }

        public AchievementProgress GetProgress(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            AchievementProgress current;
            if (progress.TryGetValue(id, out current) && current != null) return current;
            current = EnsureProgress(id);
            return current;
        }

        private AchievementProgress EnsureProgress(string id)
        {
            AchievementProgress current;
            if (progress.TryGetValue(id, out current) && current != null) return current;
            AchievementDefinition definition = Find(id);
            if (definition == null) return null;
            current = new AchievementProgress { id = id, objectives = new List<ObjectiveProgress>() };
            if (definition.objectives != null)
                for (int i = 0; i < definition.objectives.Count; i++)
                    if (definition.objectives[i] != null) current.objectives.Add(new ObjectiveProgress { id = definition.objectives[i].id });
            if (unlocked.Contains(id)) current.unlocked = true;
            progress[id] = current;
            return current;
        }

        /// <summary>
        /// Legacy direct unlock for objective-less definitions. Criteria-driven achievements must be
        /// completed through their objectives so unlocks cannot bypass progress.
        /// </summary>
        public bool Unlock(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            AchievementDefinition definition = Find(id);
            if (definition == null) return false;
            AchievementProgress current = EnsureProgress(id);
            if (current == null || current.unlocked || unlocked.Contains(id)) return false;
            if (definition.HasObjectives || !definition.hasLegacyUnlock)
            {
                LastRewardError = "Achievement '" + id + "' requires its objectives and cannot be unlocked directly.";
                return false;
            }
            return UnlockInternal(definition, current, definition.grantRewardOnUnlock, true);
        }

        public void ReportEvent(GameplayEvent gameplayEvent)
        {
            if (string.IsNullOrWhiteSpace(gameplayEvent.eventId)) return;
            if (!eventGateOpen || !definitionsReady)
            {
                pendingEvents.Add(gameplayEvent);
                return;
            }
            ProcessEvent(gameplayEvent);
        }

        public void FlushPendingEvents()
        {
            if (!eventGateOpen || !definitionsReady || pendingEvents.Count == 0) return;
            GameplayEvent[] copy = pendingEvents.ToArray();
            pendingEvents.Clear();
            for (int i = 0; i < copy.Length; i++) ProcessEvent(copy[i]);
        }

        private void HandleBusEvent(GameplayEvent payload) { ReportEvent(payload); }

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
            if (string.IsNullOrWhiteSpace(gameplayEvent.eventId)) return;
            if (!definitionsReady) return;
            if (!TryRegisterEventId(gameplayEvent.uniqueId)) return;
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                AchievementDefinition definition = activeDefinitions[i];
                if (definition == null) continue;
                AchievementProgress current = EnsureProgress(definition.id);
                if (current == null || current.unlocked || unlocked.Contains(definition.id) || unlockingIds.Contains(definition.id)) continue;
                long delta = Math.Max(0L, gameplayEvent.amount);
                if (definition.HasObjectives && delta > 0L)
                {
                    for (int j = 0; j < definition.objectives.Count; j++)
                    {
                        ObjectiveDefinition objective = definition.objectives[j];
                        if (objective == null || objective.type != ObjectiveType.Event) continue;
                        if (!string.Equals(objective.eventId, gameplayEvent.eventId, StringComparison.Ordinal)) continue;
                        ObjectiveProgress op = FindObjectiveProgress(current, objective.id, true);
                        if (op == null || op.completed) continue;
                        op.value = Aggregate(objective, op.value, delta);
                        op.completed = op.value >= Math.Max(1L, objective.target);
                    }
                }
                // Always re-evaluate after an event: external objectives (level, item, unlock,
                // mission completion) may have changed because of this gameplay event.
                EvaluateAchievement(definition, current, true);
            }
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

        private ObjectiveProgress FindObjectiveProgress(AchievementProgress current, string objectiveId, bool create)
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
                {
                    MissionSystem missions = GetService<MissionSystem>();
                    return missions != null && missions.IsComplete(objective.missionId) ? 1L : 0L;
                }
                default:
                    return -1L;
            }
        }

        public void EvaluateAll() { EvaluateAll(null, true); }

        private void EvaluateAll(GameplayEvent? gameplayEvent, bool raiseEvents)
        {
            for (int i = 0; i < activeDefinitions.Count; i++)
            {
                AchievementDefinition definition = activeDefinitions[i];
                if (definition == null || !definition.HasObjectives) continue;
                AchievementProgress current = EnsureProgress(definition.id);
                if (current == null || current.unlocked || unlockingIds.Contains(definition.id)) continue;
                EvaluateAchievement(definition, current, raiseEvents);
            }
        }

        private void EvaluateAchievement(AchievementDefinition definition, AchievementProgress current, bool raiseEvents)
        {
            if (current == null || current.unlocked || unlocked.Contains(definition.id) || unlockingIds.Contains(definition.id)) return;
            if (definition.objectives == null || definition.objectives.Count == 0) return;

            long beforeSum = SumObjectiveValues(current);
            bool allComplete = true;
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
                op.completed = op.value >= Math.Max(1L, objective.target);
                if (!op.completed) allComplete = false;
            }

            if (allComplete)
            {
                UnlockInternal(definition, current, definition.grantRewardOnUnlock, true);
                return;
            }

            int reached = Math.Min(definition.tiers == null ? 0 : definition.tiers.Count, ComputeTierIndex(definition, current));
            if (reached > current.tierIndex)
            {
                int previous = current.tierIndex;
                current.tierIndex = reached;
                if (raiseEvents) RaiseTierEvents(definition, previous, reached);
            }

            bool changed = beforeSum != SumObjectiveValues(current);
            if (changed && raiseEvents && Progressed != null) Progressed(definition);
        }

        private long SumObjectiveValues(AchievementProgress current)
        {
            long sum = 0L;
            if (current == null || current.objectives == null) return sum;
            for (int i = 0; i < current.objectives.Count; i++)
            {
                ObjectiveProgress op = current.objectives[i];
                if (op == null || op.value <= 0L) continue;
                if (sum > long.MaxValue - op.value) return long.MaxValue;
                sum += op.value;
            }
            return sum;
        }

        private static long MeasuredValue(AchievementProgress current)
        {
            long best = 0L;
            if (current == null || current.objectives == null) return 0L;
            for (int i = 0; i < current.objectives.Count; i++)
                if (current.objectives[i] != null && current.objectives[i].value > best) best = current.objectives[i].value;
            return best;
        }

        private static int ComputeTierIndex(AchievementDefinition definition, AchievementProgress current)
        {
            if (definition.tiers == null || definition.tiers.Count == 0) return 0;
            long measured = MeasuredValue(current);
            int reached = 0;
            for (int i = 0; i < definition.tiers.Count; i++)
            {
                AchievementTier tier = definition.tiers[i];
                if (tier != null && tier.threshold <= measured) reached = i + 1;
            }
            return reached;
        }

        private void RaiseTierEvents(AchievementDefinition definition, int previousTier, int reachedTier)
        {
            if (definition.tiers == null || TierReached == null) return;
            for (int i = Math.Max(0, previousTier); i < reachedTier && i < definition.tiers.Count; i++)
            {
                AchievementTier tier = definition.tiers[i];
                if (tier != null) TierReached(definition, i, tier);
            }
        }

        private bool UnlockInternal(AchievementDefinition definition, AchievementProgress current, bool grantOnUnlock, bool raiseEvents)
        {
            if (current == null || current.unlocked || unlocked.Contains(definition.id) || unlockingIds.Contains(definition.id)) return false;
            unlockingIds.Add(definition.id);
            try
            {
                LastRewardError = string.Empty;
                int previousTier = current.tierIndex;
                int reachedTier = Math.Min(definition.tiers == null ? 0 : definition.tiers.Count,
                    Math.Max(previousTier, ComputeTierIndex(definition, current)));

                if (grantOnUnlock)
                {
                    List<RewardGrantEntry> entries = new List<RewardGrantEntry>();
                    AddBaseRewardEntries(definition, entries);
                    AddTierRewardEntries(definition, reachedTier, entries);
                    if (!TryGrantPending(entries)) return false;
                }

                long now = clock.UtcNowTicks;
                bool priorUnlocked = current.unlocked;
                long priorUnlockedTicks = current.unlockedUtcTicks;
                bool priorClaimed = current.claimed;
                long priorClaimedTicks = current.claimedUtcTicks;
                int priorTier = current.tierIndex;

                current.unlocked = true;
                current.unlockedUtcTicks = now;
                current.tierIndex = reachedTier;
                if (grantOnUnlock)
                {
                    current.claimed = true;
                    current.claimedUtcTicks = now;
                }
                unlocked.Add(definition.id);

                try { SaveIfPresent(); }
                catch (Exception exception)
                {
                    current.unlocked = priorUnlocked;
                    current.unlockedUtcTicks = priorUnlockedTicks;
                    current.claimed = priorClaimed;
                    current.claimedUtcTicks = priorClaimedTicks;
                    current.tierIndex = priorTier;
                    if (!priorUnlocked) unlocked.Remove(definition.id);
                    LastRewardError = "Saving achievement unlock failed: " + exception.Message;
                    return false;
                }

                if (reachedTier > previousTier && raiseEvents) RaiseTierEvents(definition, previousTier, reachedTier);
                GameKitEvents.RaiseAchievementUnlocked(definition.id);
                GameplayEvent unlockPayload = new GameplayEvent(GameplayEvents.AchievementUnlocked, 1L, "achievement-unlock:" + definition.id);
                if (Runtime != null) Runtime.Events.Publish(unlockPayload);
                else GameplayEvents.Publish(unlockPayload);
                if (Unlocked != null) Unlocked(definition);
                return true;
            }
            finally
            {
                unlockingIds.Remove(definition.id);
            }
        }

        /// <summary>Claims the achievement rewards explicitly. Unlock and reward claiming are separate steps unless grantRewardOnUnlock is enabled.</summary>
        public bool Claim(string id)
        {
            LastClaimError = string.Empty;
            LastRewardError = string.Empty;
            AchievementDefinition definition = Find(id);
            AchievementProgress current = GetProgress(id);
            if (definition == null || current == null) { LastClaimError = "Achievement not found."; return false; }
            if (!current.unlocked && !unlocked.Contains(id)) { LastClaimError = "Achievement is not unlocked."; return false; }
            if (current.claimed) { LastClaimError = "Achievement reward is already claimed."; return false; }

            int reachedTier = Math.Min(definition.tiers == null ? 0 : definition.tiers.Count,
                Math.Max(current.tierIndex, ComputeTierIndex(definition, current)));
            List<RewardGrantEntry> entries = new List<RewardGrantEntry>();
            AddBaseRewardEntries(definition, entries);
            AddTierRewardEntries(definition, reachedTier, entries);
            if (entries.Count == 0) { LastClaimError = "Achievement has no reward configured."; return false; }

            if (!TryGrantPending(entries))
            {
                LastClaimError = string.IsNullOrEmpty(LastRewardError) ? "Reward grant failed." : LastRewardError;
                return false;
            }

            bool priorClaimed = current.claimed;
            long priorTicks = current.claimedUtcTicks;
            int priorTier = current.tierIndex;
            current.claimed = true;
            current.tierIndex = reachedTier;
            current.claimedUtcTicks = clock.UtcNowTicks;
            try { SaveIfPresent(); }
            catch (Exception exception)
            {
                current.claimed = priorClaimed;
                current.claimedUtcTicks = priorTicks;
                current.tierIndex = priorTier;
                LastClaimError = "Saving achievement claim failed: " + exception.Message;
                LastRewardError = LastClaimError;
                return false;
            }
            if (reachedTier > priorTier) RaiseTierEvents(definition, priorTier, reachedTier);
            if (Claimed != null) Claimed(definition, true);
            return true;
        }

        private void AddBaseRewardEntries(AchievementDefinition definition, List<RewardGrantEntry> entries)
        {
            List<Reward> rewards = CollectBaseRewards(definition);
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i] == null) continue;
                string tx = "achievement:" + definition.id + (rewards.Count > 1 ? ":" + i : string.Empty);
                entries.Add(new RewardGrantEntry { transactionId = tx, reward = rewards[i] });
            }
        }

        private void AddTierRewardEntries(AchievementDefinition definition, int reachedTier, List<RewardGrantEntry> entries)
        {
            if (definition.tiers == null) return;
            int count = Math.Min(reachedTier, definition.tiers.Count);
            for (int i = 0; i < count; i++)
            {
                AchievementTier tier = definition.tiers[i];
                if (tier == null || tier.reward == null) continue;
                entries.Add(new RewardGrantEntry
                {
                    transactionId = "achievement:" + definition.id + ":tier:" + i,
                    reward = tier.reward
                });
            }
        }

        private bool TryGrantPending(List<RewardGrantEntry> entries)
        {
            if (entries == null || entries.Count == 0) return true;
            RewardGrantService grants = GetService<RewardGrantService>();
            if (grants == null) { LastRewardError = "RewardGrantService is missing."; return false; }
            for (int i = 0; i < entries.Count; i++)
            {
                RewardGrantEntry entry = entries[i];
                if (entry.reward == null) continue;
                if (grants.IsGranted(entry.transactionId)) continue;
                bool granted;
                string error = null;
                try { granted = grants.Grant(entry.transactionId, entry.reward); }
                catch (Exception exception) { error = exception.Message; granted = false; }
                if (!granted)
                {
                    LastRewardError = !string.IsNullOrEmpty(error)
                        ? error
                        : "Reward grant failed for " + entry.transactionId + ".";
                    return false;
                }
            }
            return true;
        }

        private static List<Reward> CollectBaseRewards(AchievementDefinition definition)
        {
            List<Reward> rewards = new List<Reward>();
            if (definition.rewards != null)
                for (int i = 0; i < definition.rewards.Count; i++)
                    if (definition.rewards[i] != null) rewards.Add(definition.rewards[i]);
            if (rewards.Count == 0 && definition.reward != null) rewards.Add(definition.reward);
            return rewards;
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
            state.achievements = new List<AchievementProgress>();
            foreach (KeyValuePair<string, AchievementProgress> pair in progress)
            {
                if (pair.Value == null) continue;
                if (pair.Value.objectives == null) pair.Value.objectives = new List<ObjectiveProgress>();
                state.achievements.Add(pair.Value);
            }
            state.unlocked = new List<string>();
            foreach (KeyValuePair<string, AchievementProgress> pair in progress)
                if (pair.Value != null && pair.Value.unlocked) state.unlocked.Add(pair.Key);
            foreach (string id in unlocked)
                if (!state.unlocked.Contains(id)) state.unlocked.Add(id);
            if (state.processedEventIds == null) state.processedEventIds = new List<string>();
            return JsonUtility.ToJson(state);
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            AchievementState parsed;
            return TryParseState(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            AchievementState parsed;
            string error;
            if (!TryParseState(json, out parsed, out error))
            {
                LastRestoreError = error ?? string.Empty;
                Debug.LogWarning("[GameKit] Achievement restore rejected: " + error);
                return;
            }
            state = parsed;
            progress.Clear();
            processedEventIds.Clear();
            unlocked.Clear();
            for (int i = 0; i < state.processedEventIds.Count; i++)
                if (!string.IsNullOrEmpty(state.processedEventIds[i])) processedEventIds.Add(state.processedEventIds[i]);
            for (int i = 0; i < state.achievements.Count; i++)
            {
                AchievementProgress p = state.achievements[i];
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                if (p.objectives == null) p.objectives = new List<ObjectiveProgress>();
                progress[p.id] = p;
                if (p.unlocked) unlocked.Add(p.id);
            }
            long now = clock.UtcNowTicks;
            for (int i = 0; i < state.unlocked.Count; i++)
            {
                string id = state.unlocked[i];
                if (string.IsNullOrEmpty(id)) continue;
                AchievementProgress p;
                if (!progress.TryGetValue(id, out p) || p == null)
                {
                    p = new AchievementProgress { id = id, objectives = new List<ObjectiveProgress>() };
                    progress[id] = p;
                }
                if (!p.unlocked)
                {
                    p.unlocked = true;
                    if (p.unlockedUtcTicks <= 0L) p.unlockedUtcTicks = now;
                }
                if (p.unlockedUtcTicks <= 0L) p.unlockedUtcTicks = now;
                unlocked.Add(id);
            }
            for (int i = 0; i < state.achievements.Count; i++)
            {
                AchievementProgress p = state.achievements[i];
                if (p == null || !p.unlocked) continue;
                if (p.unlockedUtcTicks <= 0L) p.unlockedUtcTicks = now;
                unlocked.Add(p.id);
            }
            LastRestoreError = string.Empty;
            // Restore is deterministic and side-effect free: no save, no EvaluateAll, no unlock or
            // claim events are emitted while loading a save. Rebuild cached definitions only.
            RebuildDefinitions();
            eventGateOpen = true;
            FlushPendingEvents();
        }

        private static bool TryParseState(string json, out AchievementState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "Achievement save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<AchievementState>(json); }
            catch (Exception exception) { error = "Achievement save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "Achievement save is empty."; return false; }
            if (json.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) < 0) parsed.schemaVersion = 0;
            if (parsed.schemaVersion < 0 || parsed.schemaVersion > CurrentSchemaVersion)
            { error = "Achievement save schema version " + parsed.schemaVersion + " is not supported."; parsed = null; return false; }
            if (parsed.achievements == null) parsed.achievements = new List<AchievementProgress>();
            if (parsed.unlocked == null) parsed.unlocked = new List<string>();
            if (parsed.processedEventIds == null) parsed.processedEventIds = new List<string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.achievements.Count; i++)
            {
                AchievementProgress p = parsed.achievements[i];
                if (p == null || string.IsNullOrWhiteSpace(p.id) || !ids.Add(p.id))
                { error = "Achievement save contains an invalid or duplicate progress entry."; parsed = null; return false; }
                if (p.objectives == null) p.objectives = new List<ObjectiveProgress>();
                if (p.unlockedUtcTicks < 0L || p.claimedUtcTicks < 0L)
                { error = "Achievement '" + p.id + "' has a negative timestamp."; parsed = null; return false; }
                if (p.tierIndex < 0) { error = "Achievement '" + p.id + "' has a negative tier index."; parsed = null; return false; }
                if (parsed.schemaVersion >= CurrentSchemaVersion && p.claimed && !p.unlocked)
                { error = "Achievement '" + p.id + "' is claimed without being unlocked."; parsed = null; return false; }
                var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < p.objectives.Count; j++)
                {
                    ObjectiveProgress objective = p.objectives[j];
                    if (objective == null || string.IsNullOrWhiteSpace(objective.id) || objective.value < 0L || !objectiveIds.Add(objective.id))
                    { error = "Achievement '" + p.id + "' has invalid objective progress."; parsed = null; return false; }
                }
            }
            var unlockedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.unlocked.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(parsed.unlocked[i]) || !unlockedIds.Add(parsed.unlocked[i]))
                { error = "Achievement save contains an empty or duplicate unlocked id."; parsed = null; return false; }
            }
            var eventIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.processedEventIds.Count; i++)
            {
                string eventId = parsed.processedEventIds[i];
                if (string.IsNullOrWhiteSpace(eventId) || !eventIds.Add(eventId))
                { error = "Achievement save contains an invalid processed event id."; parsed = null; return false; }
            }
            if (parsed.schemaVersion < CurrentSchemaVersion)
            {
                for (int i = 0; i < parsed.achievements.Count; i++)
                {
                    AchievementProgress p = parsed.achievements[i];
                    if (p.claimed && !p.unlocked)
                    {
                        p.unlocked = true;
                        p.unlockedUtcTicks = p.claimedUtcTicks;
                    }
                }
            }
            parsed.schemaVersion = CurrentSchemaVersion;
            return true;
        }
    }
}
