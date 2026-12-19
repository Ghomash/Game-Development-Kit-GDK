using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    public enum MemoryMatchCardState { Hidden, Revealed, Matched }

    /// <summary>One clickable card of the Gem Memory board.</summary>
    public sealed class MemoryMatchCard : MonoBehaviour, IPointerClickHandler
    {
        private static readonly Color FaceColor = Color.white;
        private static readonly Color MatchedColor = new Color(0.84f, 1f, 0.86f, 1f);

        [SerializeField] private Image backImage;
        [SerializeField] private Image backEmblem;
        [SerializeField] private Image frontImage;
        [SerializeField] private Image faceImage;

        private MemoryMatchGame game;
        private int index;

        public int Index { get { return index; } }
        public MemoryMatchCardState State { get; private set; }
        public Sprite FaceSprite { get; private set; }
        public Image BackImage { get { return backImage; } }
        public Image BackEmblem { get { return backEmblem; } }
        public Image FrontImage { get { return frontImage; } }
        public Image FaceImage { get { return faceImage; } }

        public void Bind(MemoryMatchGame owner, int cardIndex)
        {
            game = owner;
            index = cardIndex;
        }

        public void SetFace(Sprite sprite)
        {
            FaceSprite = sprite;
            if (faceImage != null) faceImage.sprite = sprite;
        }

        public void ApplyState(MemoryMatchCardState state, bool animate)
        {
            State = state;
            bool faceVisible = state != MemoryMatchCardState.Hidden;
            if (backImage != null) backImage.enabled = !faceVisible;
            if (backEmblem != null) backEmblem.enabled = !faceVisible;
            if (frontImage != null)
            {
                frontImage.enabled = faceVisible;
                frontImage.color = state == MemoryMatchCardState.Matched ? MatchedColor : FaceColor;
            }
            if (faceImage != null) faceImage.enabled = faceVisible;

            if (animate)
            {
                transform.DOKill();
                transform.localScale = Vector3.one;
                transform.DOScaleX(0.12f, 0.07f).SetEase(Ease.InQuad).OnComplete(delegate
                {
                    transform.DOScaleX(1f, 0.14f).SetEase(Ease.OutBack);
                });
            }
        }

        public void ResetVisual()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (game != null) game.SelectCard(index);
        }
    }
}
