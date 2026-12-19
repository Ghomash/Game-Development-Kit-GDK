using UnityEngine;
using UnityEngine.InputSystem;

namespace Ghomash.GameKit
{
    /// <summary>Input System back/cancel navigator. Does not use the legacy Input Manager.</summary>
    public sealed class UIInputNavigator : MonoBehaviour
    {
        [SerializeField] private InputActionReference backAction;
        [SerializeField] private bool enableDefaultBindings = true;
        private InputAction runtimeAction;

        private void OnEnable()
        {
            if (backAction != null && backAction.action != null)
            {
                backAction.action.performed += HandlePerformed;
                backAction.action.Enable();
                return;
            }
            if (!enableDefaultBindings) return;
            runtimeAction = new InputAction("UI_Back", InputActionType.Button);
            runtimeAction.AddBinding("<Keyboard>/escape");
            runtimeAction.AddBinding("<Keyboard>/backspace");
            runtimeAction.AddBinding("<Gamepad>/buttonEast");
            runtimeAction.performed += HandlePerformed;
            runtimeAction.Enable();
        }

        private void OnDisable()
        {
            if (backAction != null && backAction.action != null) backAction.action.performed -= HandlePerformed;
            if (runtimeAction != null)
            {
                runtimeAction.performed -= HandlePerformed;
                runtimeAction.Disable();
                runtimeAction.Dispose();
                runtimeAction = null;
            }
        }

        private void HandlePerformed(InputAction.CallbackContext context)
        {
            if (!isActiveAndEnabled) return;
            UIFlowManager flow = GameKitRuntime.Service<UIFlowManager>();
            if (flow == null) flow = FindObjectOfType<UIFlowManager>();
            if (flow != null) flow.TryBack();
        }
    }
}
