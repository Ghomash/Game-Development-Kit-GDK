using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class XpState { public int level = 1; public long totalXp; public int levelXp; }

    /// <summary>
    /// Backwards-compatible facade over ProgressionSystem. XP thresholds and rewards live in the
    /// authored ProgressionConfig; XpSystem no longer owns a separate saved state chunk.
    /// </summary>
    public sealed class XpSystem : GameKitServiceBehaviour
    {
        /// <summary>Legacy chunk key, retained only for source compatibility and v1 save migration.</summary>
        public const string Key = "xp";

        private ProgressionSystem progression;

        public string SaveKey { get { return Key; } }
        public ProgressionSystem Progression { get { return ResolveProgression(); } }
        public bool IsConfigured { get { ProgressionSystem p = ResolveProgression(); return p != null && p.IsConfigValid; } }
        public int Level { get { ProgressionSystem p = ResolveProgression(); return p == null ? 1 : p.Level; } }
        public long TotalXp { get { ProgressionSystem p = ResolveProgression(); return p == null ? 0L : p.TotalXp; } }
        public int LevelXp
        {
            get
            {
                ProgressionSystem p = ResolveProgression();
                return p == null ? 0 : ClampToInt(p.XpIntoCurrentLevel);
            }
        }
        public int XpForNextLevel
        {
            get
            {
                ProgressionSystem p = ResolveProgression();
                return p == null ? 0 : ClampToInt(p.XpForNextLevel);
            }
        }

        public event Action<int> LevelUp;
        public event Action<XpState> Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            ProgressionSystem p = ResolveProgression();
            if (p != null)
            {
                p.LevelChanged += HandleLevelChanged;
                p.XpChanged += HandleXpChanged;
                p.Restored += HandleRestored;
            }
        }

        private void OnDestroy()
        {
            if (progression == null) return;
            progression.LevelChanged -= HandleLevelChanged;
            progression.XpChanged -= HandleXpChanged;
            progression.Restored -= HandleRestored;
        }

        private ProgressionSystem ResolveProgression()
        {
            if (progression != null) return progression;
            if (Runtime == null) return null;
            ProgressionSystem found = Runtime.Get<ProgressionSystem>();
            if (found == null)
            {
                found = gameObject.AddComponent<ProgressionSystem>();
                Runtime.InitializeService(found);
            }
            else if (!found.IsInitialized)
            {
                Runtime.InitializeService(found);
            }
            progression = found;
            return progression;
        }

        private void HandleLevelChanged(int previousLevel, int newLevel)
        {
            if (LevelUp != null) LevelUp(newLevel);
        }

        private void HandleXpChanged(long previousTotal, long total)
        {
            NotifyChanged();
        }

        private void HandleRestored()
        {
            NotifyChanged();
        }

        private void NotifyChanged()
        {
            if (Changed != null) Changed(new XpState { level = Level, totalXp = TotalXp, levelXp = LevelXp });
        }

        public void AddXp(int amount)
        {
            AddXp((long)amount);
        }

        public void AddXp(long amount)
        {
            ProgressionSystem p = ResolveProgression();
            if (p != null) p.AddXp(amount);
        }

        /// <summary>Adds XP and returns the precise result (including overflow/config rejection).</summary>
        public ProgressionXpResult TryAddXp(long amount)
        {
            ProgressionSystem p = ResolveProgression();
            if (p == null) return ProgressionXpResult.ConfigInvalid;
            return p.AddXp(amount);
        }

        /// <summary>True when the configured progression can accept this XP delta without rejection.</summary>
        public bool CanAcceptXp(long amount)
        {
            if (amount <= 0L) return false;
            ProgressionSystem p = ResolveProgression();
            if (p == null) return false;
            return p.IsConfigValid && p.TotalXp <= long.MaxValue - amount;
        }

        public string CaptureJson()
        {
            ProgressionSystem p = ResolveProgression();
            return p == null ? JsonUtility.ToJson(new ProgressionStateDto()) : p.CaptureJson();
        }

        public void RestoreJson(string json)
        {
            ProgressionSystem p = ResolveProgression();
            if (p == null) return;
            p.RestoreJson(json);
        }

        private static int ClampToInt(long value)
        {
            if (value <= 0L) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            return (int)value;
        }
    }
}
