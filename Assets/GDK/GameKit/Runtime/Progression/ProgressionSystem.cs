using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Single authoritative owner of player progression (total XP, derived level and unlocked ids).
    /// Persists one versioned DTO through the existing SaveSystem; never holds scene references in state.
    /// </summary>
    public sealed class ProgressionSystem : GameKitServiceBehaviour, IGameKitSaveParticipant, IGameKitValidatedSaveParticipant
    {
        public const string Key = "progression";
        public const int CurrentSchemaVersion = 1;

        [SerializeField] private ProgressionConfig config;

        private ProgressionStateDto state = new ProgressionStateDto();
        private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<UnlockDefinition> unlockDefinitions = new List<UnlockDefinition>();
        private readonly List<string> configErrors = new List<string>();
        private int[] levelNumbers = new int[0];
        private long[] levelThresholds = new long[0];
        private bool configValid;

        private bool isEvaluating;
        private bool pendingEvaluation;
        private string pendingPurchaseProductId;
        private string pendingPurchaseTransactionId;
        private string pendingMilestoneId;
        private string pendingMilestoneTransactionId;

        private MissionSystem hookedMissions;
        private IapStoreService hookedStore;

        public string SaveKey { get { return Key; } }
        public ProgressionConfig Config { get { return config; } }
        public bool IsConfigValid { get { return configValid; } }
        public IReadOnlyList<string> ConfigErrors { get { return configErrors; } }
        public IReadOnlyList<string> UnlockedIds { get { return state.unlockedIds; } }
        public string LastRestoreError { get; private set; }
        public string LastUnlockError { get; private set; }

        public int SchemaVersion { get { return state.schemaVersion; } }
        public long TotalXp { get { return state.totalXp; } }
        public int Level { get { return LevelForTotalXp(state.totalXp); } }
        public int MaxLevel { get { return configValid && levelNumbers.Length > 0 ? levelNumbers[levelNumbers.Length - 1] : 1; } }
        public long XpIntoCurrentLevel { get { return XpIntoLevel(state.totalXp); } }
        public long XpForNextLevel { get { return XpForNextLevelFrom(state.totalXp); } }
        public long NextLevelTotalXp { get { return NextLevelTotalXpFrom(state.totalXp); } }
        public bool AtMaxLevel { get { return configValid && levelThresholds.Length > 0 && LevelForTotalXp(state.totalXp) >= levelNumbers[levelNumbers.Length - 1]; } }

        public event Action<long, long> XpChanged;
        public event Action<int, int> LevelChanged;
        public event Action<string> Unlocked;
        public event Action Restored;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            if (state == null)
            {
                state = new ProgressionStateDto();
            }
            if (state.unlockedIds == null) state.unlockedIds = new List<string>();
            unlocked.Clear();
            for (int i = 0; i < state.unlockedIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(state.unlockedIds[i])) unlocked.Add(state.unlockedIds[i]);
            }
            LastRestoreError = string.Empty;
            LastUnlockError = string.Empty;
            CompileConfig();
            HookExternalServices();
        }

        private void Start()
        {
            HookExternalServices();
        }

        private void OnDestroy()
        {
            UnhookExternalServices();
        }

        public void SetConfig(ProgressionConfig value)
        {
            config = value;
            CompileConfig();
        }

        private void CompileConfig()
        {
            configErrors.Clear();
            unlockDefinitions.Clear();
            if (config != null && config.unlocks != null)
            {
                for (int i = 0; i < config.unlocks.Count; i++)
                {
                    if (config.unlocks[i] != null) unlockDefinitions.Add(config.unlocks[i]);
                }
            }
            configErrors.AddRange(ProgressionConfigValidator.Validate(config));
            configValid = configErrors.Count == 0;
            if (!configValid)
            {
                levelNumbers = new int[0];
                levelThresholds = new long[0];
                return;
            }
            int count = config.levels.Count;
            levelNumbers = new int[count];
            levelThresholds = new long[count];
            for (int i = 0; i < count; i++)
            {
                levelNumbers[i] = config.levels[i].level;
                levelThresholds[i] = config.levels[i].totalXpRequired;
            }
        }

        public ProgressionSnapshot Snapshot()
        {
            int level = Level;
            return new ProgressionSnapshot
            {
                schemaVersion = state.schemaVersion,
                totalXp = state.totalXp,
                level = level,
                maxLevel = MaxLevel,
                xpIntoLevel = XpIntoCurrentLevel,
                xpForNextLevel = XpForNextLevel,
                nextLevelTotalXp = NextLevelTotalXp,
                atMaxLevel = AtMaxLevel,
                unlockedIds = state.unlockedIds.ToArray()
            };
        }

        public bool IsUnlocked(string id)
        {
            return !string.IsNullOrEmpty(id) && unlocked.Contains(id);
        }

        public UnlockDefinition FindUnlock(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < unlockDefinitions.Count; i++)
            {
                if (string.Equals(unlockDefinitions[i].id, id, StringComparison.Ordinal)) return unlockDefinitions[i];
            }
            return null;
        }

        private int LevelIndexFor(long totalXp)
        {
            if (!configValid || levelThresholds.Length == 0) return -1;
            int index = 0;
            for (int i = 1; i < levelThresholds.Length; i++)
            {
                if (totalXp >= levelThresholds[i]) index = i;
                else break;
            }
            return index;
        }

        private int LevelForTotalXp(long totalXp)
        {
            int index = LevelIndexFor(totalXp);
            return index < 0 ? 1 : levelNumbers[index];
        }

        private long XpIntoLevel(long totalXp)
        {
            int index = LevelIndexFor(totalXp);
            if (index < 0) return 0L;
            long value = totalXp - levelThresholds[index];
            return value < 0L ? 0L : value;
        }

        private long XpForNextLevelFrom(long totalXp)
        {
            int index = LevelIndexFor(totalXp);
            if (index < 0 || index >= levelThresholds.Length - 1) return 0L;
            return levelThresholds[index + 1] - levelThresholds[index];
        }

        private long NextLevelTotalXpFrom(long totalXp)
        {
            int index = LevelIndexFor(totalXp);
            if (index < 0 || index >= levelThresholds.Length - 1) return 0L;
            return levelThresholds[index + 1];
        }

        public ProgressionXpResult AddXp(long amount)
        {
            if (!configValid)
            {
                return ProgressionXpResult.ConfigInvalid;
            }
            if (amount <= 0L)
            {
                return ProgressionXpResult.RejectedNonPositive;
            }
            long previousTotal = state.totalXp;
            if (previousTotal > long.MaxValue - amount)
            {
                return ProgressionXpResult.RejectedOverflow;
            }

            long updatedTotal = previousTotal + amount;
            int previousLevel = LevelForTotalXp(previousTotal);
            state.totalXp = updatedTotal;
            int updatedLevel = LevelForTotalXp(updatedTotal);

            // One LevelChanged event per threshold crossed, in ascending order, exactly once.
            int fromLevel = previousLevel;
            for (int level = previousLevel + 1; level <= updatedLevel; level++)
            {
                EmitLevelChanged(fromLevel, level, updatedTotal);
                fromLevel = level;
            }
            EmitXpChanged(previousTotal, updatedTotal, amount, updatedLevel);

            EvaluateUnlocks();
            return ProgressionXpResult.Applied;
        }

        public ProgressionXpResult AwardLevelCompletion(int stars)
        {
            if (!configValid) return ProgressionXpResult.ConfigInvalid;
            long amount = config.GetStarCompletionXp(stars);
            return AddXp(amount);
        }

        private void EmitLevelChanged(int previousLevel, int level, long totalXp)
        {
            if (LevelChanged != null) LevelChanged(previousLevel, level);
            if (Runtime != null)
            {
                Runtime.Events.Publish(new ProgressionLevelChangedEvent
                {
                    PreviousLevel = previousLevel,
                    Level = level,
                    TotalXp = totalXp
                });
            }
        }

        private void EmitXpChanged(long previousTotal, long totalXp, long delta, int level)
        {
            if (XpChanged != null) XpChanged(previousTotal, totalXp);
            if (Runtime != null)
            {
                Runtime.Events.Publish(new ProgressionXpChangedEvent
                {
                    PreviousTotalXp = previousTotal,
                    TotalXp = totalXp,
                    Delta = delta,
                    Level = level
                });
            }
        }

        // ---- Unlocks -------------------------------------------------------------------------

        public int EvaluateUnlocks()
        {
            return EvaluateUnlocksCore(null, null, null, null);
        }

        public int NotifyMilestone(string milestoneId, string transactionId = null)
        {
            if (string.IsNullOrWhiteSpace(milestoneId)) return 0;
            return EvaluateUnlocksCore(null, null, milestoneId, transactionId);
        }

        public int NotifyPurchaseCompleted(string productId, string transactionId = null)
        {
            if (string.IsNullOrWhiteSpace(productId)) return 0;
            return EvaluateUnlocksCore(productId, transactionId, null, null);
        }

        /// <summary>
        /// Direct unlock entry point for already-known eligibility (tests/tools). Purchase and milestone
        /// unlocks still require their verified notification APIs to satisfy their trigger.
        /// </summary>
        public UnlockResult TryUnlock(string id)
        {
            UnlockDefinition definition = FindUnlock(id);
            if (definition == null) return UnlockResult.NotFound;
            if (unlocked.Contains(definition.id)) return UnlockResult.AlreadyUnlocked;
            if (!configValid) return UnlockResult.ConfigInvalid;
            string callbackTransactionId;
            UnlockResult eligibility = CheckEligibility(definition, null, null, null, null, out callbackTransactionId);
            if (eligibility != UnlockResult.Unlocked) return eligibility;
            return UnlockInternal(definition, callbackTransactionId);
        }

        private int EvaluateUnlocksCore(string purchaseProductId, string purchaseTransactionId, string milestoneId, string milestoneTransactionId)
        {
            if (!configValid || unlockDefinitions.Count == 0) return 0;
            if (isEvaluating)
            {
                pendingEvaluation = true;
                if (!string.IsNullOrWhiteSpace(purchaseProductId))
                {
                    pendingPurchaseProductId = purchaseProductId;
                    pendingPurchaseTransactionId = purchaseTransactionId;
                }
                if (!string.IsNullOrWhiteSpace(milestoneId))
                {
                    pendingMilestoneId = milestoneId;
                    pendingMilestoneTransactionId = milestoneTransactionId;
                }
                return 0;
            }

            isEvaluating = true;
            int totalUnlocked = 0;
            string purchase = purchaseProductId;
            string purchaseTx = purchaseTransactionId;
            string milestone = milestoneId;
            string milestoneTx = milestoneTransactionId;
            int maxPasses = Math.Max(1, unlockDefinitions.Count + 1);
            try
            {
                for (int pass = 0; pass < maxPasses; pass++)
                {
                    pendingEvaluation = false;
                    if (!string.IsNullOrEmpty(pendingPurchaseProductId))
                    {
                        purchase = pendingPurchaseProductId;
                        purchaseTx = pendingPurchaseTransactionId;
                        pendingPurchaseProductId = null;
                        pendingPurchaseTransactionId = null;
                    }
                    if (!string.IsNullOrEmpty(pendingMilestoneId))
                    {
                        milestone = pendingMilestoneId;
                        milestoneTx = pendingMilestoneTransactionId;
                        pendingMilestoneId = null;
                        pendingMilestoneTransactionId = null;
                    }

                    int unlockedThisPass = 0;
                    for (int i = 0; i < unlockDefinitions.Count; i++)
                    {
                        UnlockDefinition definition = unlockDefinitions[i];
                        if (definition == null || unlocked.Contains(definition.id)) continue;
                        string callbackTransactionId;
                        if (CheckEligibility(definition, purchase, purchaseTx, milestone, milestoneTx, out callbackTransactionId) != UnlockResult.Unlocked) continue;
                        if (UnlockInternal(definition, callbackTransactionId) == UnlockResult.Unlocked)
                        {
                            unlockedThisPass++;
                            totalUnlocked++;
                        }
                    }
                    if (!pendingEvaluation && unlockedThisPass == 0) break;
                }
            }
            finally
            {
                isEvaluating = false;
                pendingEvaluation = false;
                pendingPurchaseProductId = null;
                pendingPurchaseTransactionId = null;
                pendingMilestoneId = null;
                pendingMilestoneTransactionId = null;
            }
            return totalUnlocked;
        }

        private UnlockResult CheckEligibility(UnlockDefinition definition, string purchaseProductId, string purchaseTransactionId, string milestoneId, string milestoneTransactionId, out string callbackTransactionId)
        {
            callbackTransactionId = null;
            if (definition == null) return UnlockResult.NotFound;
            if (unlocked.Contains(definition.id)) return UnlockResult.AlreadyUnlocked;
            if (definition.prerequisites != null)
            {
                for (int i = 0; i < definition.prerequisites.Count; i++)
                {
                    string prerequisite = definition.prerequisites[i];
                    if (string.IsNullOrEmpty(prerequisite) || !unlocked.Contains(prerequisite))
                        return UnlockResult.PrerequisitesNotMet;
                }
            }

            switch (definition.type)
            {
                case UnlockType.Level:
                    return Level >= definition.requiredLevel ? UnlockResult.Unlocked : UnlockResult.ConditionNotMet;
                case UnlockType.Milestone:
                    if (!string.IsNullOrWhiteSpace(milestoneId) && string.Equals(milestoneId, definition.milestoneId, StringComparison.Ordinal))
                    {
                        callbackTransactionId = milestoneTransactionId;
                        return UnlockResult.Unlocked;
                    }
                    return UnlockResult.ConditionNotMet;
                case UnlockType.Mission:
                    MissionSystem missions = GetService<MissionSystem>();
                    return missions != null && missions.IsComplete(definition.missionId) ? UnlockResult.Unlocked : UnlockResult.ConditionNotMet;
                case UnlockType.Purchase:
                    if (!string.IsNullOrWhiteSpace(purchaseProductId) && string.Equals(purchaseProductId, definition.productId, StringComparison.Ordinal))
                    {
                        callbackTransactionId = purchaseTransactionId;
                        return UnlockResult.Unlocked;
                    }
                    return UnlockResult.ConditionNotMet;
                case UnlockType.Condition:
                    LevelProgressionSystem levels = GetService<LevelProgressionSystem>();
                    int stars = levels == null ? 0 : levels.TotalStars();
                    if (Level >= definition.requiredLevel && TotalXp >= definition.requiredTotalXp && stars >= definition.requiredStars)
                        return UnlockResult.Unlocked;
                    return UnlockResult.ConditionNotMet;
            }
            return UnlockResult.ConditionNotMet;
        }

        private UnlockResult UnlockInternal(UnlockDefinition definition, string callbackTransactionId)
        {
            if (unlocked.Contains(definition.id)) return UnlockResult.AlreadyUnlocked;
            unlocked.Add(definition.id);
            state.unlockedIds.Add(definition.id);

            string rewardTransactionId = "unlock:" + definition.id;
            bool rewardGrantedBefore = false;
            if (definition.reward != null)
            {
                RewardGrantService grants = GetService<RewardGrantService>();
                if (grants == null)
                {
                    RollbackUnlock(definition.id);
                    LastUnlockError = "RewardGrantService is missing for unlock '" + definition.id + "'.";
                    return UnlockResult.RewardServiceMissing;
                }
                rewardGrantedBefore = grants.IsGranted(rewardTransactionId);
                if (!rewardGrantedBefore)
                {
                    bool granted = false;
                    try
                    {
                        granted = grants.Grant(rewardTransactionId, definition.reward);
                    }
                    catch (Exception exception)
                    {
                        LastUnlockError = exception.Message;
                    }
                    if (!granted)
                    {
                        RollbackUnlock(definition.id);
                        if (string.IsNullOrEmpty(LastUnlockError))
                            LastUnlockError = "Reward grant failed for unlock '" + definition.id + "'.";
                        return UnlockResult.RewardFailed;
                    }
                }
            }

            if (definition.reward == null || rewardGrantedBefore)
            {
                try
                {
                    SaveIfPresent();
                }
                catch (Exception exception)
                {
                    RollbackUnlock(definition.id);
                    LastUnlockError = "Saving unlock '" + definition.id + "' failed: " + exception.Message;
                    return UnlockResult.SaveFailed;
                }
            }

            LastUnlockError = string.Empty;
            if (Unlocked != null) Unlocked(definition.id);
            if (Runtime != null)
            {
                Runtime.Events.Publish(new ProgressionUnlockedEvent
                {
                    Id = definition.id,
                    Type = definition.type,
                    TransactionId = callbackTransactionId
                });
            }
            return UnlockResult.Unlocked;
        }

        private void RollbackUnlock(string id)
        {
            unlocked.Remove(id);
            state.unlockedIds.Remove(id);
        }

        private void SaveIfPresent()
        {
            SaveSystem save = GetService<SaveSystem>();
            if (save != null) save.Save();
        }

        private void HookExternalServices()
        {
            if (Runtime == null) return;
            MissionSystem missions = Runtime.Get<MissionSystem>();
            if (missions != null && !ReferenceEquals(missions, hookedMissions))
            {
                if (hookedMissions != null)
                {
                    hookedMissions.Progressed -= HandleMissionProgressed;
                    hookedMissions.Claimed -= HandleMissionClaimed;
                }
                hookedMissions = missions;
                missions.Progressed += HandleMissionProgressed;
                missions.Claimed += HandleMissionClaimed;
            }
            IapStoreService store = Runtime.Get<IapStoreService>();
            if (store != null && !ReferenceEquals(store, hookedStore))
            {
                if (hookedStore != null) hookedStore.PurchaseCompleted -= HandlePurchaseCompleted;
                hookedStore = store;
                store.PurchaseCompleted += HandlePurchaseCompleted;
            }
        }

        private void UnhookExternalServices()
        {
            if (hookedMissions != null)
            {
                hookedMissions.Progressed -= HandleMissionProgressed;
                hookedMissions.Claimed -= HandleMissionClaimed;
                hookedMissions = null;
            }
            if (hookedStore != null)
            {
                hookedStore.PurchaseCompleted -= HandlePurchaseCompleted;
                hookedStore = null;
            }
        }

        private void HandleMissionProgressed(MissionDefinition definition, MissionProgress progress)
        {
            EvaluateUnlocks();
        }

        private void HandleMissionClaimed(MissionDefinition definition)
        {
            EvaluateUnlocks();
        }

        private void HandlePurchaseCompleted(IapProductDefinition product, bool success)
        {
            if (success && product != null) NotifyPurchaseCompleted(product.productId, "iap:" + product.productId);
        }

        // ---- Persistence ---------------------------------------------------------------------

        private ProgressionStateDto CopyState()
        {
            return new ProgressionStateDto
            {
                schemaVersion = state.schemaVersion,
                totalXp = state.totalXp,
                unlockedIds = new List<string>(state.unlockedIds)
            };
        }

        [Serializable]
        private sealed class LegacyXpStateDto { public long totalXp; }

        /// <summary>Converts a legacy 'xp' save chunk into a valid schema-1 progression chunk.</summary>
        public static bool TryMigrateLegacyXpJson(string legacyJson, out string migratedJson, out string error)
        {
            migratedJson = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(legacyJson)) { error = "Legacy XP chunk is empty."; return false; }
            LegacyXpStateDto legacy;
            try { legacy = JsonUtility.FromJson<LegacyXpStateDto>(legacyJson); }
            catch (Exception exception) { error = "Legacy XP chunk is not valid JSON: " + exception.Message; return false; }
            if (legacy == null) { error = "Legacy XP chunk is empty."; return false; }
            if (legacy.totalXp < 0L) { error = "Legacy XP total cannot be negative."; return false; }
            ProgressionStateDto migrated = new ProgressionStateDto
            {
                schemaVersion = CurrentSchemaVersion,
                totalXp = legacy.totalXp,
                unlockedIds = new List<string>()
            };
            string validationError;
            ProgressionStateDto check;
            if (!TryParseState(JsonUtility.ToJson(migrated), out check, out validationError))
            {
                error = validationError;
                return false;
            }
            migratedJson = JsonUtility.ToJson(migrated);
            return true;
        }

        public string CaptureJson()
        {
            return JsonUtility.ToJson(CopyState());
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            ProgressionStateDto parsed;
            return TryParseState(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            string error;
            if (!TryRestoreJson(json, out error))
            {
                LastRestoreError = error;
                Debug.LogWarning("[GameKit] Progression restore rejected: " + error);
            }
        }

        public bool TryRestoreJson(string json, out string error)
        {
            ProgressionStateDto parsed;
            if (!TryParseState(json, out parsed, out error))
            {
                LastRestoreError = error ?? string.Empty;
                return false;
            }
            state = parsed;
            unlocked.Clear();
            for (int i = 0; i < state.unlockedIds.Count; i++) unlocked.Add(state.unlockedIds[i]);
            LastRestoreError = string.Empty;
            if (Restored != null) Restored();
            if (Runtime != null)
            {
                Runtime.Events.Publish(new ProgressionRestoredEvent
                {
                    TotalXp = state.totalXp,
                    Level = LevelForTotalXp(state.totalXp)
                });
            }
            return true;
        }

        private static bool TryParseState(string json, out ProgressionStateDto parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Progression save is empty.";
                return false;
            }
            try
            {
                parsed = JsonUtility.FromJson<ProgressionStateDto>(json);
            }
            catch (Exception exception)
            {
                parsed = null;
                error = "Progression save is not valid JSON: " + exception.Message;
                return false;
            }
            if (parsed == null)
            {
                error = "Progression save is empty.";
                return false;
            }
            if (parsed.schemaVersion != CurrentSchemaVersion)
            {
                error = "Progression save schema version " + parsed.schemaVersion + " is not supported (expected " + CurrentSchemaVersion + ").";
                parsed = null;
                return false;
            }
            if (parsed.totalXp < 0L)
            {
                error = "Progression save has negative total XP.";
                parsed = null;
                return false;
            }
            if (parsed.unlockedIds == null)
            {
                error = "Progression save is missing unlockedIds.";
                parsed = null;
                return false;
            }
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.unlockedIds.Count; i++)
            {
                string id = parsed.unlockedIds[i];
                if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, id.Trim(), StringComparison.Ordinal))
                {
                    error = "Progression save contains an invalid unlock id.";
                    parsed = null;
                    return false;
                }
                if (!unique.Add(id))
                {
                    error = "Progression save contains duplicate unlock id '" + id + "'.";
                    parsed = null;
                    return false;
                }
            }
            return true;
        }
    }
}
