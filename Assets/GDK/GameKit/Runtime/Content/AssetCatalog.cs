using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>Project asset catalog. It lives in a file with the same name so Unity can serialize it.</summary>
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Asset Catalog")]
    public sealed class AssetCatalog : ScriptableObject
    {
        public string version = "1.1.0";
        public string schemaVersion = "1.0.0";
        public List<AssetMetadata> entries = new List<AssetMetadata>();

        public AssetMetadata Find(string id)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i] != null && entries[i].id == id) return entries[i];
            return null;
        }

        public List<AssetMetadata> Search(string query, int limit = 20)
        {
            List<AssetMetadata> result = new List<AssetMetadata>();
            for (int i = 0; i < entries.Count && result.Count < Mathf.Max(1, limit); i++)
                if (entries[i] != null && entries[i].Matches(query)) result.Add(entries[i]);
            return result;
        }
    }
}
