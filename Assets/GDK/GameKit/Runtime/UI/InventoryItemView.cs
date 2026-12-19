using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class InventoryItemView : MonoBehaviour
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text amountLabel;
        private InventorySystem inventory;

        private void OnEnable()
        {
            inventory = GameKitRuntime.Service<InventorySystem>();
            if (inventory != null) inventory.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable() { if (inventory != null) inventory.Changed -= OnChanged; }
        private void OnChanged(string id, int oldValue, int newValue) { if (item != null && item.id == id) Refresh(); }
        public void Refresh()
        {
            if (item == null) return;
            if (icon != null) icon.sprite = item.icon;
            LocalizationManager localization = GameKitRuntime.Service<LocalizationManager>();
            if (titleLabel != null) titleLabel.text = localization == null ? item.displayNameKey : localization.Get(item.displayNameKey, item.displayNameKey);
            if (amountLabel != null && inventory != null) amountLabel.text = inventory.Get(item.id).ToString();
        }
    }
}
