using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class CurrencyView : MonoBehaviour
    {
        [SerializeField] private string currencyId;
        [SerializeField] private TMP_Text amountLabel;
        [SerializeField] private Image icon;
        [SerializeField] private CurrencyDefinition definition;
        private CurrencySystem currency;

        private void OnEnable()
        {
            currency = GameKitRuntime.Service<CurrencySystem>();
            if (currency != null) currency.Changed += OnChanged;
            Refresh();
        }

        private void OnDisable() { if (currency != null) currency.Changed -= OnChanged; }
        private void OnChanged(string id, long oldValue, long newValue) { if (id == currencyId) Refresh(); }
        public void Refresh() { if (currency != null && amountLabel != null) amountLabel.text = currency.Get(currencyId).ToString(); if (definition != null && icon != null) icon.sprite = definition.icon; }
    }
}
