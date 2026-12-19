using DG.Tweening;
using DG.Tweening.Core;
using DG.Tweening.Plugins.Options;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class GameKitInteractiveButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private string feedbackCueId = "ui_button_click";
        [SerializeField] private Color hoverColor = new Color(1f, 0.92f, 0.65f, 1f);
        [SerializeField] private float hoverScale = 1.04f;
        private Button button;
        private Graphic graphic;
        private Color baseColor;
        private Vector3 baseScale;

        private void Awake()
        {
            button = GetComponent<Button>();
            graphic = GetComponent<Graphic>();
            baseColor = graphic == null ? Color.white : graphic.color;
            baseScale = transform.localScale;
        }

        private void OnEnable() { if (button != null) button.onClick.AddListener(HandleClick); }
        private void OnDisable() { if (button != null) button.onClick.RemoveListener(HandleClick); }
        public void OnPointerEnter(PointerEventData eventData) { Animate(hoverScale, hoverColor); }
        public void OnPointerExit(PointerEventData eventData) { Animate(1f, baseColor); }

        private void HandleClick()
        {
            transform.DOKill();
            transform.DOPunchScale(Vector3.one * 0.08f, 0.18f, 5, 0.7f);
            FeedbackManager feedback = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<FeedbackManager>() : null;
            if (feedback != null && !string.IsNullOrEmpty(feedbackCueId)) feedback.Play(feedbackCueId, transform.position, transform);
        }

        private void Animate(float scale, Color color)
        {
            transform.DOKill();
            transform.DOScale(baseScale * scale, 0.12f).SetUpdate(true);
            if (graphic != null) DOColor(graphic,color, 0.12f).SetUpdate(true);

            TweenerCore<Color, Color, ColorOptions> DOColor( Graphic target, Color endValue, float duration)
            {
                TweenerCore<Color, Color, ColorOptions> t = DOTween.To(() => target.color, x => target.color = x, endValue, duration);
                t.SetTarget(target);
                return t;
            }
        }
    }

    internal static class GameKitUIRuntimeFactory
    {
        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }

        public static Button Button(Transform parent, string name, Color color)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(GameKitInteractiveButton));
            root.transform.SetParent(parent, false);
            Image image = root.GetComponent<Image>();
            image.color = color;
            LayoutElement layout = root.AddComponent<LayoutElement>();
            layout.minHeight = 56f;
            layout.preferredHeight = 64f;
            TextMeshProUGUI text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(root.transform, false);
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 22f;
            text.color = Color.white;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12f, 4f);
            rect.offsetMax = new Vector2(-12f, -4f);
            return root.GetComponent<Button>();
        }

        public static string Localize(string key, string fallback)
        {
            LocalizationManager localization = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<LocalizationManager>() : null;
            return localization == null ? (string.IsNullOrEmpty(fallback) ? key : fallback) : localization.Get(key, fallback);
        }

        public static TextMeshProUGUI Label(Button button) { return button.GetComponentInChildren<TextMeshProUGUI>(); }
    }

    public sealed class GameKitCurrencyHudTemplate : MonoBehaviour
    {
        [SerializeField] private List<string> currencyIds = new List<string>();
        [SerializeField] private Color chipColor = new Color(0.12f, 0.16f, 0.24f, 0.96f);
        private readonly Dictionary<string, TextMeshProUGUI> labels = new Dictionary<string, TextMeshProUGUI>();
        private CurrencySystem currency;
        private bool built;
        public event Action<string> CurrencyClicked;

        private void OnEnable() { Resolve(); Refresh(); }
        private void OnDisable() { if (currency != null) currency.Changed -= OnChanged; }
        private void Resolve()
        {
            currency = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<CurrencySystem>() : null;
            if (currency != null) currency.Changed += OnChanged;
        }
        private void Update() { if (!built) { Resolve(); Refresh(); } }
        private void Refresh()
        {
            if (currency == null) return;
            if (!built)
            {
                if (currencyIds.Count == 0) currencyIds.AddRange(currency.GetState().balances.ConvertAll(x => x.id));
                GameKitUIRuntimeFactory.Clear(transform);
                for (int i = 0; i < currencyIds.Count; i++)
                {
                    string id = currencyIds[i];
                    Button button = GameKitUIRuntimeFactory.Button(transform, "Currency_" + id, chipColor);
                    GameKitUIRuntimeFactory.Label(button).text = id + "  " + currency.Get(id);
                    string captured = id;
                    button.onClick.AddListener(delegate { if (CurrencyClicked != null) CurrencyClicked(captured); });
                    labels[id] = GameKitUIRuntimeFactory.Label(button);
                }
                built = true;
            }
            foreach (KeyValuePair<string, TextMeshProUGUI> pair in labels) pair.Value.text = pair.Key + "  " + currency.Get(pair.Key);
        }
        private void OnChanged(string id, long oldValue, long newValue) { Refresh(); }
    }

    public sealed class GameKitInventoryTemplate : UIScreen
    {
        [SerializeField] private Transform content;
        [SerializeField] private TextMeshProUGUI detailLabel;
        [SerializeField] private Color cardColor = new Color(0.16f, 0.2f, 0.3f, 0.98f);
        private InventorySystem inventory;
        private LocalizationManager localization;

        protected override void Awake()
        {
            base.Awake();
            inventory = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<InventorySystem>() : null;
            localization = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<LocalizationManager>() : null;
            if (inventory != null) inventory.Changed += OnChanged;
            Build();
        }
        private void OnDestroy() { if (inventory != null) inventory.Changed -= OnChanged; }
        private void OnChanged(string id, int oldValue, int newValue) { Build(); }
        private void Build()
        {
            if (content == null) content = transform;
            if (inventory == null) return;
            GameKitUIRuntimeFactory.Clear(content);
            List<string> ids = inventory.GetItemIds();
            for (int i = 0; i < ids.Count; i++)
            {
                ItemDefinition item = inventory.FindDefinition(ids[i]);
                string title = item == null ? ids[i] : GameKitUIRuntimeFactory.Localize(item.displayNameKey, ids[i]);
                Button card = GameKitUIRuntimeFactory.Button(content, "Item_" + ids[i], cardColor);
                GameKitUIRuntimeFactory.Label(card).text = title + "  ×" + inventory.Get(ids[i]);
                string captured = ids[i];
                card.onClick.AddListener(delegate { Select(captured); });
            }
            if (detailLabel != null && ids.Count == 0) detailLabel.text = GameKitUIRuntimeFactory.Localize("inventory.empty", "Inventory is empty");
        }
        private void Select(string id)
        {
            ItemDefinition item = inventory.FindDefinition(id);
            if (detailLabel == null) return;
            string title = item == null ? id : GameKitUIRuntimeFactory.Localize(item.displayNameKey, id);
            string description = item == null ? string.Empty : GameKitUIRuntimeFactory.Localize(item.descriptionKey, string.Empty);
            detailLabel.text = title + "\n" + description + "\n" + inventory.Get(id);
        }
    }

    public sealed class GameKitShopTemplate : UIScreen
    {
        [SerializeField] private ShopDefinition shopDefinition;
        [SerializeField] private Transform content;
        [SerializeField] private TextMeshProUGUI statusLabel;
        [SerializeField] private Color cardColor = new Color(0.12f, 0.28f, 0.22f, 0.98f);
        private ShopSystem shop;
        protected override void Awake()
        {
            base.Awake();
            shop = GameKitRuntime.HasInstance ? GameKitRuntime.Instance.Get<ShopSystem>() : null;
            if (shop != null) { shop.TransactionCompleted += OnCompleted; shop.TransactionFailed += OnFailed; }
            Build();
        }
        private void OnDestroy() { if (shop != null) { shop.TransactionCompleted -= OnCompleted; shop.TransactionFailed -= OnFailed; } }
        private void Build()
        {
            if (content == null) content = transform;
            if (shop == null || shopDefinition == null) return;
            GameKitUIRuntimeFactory.Clear(content);
            for (int i = 0; i < shopDefinition.offers.Count; i++)
            {
                ShopOffer offer = shopDefinition.offers[i];
                if (offer == null) continue;
                Button card = GameKitUIRuntimeFactory.Button(content, "Offer_" + offer.id, cardColor);
                GameKitUIRuntimeFactory.Label(card).text = GameKitUIRuntimeFactory.Localize(offer.titleKey, offer.id) + "  •  " + offer.price + " " + offer.currencyId;
                ShopOffer captured = offer;
                ShopFailureReason reason;
                card.interactable = shop.CanBuy(offer, out reason);
                card.onClick.AddListener(delegate { shop.Buy(captured); });
            }
        }
        private void OnCompleted(ShopTransactionResult result) { if (statusLabel != null) statusLabel.text = "Purchased: " + result.offer.id; Build(); }
        private void OnFailed(ShopTransactionResult result) { if (statusLabel != null) statusLabel.text = "Unavailable: " + result.Message; }
    }

    public sealed class GameKitRewardPopupTemplate : UIScreen
    {
        [SerializeField] private TextMeshProUGUI messageLabel;
        [SerializeField] private Button continueButton;
        public void Show(string message)
        {
            if (messageLabel != null) messageLabel.text = message;
            Open();
        }
        protected override void Awake()
        {
            base.Awake();
            if (continueButton != null) continueButton.onClick.AddListener(Close);
        }
    }
}
