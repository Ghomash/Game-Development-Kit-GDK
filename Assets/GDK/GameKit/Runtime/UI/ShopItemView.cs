using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class ShopItemView : MonoBehaviour
    {
        [SerializeField] private ShopOffer offer;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text priceLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button buyButton;
        private ShopSystem shop;

        private void OnEnable()
        {
            shop = GameKitRuntime.Service<ShopSystem>();
            if (buyButton != null) buyButton.onClick.AddListener(Buy);
            if (shop != null)
            {
                shop.TransactionCompleted += OnTransaction;
                shop.TransactionFailed += OnTransaction;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (buyButton != null) buyButton.onClick.RemoveListener(Buy);
            if (shop != null)
            {
                shop.TransactionCompleted -= OnTransaction;
                shop.TransactionFailed -= OnTransaction;
            }
        }
        private void Buy() { if (shop != null && shop.Buy(offer)) Refresh(); }
        private void OnTransaction(ShopTransactionResult result) { if (result.offer == offer) Refresh(); }
        public void Refresh()
        {
            if (offer == null) return;
            LocalizationManager localization = GameKitRuntime.Service<LocalizationManager>();
            if (titleLabel != null) titleLabel.text = localization == null ? offer.titleKey : localization.Get(offer.titleKey, offer.titleKey);
            if (priceLabel != null) priceLabel.text = offer.price.ToString();
            ShopFailureReason reason = ShopFailureReason.None;
            bool canBuy = shop != null && shop.CanBuy(offer, out reason);
            if (buyButton != null) buyButton.interactable = canBuy;
            if (statusLabel != null) statusLabel.text = canBuy ? string.Empty : reason.ToString();
        }
    }
}
