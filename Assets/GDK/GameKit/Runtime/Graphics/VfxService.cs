using System.Collections;
using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class VfxService : GameKitServiceBehaviour
    {
        public GameObject Play(VfxDefinition definition, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (definition == null) return null;
            return Play(definition.prefab, definition.lifetime, definition.usePool, position, rotation, parent);
        }

        public GameObject Play(GameObject prefab, float lifetime, bool usePool, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null) return null;
            ObjectPoolService pool = usePool ? GetService<ObjectPoolService>() : null;
            GameObject instance = pool == null ? Instantiate(prefab, position, rotation) : pool.Get(prefab, position, rotation);
            if (instance == null) return null;
            if (parent != null) instance.transform.SetParent(parent, true);
            int version = pool == null ? 0 : pool.GetSpawnVersion(instance);
            StartCoroutine(ReleaseAfter(instance, pool, version, Mathf.Max(0.01f, lifetime)));
            return instance;
        }

        private IEnumerator ReleaseAfter(GameObject instance, ObjectPoolService pool, int spawnVersion, float lifetime)
        {
            yield return new WaitForSecondsRealtime(lifetime);
            if (instance == null) yield break;
            if (pool == null) Destroy(instance);
            else pool.ReleaseIfCurrent(instance, spawnVersion);
        }
    }
}
