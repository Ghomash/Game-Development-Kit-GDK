#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public enum TaskAttachmentState { Valid, Missing, Changed, PathMoved, Unresolved }

    /// <summary>Resolves task attachments by stable Unity identity, not only by their last path.</summary>
    public static class TaskAttachmentResolver
    {
        public static UnityEngine.Object Resolve(TaskAttachment attachment)
        {
            if (attachment == null) return null;

            if (!string.IsNullOrEmpty(attachment.globalObjectIdString) &&
                GlobalObjectId.TryParse(attachment.globalObjectIdString, out var globalId))
            {
                var resolved = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(globalId);
                if (resolved != null) return resolved;
            }

            if (!string.IsNullOrEmpty(attachment.assetGuid))
            {
                var path = AssetDatabase.GUIDToAssetPath(attachment.assetGuid);
                if (!string.IsNullOrEmpty(path))
                {
                    attachment.lastKnownPath = path;
                    var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                    foreach (var asset in assets)
                    {
                        if (asset == null) continue;
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long localId) &&
                            guid == attachment.assetGuid && localId == attachment.localFileId)
                            return asset;
                    }

                    var main = AssetDatabase.LoadMainAssetAtPath(path);
                    if (main != null && attachment.localFileId == 0) return main;
                }
            }

            // Legacy V6 references may have a path but no serialized GUID.
            if (!string.IsNullOrEmpty(attachment.assetPath) && AssetDatabase.LoadMainAssetAtPath(attachment.assetPath) != null)
                return AssetDatabase.LoadMainAssetAtPath(attachment.assetPath);

            return null;
        }

        public static TaskAttachmentState GetState(TaskAttachment attachment)
        {
            if (attachment == null) return TaskAttachmentState.Unresolved;
            var obj = Resolve(attachment);
            if (obj == null) return TaskAttachmentState.Missing;

            var currentPath = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(currentPath) &&
                !string.Equals(currentPath, attachment.assetPath, StringComparison.OrdinalIgnoreCase))
                return TaskAttachmentState.PathMoved;

            if (!string.IsNullOrEmpty(currentPath) && File.Exists(currentPath) &&
                !string.IsNullOrEmpty(attachment.contentHash))
            {
                var currentHash = ComputeFileHash(currentPath);
                if (!string.Equals(currentHash, attachment.contentHash, StringComparison.OrdinalIgnoreCase))
                    return TaskAttachmentState.Changed;
            }

            return TaskAttachmentState.Valid;
        }

        public static bool RefreshIdentity(TaskAttachment attachment)
        {
            var obj = Resolve(attachment);
            if (obj == null) return false;

            var path = AssetDatabase.GetAssetPath(obj);
            attachment.assetPath = path;
            attachment.lastKnownPath = path;
            if (AssetDatabase.Contains(obj))
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out attachment.assetGuid, out attachment.localFileId);

            var globalId = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            attachment.globalObjectIdString = globalId.ToString();
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                attachment.contentHash = ComputeFileHash(path);
            attachment.displayName = obj.name;
            attachment.resourceType = GetResourceType(obj, AssetDatabase.Contains(obj));
            return true;
        }

        public static TaskAttachmentResourceType GetResourceType(UnityEngine.Object obj, bool isAsset)
        {
            if (obj is GameObject) return isAsset ? TaskAttachmentResourceType.Prefab : TaskAttachmentResourceType.GameObject;
            if (obj is Component) return TaskAttachmentResourceType.Component;
            if (obj is MonoScript) return TaskAttachmentResourceType.Script;
            if (obj is SceneAsset) return TaskAttachmentResourceType.Scene;
            if (obj is Material) return TaskAttachmentResourceType.Material;
            if (obj is Texture || obj is Sprite) return TaskAttachmentResourceType.Texture;
            if (obj is AudioClip) return TaskAttachmentResourceType.Audio;
            if (obj is AnimationClip || obj is AnimatorController) return TaskAttachmentResourceType.Animation;
            if (obj is ScriptableObject) return TaskAttachmentResourceType.ScriptableObject;
            return isAsset ? TaskAttachmentResourceType.Asset : TaskAttachmentResourceType.SceneObject;
        }

        public static string ComputeFileHash(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return string.Empty;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(stream);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
#endif
