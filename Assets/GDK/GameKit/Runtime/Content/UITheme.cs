using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/UI Theme")]
    public sealed class UITheme : ScriptableObject
    {
        public Color primary = Color.white;
        public Color secondary = Color.gray;
        public Color success = Color.green;
        public Color error = Color.red;
        public Color background = Color.black;
        public TMPro.TMP_FontAsset defaultFont;
        public Sprite panelSprite;
        public Sprite buttonSprite;
        public Sprite cardSprite;
        public float spacing = 8f;
        public float cornerRadius = 8f;
        public float animationDuration = 0.18f;
        public bool supportSafeArea = true;
        public bool supportRTL = true;
    }
}
