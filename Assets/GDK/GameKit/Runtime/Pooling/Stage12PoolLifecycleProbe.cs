#if UNITY_EDITOR
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Test double verifying pooled spawn/return lifecycle hooks without touching gameplay code.</summary>
    public sealed class Stage12PoolLifecycleProbe : MonoBehaviour, IPooledObjectLifecycle
    {
        public int Spawned;
        public int Returned;

        public void OnSpawnedFromPool() { Spawned++; }
        public void OnReturnedToPool() { Returned++; }
    }
}
#endif
