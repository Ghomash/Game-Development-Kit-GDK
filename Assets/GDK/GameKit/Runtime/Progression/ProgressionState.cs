using System;
using System.Collections.Generic;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Persistent progression DTO. Contains only primitives and a list of stable unlock ids.
    /// No scene objects, delegates or transient references may be added here.
    /// The level is intentionally not stored: it is derived from authored thresholds and totalXp.
    /// </summary>
    [Serializable]
    public sealed class ProgressionStateDto
    {
        public int schemaVersion = ProgressionSystem.CurrentSchemaVersion;
        public long totalXp;
        public List<string> unlockedIds = new List<string>();
    }

    public sealed class ProgressionSnapshot
    {
        public int schemaVersion;
        public long totalXp;
        public int level;
        public int maxLevel;
        public long xpIntoLevel;
        public long xpForNextLevel;
        public long nextLevelTotalXp;
        public bool atMaxLevel;
        public string[] unlockedIds = new string[0];
    }

    public enum ProgressionXpResult
    {
        Applied,
        RejectedNonPositive,
        RejectedOverflow,
        ConfigInvalid
    }

    public enum UnlockResult
    {
        Unlocked,
        AlreadyUnlocked,
        NotFound,
        ConfigInvalid,
        PrerequisitesNotMet,
        ConditionNotMet,
        RewardServiceMissing,
        RewardFailed,
        SaveFailed
    }

    public struct ProgressionXpChangedEvent
    {
        public long PreviousTotalXp;
        public long TotalXp;
        public long Delta;
        public int Level;
    }

    public struct ProgressionLevelChangedEvent
    {
        public int PreviousLevel;
        public int Level;
        public long TotalXp;
    }

    public struct ProgressionUnlockedEvent
    {
        public string Id;
        public UnlockType Type;
        public string TransactionId;
    }

    public struct ProgressionRestoredEvent
    {
        public long TotalXp;
        public int Level;
    }
}
