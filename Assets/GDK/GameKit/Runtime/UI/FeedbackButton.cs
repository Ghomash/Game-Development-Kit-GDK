using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    [RequireComponent(typeof(Button))]
    public sealed class FeedbackButton : MonoBehaviour
    {
        [SerializeField] private string clickCueId = "ui_button_click";
        [SerializeField] private string disabledCueId = "ui_error";
        private Button button;
        private FeedbackManager feedback;

        private void Awake() { button = GetComponent<Button>(); }
        private void OnEnable() { feedback = GameKitRuntime.Service<FeedbackManager>(); if (button != null) button.onClick.AddListener(PlayClick); }
        private void OnDisable() { if (button != null) button.onClick.RemoveListener(PlayClick); }
        private void PlayClick() { if (feedback == null) feedback = GameKitRuntime.Service<FeedbackManager>(); if (feedback != null) feedback.Play(clickCueId, transform.position, transform); }
        public void PlayError() { if (feedback != null) feedback.Play(disabledCueId, transform.position, transform); }
    }
}
