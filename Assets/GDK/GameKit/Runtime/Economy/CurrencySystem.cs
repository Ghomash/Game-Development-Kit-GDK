using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Currency Definition")]
    public class CurrencyDefinition : ScriptableObject
    {
        public string id;
        public string displayNameKey;
        public Sprite icon;
        public long maxAmount = long.MaxValue;
    }

    [Serializable]
    public class CurrencyAmount
    {
        public string id;
        public long amount;
    }

    [Serializable]
    public class CurrencyState
    {
        public List<CurrencyAmount> balances = new List<CurrencyAmount>();
    }

    public sealed class CurrencySystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "currency";
        [SerializeField] private List<CurrencyAmount> startingBalances = new List<CurrencyAmount>();
        private readonly Dictionary<string, long> balances = new Dictionary<string, long>();
        public string SaveKey { get { return Key; } }
        public event Action<string, long, long> Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            if (balances.Count == 0)
            {
                for (int i = 0; i < startingBalances.Count; i++)
                    balances[startingBalances[i].id] = Math.Max(0, startingBalances[i].amount);
            }
        }

        public long Get(string id)
        {
            long amount;
            return !string.IsNullOrEmpty(id) && balances.TryGetValue(id, out amount) ? amount : 0L;
        }

        public void Set(string id, long amount)
        {
            if (string.IsNullOrEmpty(id)) return;
            long old = Get(id);
            balances[id] = Math.Max(0L, amount);
            Notify(id, old, balances[id]);
        }

        public void Add(string id, long amount)
        {
            if (amount < 0) { Spend(id, -amount); return; }
            Set(id, Get(id) + amount);
        }

        public bool CanSpend(string id, long amount) { return amount >= 0 && Get(id) >= amount; }

        public bool Spend(string id, long amount)
        {
            if (!CanSpend(id, amount)) return false;
            Set(id, Get(id) - amount);
            return true;
        }

        public CurrencyState GetState()
        {
            CurrencyState state = new CurrencyState();
            foreach (KeyValuePair<string, long> pair in balances)
                state.balances.Add(new CurrencyAmount { id = pair.Key, amount = pair.Value });
            return state;
        }

        public string CaptureJson() { return JsonUtility.ToJson(GetState()); }

        public void RestoreJson(string json)
        {
            CurrencyState state = JsonUtility.FromJson<CurrencyState>(json);
            if (state == null || state.balances == null) return;
            balances.Clear();
            for (int i = 0; i < state.balances.Count; i++) balances[state.balances[i].id] = Math.Max(0, state.balances[i].amount);
        }

        private void Notify(string id, long oldValue, long newValue)
        {
            if (oldValue == newValue) return;
            if (Changed != null) Changed(id, oldValue, newValue);
            GameKitEvents.RaiseCurrencyChanged(id, oldValue, newValue);
        }
    }
}
