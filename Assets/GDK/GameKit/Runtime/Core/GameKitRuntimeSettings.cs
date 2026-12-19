using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Runtime Settings")]
    public sealed class GameKitRuntimeSettings : ScriptableObject
    {
        public bool keepRuntimeBetweenScenes = true;
        public bool initializeSceneServicesOnAwake = true;
        public bool enableLogging = true;
        public GameKitLogLevel minimumLogLevel = GameKitLogLevel.Info;
        public int targetFrameRate = 60;
        public string defaultLanguage = "fa";
    }
}
