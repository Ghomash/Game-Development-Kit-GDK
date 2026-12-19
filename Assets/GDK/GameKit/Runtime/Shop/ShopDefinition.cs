using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Shop Definition")]
    public class ShopDefinition : ScriptableObject
    {
        public string id;
        public List<ShopOffer> offers = new List<ShopOffer>();
    }
}
