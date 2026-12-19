using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Daily Streak Definition")]
    public sealed class DailyStreakDefinition : ScriptableObject
    {
        public List<Reward> rewards = new List<Reward>();
        public bool loopAfterLastDay = true;
    }

    [Serializable]
    public class DailyStreakState { public int day; public string lastClaimDate; }

    public sealed class DailyStreakSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "daily_streak";
        [SerializeField] private DailyStreakDefinition definition;
        private DailyStreakState state = new DailyStreakState();
        private IGameClock clock = new SystemGameClock();
        public string SaveKey { get { return Key; } }
        public int CurrentDay { get { return state.day; } }
        public IGameClock Clock { get { return clock; } }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }
        public bool CanClaim { get { return definition != null && state.lastClaimDate != GameClockFormat.DayKey(clock.UtcNowTicks); } }

        public bool Claim()
        {
            if (!CanClaim || definition.rewards.Count == 0) return false;
            int index = Mathf.Clamp(state.day, 0, definition.rewards.Count - 1);
            string claimDate = GameClockFormat.DayKey(clock.UtcNowTicks);
            Grant("daily_streak:" + claimDate + ":" + index, definition.rewards[index]);
            state.lastClaimDate = claimDate;
            state.day++;
            if (state.day >= definition.rewards.Count && definition.loopAfterLastDay) state.day = 0;
            return true;
        }

        private void Grant(string transactionId, Reward reward)
        {
            if (reward == null) return;
            RewardGrantService grantService = GetService<RewardGrantService>();
            if (grantService != null) { grantService.Grant(transactionId, reward); return; }
            if (reward.type == RewardType.Currency) { CurrencySystem c = GetService<CurrencySystem>(); if (c != null) c.Add(reward.id, reward.amount); }
            else if (reward.type == RewardType.Item) { InventorySystem i = GetService<InventorySystem>(); if (i != null) i.Add(reward.id, (int)reward.amount); }
            else if (reward.type == RewardType.Xp) { XpSystem x = GetService<XpSystem>(); if (x != null) x.AddXp((int)reward.amount); }
            else { EnergySystem e = GetService<EnergySystem>(); if (e != null) e.Add((int)reward.amount); }
        }

        public string CaptureJson() { return JsonUtility.ToJson(state); }
        public void RestoreJson(string json) { DailyStreakState restored = JsonUtility.FromJson<DailyStreakState>(json); if (restored != null) state = restored; }
    }
}
