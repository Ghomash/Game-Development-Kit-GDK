using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class GameKitBootstrap : MonoBehaviour
    {
        [SerializeField] private bool initializeOnAwake = true;
        [SerializeField] private GameKitRuntimeSettings runtimeSettings;

        private void Awake()
        {
            GameKitRuntime runtime = GameKitRuntime.Ensure();
            if (runtimeSettings != null) runtime.Configure(runtimeSettings);
            if (initializeOnAwake) runtime.InitializeSceneServices();
        }
    }
}
