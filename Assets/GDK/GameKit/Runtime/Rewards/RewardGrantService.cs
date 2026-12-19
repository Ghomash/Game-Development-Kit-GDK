using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public sealed class RewardGrantState { public List<string> transactions = new List<string>(); }

    public sealed class RewardGrantService : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        private readonly HashSet<string> grantedTransactions = new HashSet<string>();
        public string SaveKey { get { return "reward_grants"; } }
        public event Action<string, Reward> Granted;
        internal static Action<string> TestFailDuringGrant;

        public bool IsGranted(string transactionId)
        {
            return !string.IsNullOrEmpty(transactionId) && grantedTransactions.Contains(transactionId);
        }

        public bool Grant(string transactionId, Reward reward)
        {
            if (reward == null || string.IsNullOrEmpty(transactionId) || reward.amount <= 0) return false;
            if (grantedTransactions.Contains(transactionId)) return false;

            CurrencySystem currency = GetService<CurrencySystem>();
            InventorySystem inventory = GetService<InventorySystem>();
            XpSystem xp = GetService<XpSystem>();
            EnergySystem energy = GetService<EnergySystem>();
            if (!CanApply(reward, currency, inventory, xp, energy)) return false;

            string currencySnapshot = SnapshotFor(reward, RewardType.Currency, currency);
            string inventorySnapshot = SnapshotFor(reward, RewardType.Item, inventory);
            string xpSnapshot = SnapshotFor(reward, RewardType.Xp, xp);
            string energySnapshot = SnapshotFor(reward, RewardType.Energy, energy);

            try
            {
                if (!Apply(reward, currency, inventory, xp, energy)) return false;
                if (TestFailDuringGrant != null) TestFailDuringGrant(transactionId);
                grantedTransactions.Add(transactionId);
                SaveIfPresent();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] Reward grant failed for " + transactionId + ": " + exception.Message);
                RestoreSnapshot(currency, currencySnapshot);
                RestoreSnapshot(inventory, inventorySnapshot);
                RestoreSnapshot(xp, xpSnapshot);
                RestoreSnapshot(energy, energySnapshot);
                grantedTransactions.Remove(transactionId);
                return false;
            }

            if (Granted != null) Granted(transactionId, reward);
            return true;
        }

        public int Grant(string transactionId, IList<Reward> rewards)
        {
            if (string.IsNullOrEmpty(transactionId) || rewards == null) return 0;
            CurrencySystem currency = GetService<CurrencySystem>();
            InventorySystem inventory = GetService<InventorySystem>();
            XpSystem xp = GetService<XpSystem>();
            EnergySystem energy = GetService<EnergySystem>();

            List<int> pendingIndices = new List<int>();
            for (int i = 0; i < rewards.Count; i++)
            {
                Reward reward = rewards[i];
                if (reward == null || reward.amount <= 0) continue;
                string key = transactionId + ":" + i;
                if (grantedTransactions.Contains(key)) continue;
                if (!CanApply(reward, currency, inventory, xp, energy)) return 0;
                pendingIndices.Add(i);
            }
            if (pendingIndices.Count == 0) return 0;

            string currencySnapshot = currency == null ? null : currency.CaptureJson();
            string inventorySnapshot = inventory == null ? null : inventory.CaptureJson();
            string xpSnapshot = xp == null ? null : xp.CaptureJson();
            string energySnapshot = energy == null ? null : energy.CaptureJson();
            List<string> addedKeys = new List<string>();

            try
            {
                for (int p = 0; p < pendingIndices.Count; p++)
                {
                    int index = pendingIndices[p];
                    if (!Apply(rewards[index], currency, inventory, xp, energy)) throw new InvalidOperationException("Reward could not be applied.");
                    string key = transactionId + ":" + index;
                    grantedTransactions.Add(key);
                    addedKeys.Add(key);
                }
                if (TestFailDuringGrant != null) TestFailDuringGrant(transactionId);
                SaveIfPresent();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] Reward batch failed for " + transactionId + ": " + exception.Message);
                if (currency != null) currency.RestoreJson(currencySnapshot);
                if (inventory != null) inventory.RestoreJson(inventorySnapshot);
                if (xp != null) xp.RestoreJson(xpSnapshot);
                if (energy != null) energy.RestoreJson(energySnapshot);
                for (int i = 0; i < addedKeys.Count; i++) grantedTransactions.Remove(addedKeys[i]);
                return 0;
            }

            if (Granted != null)
            {
                for (int p = 0; p < pendingIndices.Count; p++)
                {
                    int index = pendingIndices[p];
                    Granted(transactionId + ":" + index, rewards[index]);
                }
            }
            return pendingIndices.Count;
        }

        private static string SnapshotFor(Reward reward, RewardType type, GameKitServiceBehaviour service)
        {
            return reward.type == type && service != null ? Capture(service) : null;
        }

        private static string Capture(GameKitServiceBehaviour service)
        {
            IGameKitSaveParticipant participant = service as IGameKitSaveParticipant;
            return participant == null ? null : participant.CaptureJson();
        }

        private static void RestoreSnapshot(GameKitServiceBehaviour service, string json)
        {
            if (service == null || json == null) return;
            IGameKitSaveParticipant participant = service as IGameKitSaveParticipant;
            if (participant != null) participant.RestoreJson(json);
        }

        private static bool CanApply(Reward reward, CurrencySystem currency, InventorySystem inventory, XpSystem xp, EnergySystem energy)
        {
            if (reward == null || reward.amount <= 0) return false;
            switch (reward.type)
            {
                case RewardType.Currency: return currency != null && !string.IsNullOrEmpty(reward.id);
                case RewardType.Item: return inventory != null && reward.amount <= int.MaxValue && inventory.CanAdd(reward.id, (int)reward.amount);
                case RewardType.Xp: return xp != null;
                case RewardType.Energy: return energy != null;
            }
            return false;
        }

        private static bool Apply(Reward reward, CurrencySystem currency, InventorySystem inventory, XpSystem xp, EnergySystem energy)
        {
            switch (reward.type)
            {
                case RewardType.Currency:
                    if (currency == null) return false;
                    currency.Add(reward.id, reward.amount);
                    return true;
                case RewardType.Item:
                    if (inventory == null || reward.amount > int.MaxValue) return false;
                    if (!inventory.TryAdd(reward.id, (int)reward.amount)) return false;
                    return true;
                case RewardType.Xp:
                    if (xp == null) return false;
                    xp.AddXp((int)reward.amount);
                    return true;
                case RewardType.Energy:
                    if (energy == null) return false;
                    energy.Add((int)reward.amount);
                    return true;
            }
            return false;
        }

        private void SaveIfPresent()
        {
            SaveSystem save = GetService<SaveSystem>();
            if (save != null) save.Save();
        }

        public string CaptureJson() { return JsonUtility.ToJson(new RewardGrantState { transactions = new List<string>(grantedTransactions) }); }
        public void RestoreJson(string json)
        {
            RewardGrantState state = JsonUtility.FromJson<RewardGrantState>(json);
            if (state == null || state.transactions == null) return;
            grantedTransactions.Clear();
            for (int i = 0; i < state.transactions.Count; i++) if (!string.IsNullOrEmpty(state.transactions[i])) grantedTransactions.Add(state.transactions[i]);
        }
    }
}
