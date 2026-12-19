using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Income Definition")]
    public class IncomeDefinition : ScriptableObject
    {
        public string dailyCurrencyId = "coin";
        public long dailyAmount = 100;
        public string weeklyCurrencyId = "coin";
        public long weeklyAmount = 500;
    }

    [Serializable]
    public class IncomeState { public string lastDailyDate; public string lastWeeklyKey; }

    public sealed class IncomeSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "income";
        [SerializeField] private IncomeDefinition definition;
        private IncomeState state = new IncomeState();
        private IGameClock clock = new SystemGameClock();
        public string SaveKey { get { return Key; } }
        public IGameClock Clock { get { return clock; } }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }
        public bool CanClaimDaily { get { return definition != null && state.lastDailyDate != GameClockFormat.DayKey(clock.UtcNowTicks); } }
        public bool CanClaimWeekly { get { return definition != null && state.lastWeeklyKey != GameClockFormat.IsoWeekKey(clock.UtcNowTicks); } }

        public bool ClaimDaily()
        {
            CurrencySystem currency = GetService<CurrencySystem>();
            if (!CanClaimDaily || currency == null) return false;
            long now = clock.UtcNowTicks;
            currency.Add(definition.dailyCurrencyId, definition.dailyAmount);
            state.lastDailyDate = GameClockFormat.DayKey(now);
            return true;
        }

        public bool ClaimWeekly()
        {
            CurrencySystem currency = GetService<CurrencySystem>();
            if (!CanClaimWeekly || currency == null) return false;
            long now = clock.UtcNowTicks;
            currency.Add(definition.weeklyCurrencyId, definition.weeklyAmount);
            state.lastWeeklyKey = GameClockFormat.IsoWeekKey(now);
            return true;
        }

        public string CaptureJson() { return JsonUtility.ToJson(state); }
        public void RestoreJson(string json) { IncomeState restored = JsonUtility.FromJson<IncomeState>(json); if (restored != null) state = restored; }
    }
}
