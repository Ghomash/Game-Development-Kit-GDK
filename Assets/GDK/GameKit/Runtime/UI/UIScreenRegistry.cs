using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/UI Screen Registry")]
    public sealed class UIScreenRegistry : ScriptableObject
    {
        public List<UIScreenDefinition> screens = new List<UIScreenDefinition>();

        public UIScreenDefinition Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || screens == null) return null;
            for (int i = 0; i < screens.Count; i++)
                if (screens[i] != null && string.Equals(screens[i].id, id, StringComparison.Ordinal)) return screens[i];
            return null;
        }
    }
}
