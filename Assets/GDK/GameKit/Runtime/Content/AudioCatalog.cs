using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Audio Catalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        public List<AudioCue> cues = new List<AudioCue>();
        public AudioCue Find(string id)
        {
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].id == id) return cues[i];
            return null;
        }

        public List<AudioCue> FindByTag(string tag)
        {
            List<AudioCue> result = new List<AudioCue>();
            if (string.IsNullOrEmpty(tag)) return result;
            for (int i = 0; i < cues.Count; i++)
            {
                AudioCue cue = cues[i];
                if (cue == null || cue.tags == null || !cue.tags.Contains(tag)) continue;
                result.Add(cue);
            }
            return result;
        }
    }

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
