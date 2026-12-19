using UnityEngine;

namespace Ghomash.GameKit
{
    public enum FeedbackType { Click, Success, Error, Hit, Collect, Open, LevelUp, Custom, Failure, Reward, Warning, Damage }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feedback Profile")]
    public class FeedbackProfile : ScriptableObject
    {
        public FeedbackType type;
        public AudioCue sound;
        public GameObject effectPrefab;
        public float effectLifetime = 2f;
        public bool vibrate;
        public float shakeDuration = 0.15f;
        public float shakeStrength = 0.15f;
        public int shakeVibrato = 12;
    }
}
