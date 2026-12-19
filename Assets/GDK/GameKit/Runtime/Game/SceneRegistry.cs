using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Scene Registry")]
    public sealed class SceneRegistry : ScriptableObject
    {
        public List<SceneRegistryEntry> scenes = new List<SceneRegistryEntry>();

        public SceneRegistryEntry Find(string idOrName)
        {
            if (string.IsNullOrWhiteSpace(idOrName) || scenes == null) return null;
            for (int i = 0; i < scenes.Count; i++)
            {
                SceneRegistryEntry entry = scenes[i];
                if (entry == null) continue;
                if (string.Equals(entry.id, idOrName, StringComparison.Ordinal) ||
                    string.Equals(entry.scenePath, idOrName, StringComparison.Ordinal) ||
                    string.Equals(System.IO.Path.GetFileNameWithoutExtension(entry.scenePath ?? string.Empty), idOrName, StringComparison.Ordinal))
                    return entry;
            }
            return null;
        }
    }
}
