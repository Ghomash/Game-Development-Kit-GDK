using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class ShopOffer
    {
        public string id;
        public string titleKey;
        public string itemId;
        public int itemAmount = 1;
        public string currencyId = "coin";
        public long price = 100;
        public bool oneTime;
        public int maxPurchases;
        public Sprite icon;
    }

    public enum ShopFailureReason { None, InvalidOffer, AlreadyPurchased, PurchaseLimitReached, MissingCurrency, InventoryFull, DuplicateRequest, GrantFailed, SaveFailed }

    public struct ShopTransactionResult
    {
        public ShopOffer offer;
        public bool success;
        public ShopFailureReason failureReason;
        public string Message { get { return success ? "success" : failureReason.ToString(); } }
    }

    [Serializable]
    public class ShopPurchaseCount { public string offerId; public int count; }

    [Serializable]
    public class ShopState
    {
        public List<string> purchasedOneTimeOffers = new List<string>();
        public List<ShopPurchaseCount> purchaseCounts = new List<ShopPurchaseCount>();
        public List<string> processedRequests = new List<string>();
    }

    public sealed class ShopSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "shop";
        private const int MaxRememberedRequests = 64;
        [SerializeField] private List<ShopDefinition> shops = new List<ShopDefinition>();
        public string SaveKey { get { return Key; } }
        private readonly HashSet<string> purchasedOneTimeOffers = new HashSet<string>();
        private readonly Dictionary<string, int> purchaseCounts = new Dictionary<string, int>();
        private readonly List<string> processedRequests = new List<string>();
        private readonly HashSet<string> processedRequestSet = new HashSet<string>();
        internal static Action<string> TestFailDuringItemGrant;
        public event Action<ShopOffer> Purchased;
        public event Action<ShopTransactionResult> TransactionCompleted;
        public event Action<ShopTransactionResult> TransactionFailed;

        public bool CanBuy(ShopOffer offer, out ShopFailureReason reason)
        {
            reason = ShopFailureReason.None;
            if (offer == null || string.IsNullOrEmpty(offer.id) || string.IsNullOrEmpty(offer.itemId)
                || string.IsNullOrEmpty(offer.currencyId) || offer.itemAmount <= 0 || offer.price < 0)
            {
                reason = ShopFailureReason.InvalidOffer;
                return false;
            }
            if (offer.oneTime && purchasedOneTimeOffers.Contains(offer.id)) { reason = ShopFailureReason.AlreadyPurchased; return false; }
            int purchaseCount = GetPurchaseCount(offer.id);
            if (offer.maxPurchases > 0 && purchaseCount >= offer.maxPurchases) { reason = ShopFailureReason.PurchaseLimitReached; return false; }
            CurrencySystem currency = GetService<CurrencySystem>();
            InventorySystem inventory = GetService<InventorySystem>();
            if (currency == null || !currency.CanSpend(offer.currencyId, offer.price)) { reason = ShopFailureReason.MissingCurrency; return false; }
            if (inventory == null || !inventory.CanAdd(offer.itemId, offer.itemAmount)) { reason = ShopFailureReason.InventoryFull; return false; }
            return true;
        }

        public bool Buy(ShopOffer offer)
        {
            ShopTransactionResult result;
            return TryBuy(offer, out result);
        }

        public bool Buy(ShopOffer offer, string requestId)
        {
            ShopTransactionResult result;
            return TryBuy(offer, requestId, out result);
        }

        public bool TryBuy(ShopOffer offer, out ShopTransactionResult result)
        {
            return TryBuy(offer, null, out result);
        }

        public bool TryBuy(ShopOffer offer, string requestId, out ShopTransactionResult result)
        {
            string normalizedRequest = string.IsNullOrWhiteSpace(requestId) ? null : requestId.Trim();
            if (normalizedRequest != null && processedRequestSet.Contains(normalizedRequest))
            {
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.DuplicateRequest };
                NotifyFailed(result);
                return false;
            }

            ShopFailureReason reason;
            if (!CanBuy(offer, out reason))
            {
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = reason };
                NotifyFailed(result);
                return false;
            }

            CurrencySystem currency = GetService<CurrencySystem>();
            InventorySystem inventory = GetService<InventorySystem>();
            string currencySnapshot = currency.CaptureJson();
            string inventorySnapshot = inventory.CaptureJson();
            string shopSnapshot = CaptureJson();

            if (!inventory.TryAdd(offer.itemId, offer.itemAmount))
            {
                RestoreSnapshots(currency, inventory, currencySnapshot, inventorySnapshot, shopSnapshot);
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.InventoryFull };
                NotifyFailed(result);
                return false;
            }

            try
            {
                if (TestFailDuringItemGrant != null) TestFailDuringItemGrant(offer.id);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] Shop item grant failed for " + offer.id + ": " + exception.Message);
                RestoreSnapshots(currency, inventory, currencySnapshot, inventorySnapshot, shopSnapshot);
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.GrantFailed };
                NotifyFailed(result);
                return false;
            }

            if (!currency.Spend(offer.currencyId, offer.price))
            {
                RestoreSnapshots(currency, inventory, currencySnapshot, inventorySnapshot, shopSnapshot);
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.MissingCurrency };
                NotifyFailed(result);
                return false;
            }

            try
            {
                if (offer.oneTime) purchasedOneTimeOffers.Add(offer.id);
                purchaseCounts[offer.id] = GetPurchaseCount(offer.id) + 1;
                if (normalizedRequest != null) RememberRequest(normalizedRequest);
                SaveSystem save = GetService<SaveSystem>();
                if (save != null) save.Save();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] Shop save failed for " + offer.id + ": " + exception.Message);
                RestoreSnapshots(currency, inventory, currencySnapshot, inventorySnapshot, shopSnapshot);
                result = new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.SaveFailed };
                NotifyFailed(result);
                return false;
            }

            result = new ShopTransactionResult { offer = offer, success = true, failureReason = ShopFailureReason.None };
            if (Purchased != null) Purchased(offer);
            if (TransactionCompleted != null) TransactionCompleted(result);
            if (GameKitRuntime.HasInstance) GameKitRuntime.Instance.Events.Publish(result);
            return true;
        }

        private void NotifyFailed(ShopTransactionResult result)
        {
            if (TransactionFailed != null) TransactionFailed(result);
        }

        private void RestoreSnapshots(CurrencySystem currency, InventorySystem inventory, string currencySnapshot, string inventorySnapshot, string shopSnapshot)
        {
            currency.RestoreJson(currencySnapshot);
            inventory.RestoreJson(inventorySnapshot);
            RestoreJson(shopSnapshot);
        }

        private void RememberRequest(string requestId)
        {
            if (!processedRequestSet.Add(requestId)) return;
            processedRequests.Add(requestId);
            while (processedRequests.Count > MaxRememberedRequests)
            {
                processedRequestSet.Remove(processedRequests[0]);
                processedRequests.RemoveAt(0);
            }
        }

        public int GetPurchaseCount(string offerId)
        {
            int count;
            return !string.IsNullOrEmpty(offerId) && purchaseCounts.TryGetValue(offerId, out count) ? count : 0;
        }

        public ShopDefinition FindShop(string id)
        {
            for (int i = 0; i < shops.Count; i++) if (shops[i] != null && shops[i].id == id) return shops[i];
            return null;
        }

        public string CaptureJson()
        {
            ShopState state = new ShopState();
            state.purchasedOneTimeOffers.AddRange(purchasedOneTimeOffers);
            foreach (KeyValuePair<string, int> pair in purchaseCounts) state.purchaseCounts.Add(new ShopPurchaseCount { offerId = pair.Key, count = pair.Value });
            state.processedRequests.AddRange(processedRequests);
            return JsonUtility.ToJson(state);
        }

        public void RestoreJson(string json)
        {
            ShopState state = JsonUtility.FromJson<ShopState>(json);
            if (state == null) return;
            purchasedOneTimeOffers.Clear();
            if (state.purchasedOneTimeOffers != null) for (int i = 0; i < state.purchasedOneTimeOffers.Count; i++) purchasedOneTimeOffers.Add(state.purchasedOneTimeOffers[i]);
            purchaseCounts.Clear();
            if (state.purchaseCounts != null) for (int i = 0; i < state.purchaseCounts.Count; i++) if (state.purchaseCounts[i] != null) purchaseCounts[state.purchaseCounts[i].offerId] = Mathf.Max(0, state.purchaseCounts[i].count);
            processedRequests.Clear();
            processedRequestSet.Clear();
            if (state.processedRequests != null)
                for (int i = 0; i < state.processedRequests.Count; i++)
                    if (!string.IsNullOrEmpty(state.processedRequests[i]) && processedRequestSet.Add(state.processedRequests[i])) processedRequests.Add(state.processedRequests[i]);
        }
    }
}
