using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public sealed class ProgressView : MonoBehaviour
    {
        [SerializeField] private XpSystem xp;
        [SerializeField] private Slider slider;
        [SerializeField] private TMP_Text levelLabel;

        private void OnEnable() { if (xp == null) xp = GameKitRuntime.Service<XpSystem>(); if (xp != null) xp.Changed += Refresh; Refresh(xp == null ? null : new XpState()); }
        private void OnDisable() { if (xp != null) xp.Changed -= Refresh; }
        private void Refresh(XpState value) { if (xp == null) return; if (slider != null) slider.value = xp.XpForNextLevel == 0 ? 0f : (float)xp.LevelXp / xp.XpForNextLevel; if (levelLabel != null) levelLabel.text = xp.Level.ToString(); }
    }
}
