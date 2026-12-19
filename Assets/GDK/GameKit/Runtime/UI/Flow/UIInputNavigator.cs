using UnityEngine;
using UnityEngine.InputSystem;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Input System back/cancel navigator. Uses only Unity Input System actions and never polls legacy Input.
    /// Back lookup comes from the runtime service (or an explicit Bind) with no global scene scan.
    /// </summary>
    public sealed class UIInputNavigator : MonoBehaviour
    {
        [SerializeField] private InputActionReference backAction;
        [SerializeField] private bool enableDefaultBindings = true;
        private InputAction runtimeAction;
        private UIFlowManager boundFlow;
        private bool enabledReferenceAction;
        private bool subscribedReference;
        private bool bindingInitialized;

        public bool HasBackActionBinding { get { return runtimeAction != null || (backAction != null && backAction.action != null); } }
        internal int BackBindingCount { get { return runtimeAction == null ? 0 : runtimeAction.bindings.Count; } }

        /// <summary>Optional explicit binding, mainly for isolated scenes/tests.</summary>
        public void Bind(UIFlowManager flow) { boundFlow = flow; }

        private void OnEnable()
        {
            EnsureBackBinding();
        }

        private void OnDisable()
        {
            ReleaseBackBinding();
        }

        /// <summary>Creates/binds the back action. Idempotent; OnEnable calls it in Play Mode, tests may call it directly.</summary>
        internal void EnsureBackBinding()
        {
            if (bindingInitialized) return;
            bindingInitialized = true;
            if (backAction != null && backAction.action != null)
            {
                backAction.action.performed += HandlePerformed;
                subscribedReference = true;
                if (!backAction.action.enabled)
                {
                    backAction.action.Enable();
                    enabledReferenceAction = true;
                }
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

        /// <summary>Removes and disables action bindings. Idempotent; OnDisable calls it in Play Mode.</summary>
        internal void ReleaseBackBinding()
        {
            if (!bindingInitialized) return;
            bindingInitialized = false;
            if (backAction != null && backAction.action != null && subscribedReference)
            {
                backAction.action.performed -= HandlePerformed;
                subscribedReference = false;
                if (enabledReferenceAction)
                {
                    backAction.action.Disable();
                    enabledReferenceAction = false;
                }
            }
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
            HandleBackPressed();
        }

        internal bool HandleBackPressed()
        {
            if (!isActiveAndEnabled) return false;
            UIFlowManager flow = boundFlow;
            if (flow == null && GameKitRuntime.HasInstance) flow = GameKitRuntime.Service<UIFlowManager>();
            return flow != null && flow.TryBack();
        }
    }
}
