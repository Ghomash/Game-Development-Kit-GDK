using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class FeedbackRelay : MonoBehaviour
    {
        [SerializeField] private string cueId;
        [SerializeField] private Transform target;
        public void Play() { FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>(); if (feedback != null) feedback.Play(cueId, transform.position, target == null ? transform : target); }
        public void PlayAt(Vector3 position) { FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>(); if (feedback != null) feedback.Play(cueId, position, target); }
    }
}
