using UnityEngine;
using System;

namespace Ghomash.GameKit
{
    public sealed class UIThemeSystem : GameKitServiceBehaviour
    {
        [SerializeField] private UITheme theme;
        public UITheme Current { get { return theme; } }
        public event Action<UITheme> Changed;
        public void SetTheme(UITheme value) { theme = value; if (Changed != null) Changed(theme); }
    }
}
