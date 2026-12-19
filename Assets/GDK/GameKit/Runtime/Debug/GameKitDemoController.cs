using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class GameKitDemoController : MonoBehaviour
    {
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button addCurrencyButton;
        [SerializeField] private Button addItemButton;
        [SerializeField] private Button buyItemButton;
        [SerializeField] private Button addXpButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button feedbackButton;
        [SerializeField] private Button inventoryTabButton;
        [SerializeField] private Button shopTabButton;
        [SerializeField] private Button rewardButton;
        [SerializeField] private Button clearLogButton;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private GameObject rewardPanel;
        [SerializeField] private TMP_Text eventLogLabel;
        [SerializeField] private string currencyId = "coin";
        [SerializeField] private string itemId = "demo_item";
        [SerializeField] private string shopId = "demo_shop";
        [SerializeField] private string offerId = "demo_offer";

        private void OnEnable()
        {
            AddListener(addCurrencyButton, AddCurrency);
            AddListener(addItemButton, AddItem);
            AddListener(buyItemButton, BuyItem);
            AddListener(addXpButton, AddXp);
            AddListener(saveButton, Save);
            AddListener(loadButton, Load);
            AddListener(feedbackButton, Feedback);
            AddListener(inventoryTabButton, ShowInventory);
            AddListener(shopTabButton, ShowShop);
            AddListener(rewardButton, ShowReward);
            AddListener(clearLogButton, ClearLog);
            Refresh();
        }

        private void OnDisable()
        {
            RemoveListener(addCurrencyButton, AddCurrency);
            RemoveListener(addItemButton, AddItem);
            RemoveListener(buyItemButton, BuyItem);
            RemoveListener(addXpButton, AddXp);
            RemoveListener(saveButton, Save);
            RemoveListener(loadButton, Load);
            RemoveListener(feedbackButton, Feedback);
            RemoveListener(inventoryTabButton, ShowInventory);
            RemoveListener(shopTabButton, ShowShop);
            RemoveListener(rewardButton, ShowReward);
            RemoveListener(clearLogButton, ClearLog);
        }

        private void AddCurrency() { CurrencySystem currency = GameKitRuntime.Service<CurrencySystem>(); if (currency != null) currency.Add(currencyId, 100); SetStatus("Currency added"); Refresh(); }
        private void AddItem() { InventorySystem inventory = GameKitRuntime.Service<InventorySystem>(); if (inventory != null) inventory.Add(itemId, 1); SetStatus("Item added"); Refresh(); }
        private void BuyItem()
        {
            ShopSystem shop = GameKitRuntime.Service<ShopSystem>();
            ShopDefinition definition = shop == null ? null : shop.FindShop(shopId);
            ShopOffer offer = null;
            if (definition != null) for (int i = 0; i < definition.offers.Count; i++) if (definition.offers[i] != null && definition.offers[i].id == offerId) offer = definition.offers[i];
            ShopTransactionResult result = new ShopTransactionResult();
            bool purchased = shop != null && shop.TryBuy(offer, out result);
            SetStatus(purchased ? "Purchase completed" : "Purchase failed: " + (shop == null ? "Shop unavailable" : result.Message));
            FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>();
            if (feedback != null) feedback.Play(purchased ? "success" : "ui_error", transform.position, transform);
            Refresh();
        }
        private void AddXp() { XpSystem xp = GameKitRuntime.Service<XpSystem>(); if (xp != null) xp.AddXp(25); SetStatus("XP added"); Refresh(); }
        private void Save() { SaveSystem save = GameKitRuntime.Service<SaveSystem>(); if (save != null) { save.Save(); SetStatus("Saved slot " + save.ActiveSlot); } }
        private void Load() { SaveSystem save = GameKitRuntime.Service<SaveSystem>(); if (save != null) SetStatus(save.Load() ? "Loaded slot " + save.ActiveSlot : "No save found"); Refresh(); }
        private void Feedback() { FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>(); if (feedback != null) feedback.Play(FeedbackType.Success, transform.position); SetStatus("Feedback played"); }

        private void Refresh()
        {
            if (statusLabel == null) return;
            CurrencySystem currency = GameKitRuntime.Service<CurrencySystem>();
            InventorySystem inventory = GameKitRuntime.Service<InventorySystem>();
            XpSystem xp = GameKitRuntime.Service<XpSystem>();
            statusLabel.text = "Coin: " + (currency == null ? 0 : currency.Get(currencyId)) + "\nItem: " + (inventory == null ? 0 : inventory.Get(itemId)) + "\nLevel: " + (xp == null ? 1 : xp.Level);
        }

        private void ShowInventory() { SetPanel(inventoryPanel); SetStatus("Inventory template opened"); }
        private void ShowShop() { SetPanel(shopPanel); SetStatus("Shop template opened"); }
        private void ShowReward()
        {
            SetPanel(rewardPanel);
            GameKitRewardPopupTemplate popup = rewardPanel == null ? null : rewardPanel.GetComponent<GameKitRewardPopupTemplate>();
            if (popup != null) popup.Show("Reward received\n+100 coins and +25 XP");
            SetStatus("Reward popup opened");
        }
        private void ClearLog() { if (eventLogLabel != null) eventLogLabel.text = "Event log cleared"; }
        private void SetPanel(GameObject target)
        {
            if (inventoryPanel != null) inventoryPanel.SetActive(target == inventoryPanel);
            if (shopPanel != null) shopPanel.SetActive(target == shopPanel);
            if (rewardPanel != null) rewardPanel.SetActive(target == rewardPanel);
        }
        private void SetStatus(string message)
        {
            if (statusLabel != null) statusLabel.text = message + "\n\n" + statusLabel.text;
            if (eventLogLabel != null) eventLogLabel.text = message + "\n" + eventLogLabel.text;
        }
        private static void AddListener(Button button, UnityEngine.Events.UnityAction action) { if (button != null) button.onClick.AddListener(action); }
        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action) { if (button != null) button.onClick.RemoveListener(action); }
    }
}
