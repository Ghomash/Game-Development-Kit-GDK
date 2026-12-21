#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Compatibility helpers for Unity 6. The Asset Inventory package changed
    /// editor drag and drop callbacks from int instance IDs to EntityId.
    /// This bridge keeps the GDK scanner independent from that package API.
    /// </summary>
    public static class GameKitAssetInventoryBridge
    {
        public const string PackageVersion = "3.6.0";
        public const string SupportedUnity = "6000.6.4f1";

        public static string GetStableAssetIdentity(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return string.Empty;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return string.IsNullOrEmpty(guid) ? assetPath : "guid:" + guid;
        }

#if UNITY_6000_3_OR_NEWER
        public static bool UsesEntityIdCallbacks { get { return true; } }
        public static string DescribeDragEntity(EntityId entityId) { return "EntityId:" + entityId.ToString(); }
#else
        public static bool UsesEntityIdCallbacks { get { return false; } }
        public static string DescribeDragEntity(int instanceId) { return "InstanceID:" + instanceId; }
#endif

        [MenuItem("Ghomash/GDK/Assets/Integrations/Check Asset Inventory 3 Compatibility")]
        public static void CheckCompatibility()
        {
            Debug.Log("[GameKit][AssetInventory3] Package " + PackageVersion + " is retained as an optional Editor integration. Stable asset identity uses GUID. Unity 6 callback mode uses EntityId: " + UsesEntityIdCallbacks);
        }
    }
}
#endif
