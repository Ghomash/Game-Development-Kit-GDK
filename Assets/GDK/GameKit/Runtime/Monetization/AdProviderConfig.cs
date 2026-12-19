using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Ad Provider Config")]
    public sealed class AdProviderConfig : ScriptableObject
    {
        public AdProviderKind providerKind = AdProviderKind.None;
        public AdEnvironment environment = AdEnvironment.Test;
        public string appId;
        public bool enableLogging;
        public List<AdPlacementDefinition> placements = new List<AdPlacementDefinition>();

        public AdPlacementDefinition FindPlacement(string idOrPlacementId)
        {
            if (string.IsNullOrWhiteSpace(idOrPlacementId) || placements == null) return null;
            for (int i = 0; i < placements.Count; i++)
            {
                AdPlacementDefinition placement = placements[i];
                if (placement == null) continue;
                if (string.Equals(placement.id, idOrPlacementId, StringComparison.Ordinal) ||
                    string.Equals(placement.placementId, idOrPlacementId, StringComparison.Ordinal)) return placement;
            }
            return null;
        }
    }
}
