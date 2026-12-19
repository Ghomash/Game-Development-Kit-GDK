using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        public string id;
        public string displayNameKey;
        public string descriptionKey;
        public string category;
        public Sprite icon;
        public int maxStack = 999;
        public int rarity;
    }
}
