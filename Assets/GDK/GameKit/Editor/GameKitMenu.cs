#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitMenu
    {
        [MenuItem("Ghomash/GDK/Game Builder/Create Bootstrap in Scene")]
        public static void CreateBootstrap()
        {
            GameObject root = new GameObject("GameKit");
            root.AddComponent<GameKitRuntime>();
            root.AddComponent<GameKitBootstrap>();
            Selection.activeGameObject = root;
            Undo.RegisterCreatedObjectUndo(root, "Create GameKit Bootstrap");
        }
    }
}
#endif
