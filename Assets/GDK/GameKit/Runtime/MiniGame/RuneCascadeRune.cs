using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    /// <summary>
    /// One tile of the Rune Cascade board. Forwards pointer taps to <see cref="RuneCascadeGame"/>
    /// and plays DOTween pop, drop and spawn motion.
    /// </summary>
    public sealed class RuneCascadeRune : MonoBehaviour, IPointerClickHandler
    {
        private static readonly Color[] TileTints =
        {
            new Color(0.60f, 0.40f, 0.92f, 1f),
            new Color(0.92f, 0.36f, 0.34f, 1f),
            new Color(0.96f, 0.72f, 0.25f, 1f),
            new Color(0.38f, 0.80f, 0.40f, 1f),
            new Color(0.28f, 0.62f, 0.96f, 1f),
            new Color(0.72f, 0.62f, 0.95f, 1f)
        };

        [SerializeField] private Image tileImage;
        [SerializeField] private Image runeImage;

        private RuneCascadeGame game;
        private int column;
        private int row;
        private Vector2 homePosition;
        private int type = -1;
        private Sprite runeSprite;

        public int Column { get { return column; } }
        public int Row { get { return row; } }
        public int Type { get { return type; } }
        public Sprite RuneSprite { get { return runeSprite; } }
        public Image TileImage { get { return tileImage; } }
        public Image RuneImage { get { return runeImage; } }
        public Vector2 HomePosition { get { return homePosition; } }

        public void Bind(RuneCascadeGame owner, int col, int r)
        {
            game = owner;
            column = col;
            row = r;
            RectTransform rect = (RectTransform)transform;
            homePosition = rect.anchoredPosition;
        }

        /// <summary>Applies the rune type and updates tile tint plus rune sprite.</summary>
        public void ApplyType(int value, Sprite sprite)
        {
            type = value;
            runeSprite = sprite;
            if (tileImage != null)
            {
                if (value >= 0)
                {
                    Color tint = TileTints[value % TileTints.Length];
                    tileImage.color = Color.Lerp(tint, new Color(0.10f, 0.12f, 0.22f, 1f), 0.42f);
                }
                else
                {
                    tileImage.color = Color.white;
                }
            }
            if (runeImage != null)
            {
                runeImage.sprite = sprite;
                runeImage.color = Color.white;
                runeImage.enabled = sprite != null;
            }
        }

        /// <summary>Kills tweens and restores rest pose, scale and opacity for this cell.</summary>
        public void SetIdle()
        {
            transform.DOKill();
            RectTransform rect = (RectTransform)transform;
            rect.anchoredPosition = homePosition;
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
            if (runeImage != null)
            {
                Color color = runeImage.color;
                color.a = 1f;
                runeImage.color = color;
                runeImage.enabled = runeSprite != null;
            }
            if (tileImage != null)
            {
                Color color = tileImage.color;
                color.a = 1f;
                tileImage.color = color;
            }
        }

        /// <summary>Bouncy scale-in used when a round starts or the board is reshuffled.</summary>
        public void PlayAppear(float delay)
        {
            SetIdle();
            transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, -16f);
            transform.DOScale(Vector3.one, 0.26f).SetEase(Ease.OutBack).SetDelay(delay);
            transform.DORotate(Vector3.zero, 0.22f).SetEase(Ease.OutQuad).SetDelay(delay);
        }

        /// <summary>Drops the rune in from above its home cell by the given number of rows.</summary>
        public void PlayDrop(float rows, float pitch, float duration, float delay = 0f)
        {
            transform.DOKill();
            RectTransform rect = (RectTransform)transform;
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(0.82f, 0.82f, 1f);
            rect.anchoredPosition = homePosition + new Vector2(0f, Mathf.Max(0f, rows) * pitch);
            DOTween.To(delegate { return rect.anchoredPosition; }, delegate(Vector2 value) { rect.anchoredPosition = value; },
                homePosition, duration).SetEase(Ease.OutQuad).SetDelay(delay);
            transform.DOScale(Vector3.one, Mathf.Max(0.12f, duration * 0.85f)).SetEase(Ease.OutBack).SetDelay(delay);
        }

        /// <summary>Pop motion: quick swell, then shrink and spin out.</summary>
        public void PlayPop(float duration, float angle)
        {
            transform.DOKill();
            float half = Mathf.Max(0.03f, duration * 0.35f);
            Sequence sequence = DOTween.Sequence();
            sequence.Append(transform.DOScale(1.16f, half).SetEase(Ease.OutQuad));
            sequence.Join(transform.DORotate(new Vector3(0f, 0f, angle * 0.4f), half, RotateMode.Fast));
            sequence.Append(transform.DOScale(0.05f, Mathf.Max(0.04f, duration - half)).SetEase(Ease.InBack));
            sequence.Join(transform.DORotate(new Vector3(0f, 0f, angle), Mathf.Max(0.04f, duration - half), RotateMode.Fast));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (game != null) game.TryPop(column, row);
        }
    }
}
