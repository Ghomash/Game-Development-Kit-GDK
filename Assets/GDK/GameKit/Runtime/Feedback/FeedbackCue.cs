using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum HapticType { None, Light, Medium, Heavy }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feedback Cue")]
    public sealed class FeedbackCue : ScriptableObject
    {
        public string id;
        public FeedbackType type = FeedbackType.Custom;
        public AudioCue sound;
        public GameObject effectPrefab;
        public float effectLifetime = 2f;
        public bool cameraShake;
        public float shakeDuration = 0.15f;
        public float shakeStrength = 0.15f;
        public int shakeVibrato = 12;
        public HapticType haptic = HapticType.None;
        public bool animateTarget = true;
        public float targetScale = 1.08f;
        public float targetAnimationDuration = 0.12f;
        public FeelPreset feelPreset;
        public bool useVfxService = true;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feedback Library")]
    public sealed class FeedbackLibrary : ScriptableObject
    {
        public List<FeedbackCue> cues = new List<FeedbackCue>();
        public FeedbackCue Find(string id)
        {
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].id == id) return cues[i];
            return null;
        }
        public FeedbackCue Find(FeedbackType type)
        {
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].type == type) return cues[i];
            return null;
        }
    }
}
