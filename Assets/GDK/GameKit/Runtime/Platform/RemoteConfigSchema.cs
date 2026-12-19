using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Remote Config Schema")]
    public sealed class RemoteConfigSchema : ScriptableObject
    {
        public int schemaVersion = 1;
        public List<RemoteConfigEntry> entries = new List<RemoteConfigEntry>();

        public RemoteConfigEntry Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || entries == null) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && string.Equals(entries[i].key, key, StringComparison.Ordinal)) return entries[i];
            return null;
        }
    }
}
