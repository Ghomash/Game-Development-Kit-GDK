using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    /// <summary>One clickable cell of the Gem Rush board.</summary>
    [RequireComponent(typeof(Image))]
    public sealed class GemRushSlot : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Image gem;

        private GemRushGame game;
        private int index;

        public Image Gem { get { return gem; } set { gem = value; } }
        public int Index { get { return index; } }

        public void Bind(GemRushGame owner, int slotIndex)
        {
            game = owner;
            index = slotIndex;
        }

        public void ShowGem(Sprite sprite, bool visible)
        {
            if (gem == null) return;
            gem.sprite = sprite;
            gem.enabled = visible;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (game != null) game.Hit(index);
        }
    }
}
