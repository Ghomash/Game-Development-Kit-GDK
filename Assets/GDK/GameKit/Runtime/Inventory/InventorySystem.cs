using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class ItemAmount { public string itemId; public int amount; }
    [Serializable]
    public class InventoryState { public List<ItemAmount> items = new List<ItemAmount>(); }

    public sealed class InventorySystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "inventory";
        [SerializeField] private List<ItemAmount> startingItems = new List<ItemAmount>();
        [SerializeField] private List<ItemDefinition> itemDefinitions = new List<ItemDefinition>();
        private readonly Dictionary<string, int> items = new Dictionary<string, int>();
        public string SaveKey { get { return Key; } }
        public event Action<string, int, int> Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            if (items.Count == 0)
                for (int i = 0; i < startingItems.Count; i++) items[startingItems[i].itemId] = Mathf.Max(0, startingItems[i].amount);
        }

        public int Get(string itemId) { int value; return itemId != null && items.TryGetValue(itemId, out value) ? value : 0; }
        public bool Has(string itemId, int amount = 1) { return amount >= 0 && Get(itemId) >= amount; }
        public ItemDefinition FindDefinition(string itemId)
        {
            for (int i = 0; i < itemDefinitions.Count; i++) if (itemDefinitions[i] != null && itemDefinitions[i].id == itemId) return itemDefinitions[i];
            return null;
        }

        public bool CanAdd(string itemId, int amount = 1)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return false;
            ItemDefinition definition = FindDefinition(itemId);
            return definition == null || definition.maxStack <= 0 || Get(itemId) <= definition.maxStack - amount;
        }

        public bool TryAdd(string itemId, int amount = 1)
        {
            if (!CanAdd(itemId, amount)) return false;
            Add(itemId, amount);
            return true;
        }

        public List<string> GetItemIds()
        {
            return new List<string>(items.Keys);
        }

        public void Add(string itemId, int amount = 1)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return;
            Set(itemId, Get(itemId) + amount);
        }

        public bool Remove(string itemId, int amount = 1)
        {
            if (!Has(itemId, amount)) return false;
            Set(itemId, Get(itemId) - amount);
            return true;
        }

        public void Set(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            int old = Get(itemId);
            items[itemId] = Mathf.Max(0, amount);
            if (old != items[itemId])
            {
                if (Changed != null) Changed(itemId, old, items[itemId]);
                GameKitEvents.RaiseInventoryChanged(itemId, old, items[itemId]);
            }
        }

        public InventoryState GetState()
        {
            InventoryState state = new InventoryState();
            foreach (KeyValuePair<string, int> pair in items) state.items.Add(new ItemAmount { itemId = pair.Key, amount = pair.Value });
            return state;
        }

        public string CaptureJson() { return JsonUtility.ToJson(GetState()); }
        public void RestoreJson(string json)
        {
            InventoryState state = JsonUtility.FromJson<InventoryState>(json);
            if (state == null || state.items == null) return;
            items.Clear();
            for (int i = 0; i < state.items.Count; i++) items[state.items[i].itemId] = Mathf.Max(0, state.items[i].amount);
        }
    }
}
