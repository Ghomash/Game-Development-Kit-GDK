using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public enum UIThemeColorToken { Primary, Secondary, Success, Error, Background }

    public sealed class UIThemeElement : MonoBehaviour
    {
        [SerializeField] private UIThemeColorToken colorToken = UIThemeColorToken.Primary;
        [SerializeField] private Graphic graphic;
        [SerializeField] private TMP_Text text;
        [SerializeField] private bool applyFont = true;
        private UIThemeSystem themeSystem;

        private void Awake()
        {
            if (graphic == null) graphic = GetComponent<Graphic>();
            if (text == null) text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            themeSystem = GameKitRuntime.Service<UIThemeSystem>();
            if (themeSystem != null) themeSystem.Changed += Apply;
            Apply(themeSystem == null ? null : themeSystem.Current);
        }

        private void OnDisable()
        {
            if (themeSystem != null) themeSystem.Changed -= Apply;
        }

        public void Apply(UITheme theme)
        {
            if (theme == null) return;
            if (graphic != null) graphic.color = GetColor(theme);
            if (text != null && applyFont && theme.defaultFont != null) text.font = theme.defaultFont;
        }

        private Color GetColor(UITheme theme)
        {
            switch (colorToken)
            {
                case UIThemeColorToken.Secondary: return theme.secondary;
                case UIThemeColorToken.Success: return theme.success;
                case UIThemeColorToken.Error: return theme.error;
                case UIThemeColorToken.Background: return theme.background;
                default: return theme.primary;
            }
        }
    }
}
