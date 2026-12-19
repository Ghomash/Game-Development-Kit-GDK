using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Ghomash.GameKit
{
    public interface IPooledObjectLifecycle
    {
        void OnSpawnedFromPool();
        void OnReturnedToPool();
    }

    [Serializable]
    public sealed class PoolDiagnostics
    {
        public int totalCreated;
        public int totalHits;
        public int totalMisses;
        public int totalReleased;
        public int totalDestroyed;
        public int doubleReleaseIgnored;
        public int overflowRejected;
        public int active;
        public int pooled;
        public int pools;
    }

    public sealed class PooledObject : MonoBehaviour
    {
        [HideInInspector] public GameObject prefab;
        [HideInInspector] public ObjectPoolService owner;
        [HideInInspector] public int spawnVersion;
        [HideInInspector] public bool activeInPool;
        public void Release() { if (owner != null) owner.Release(gameObject); else gameObject.SetActive(false); }
    }

    /// <summary>
    /// Bounded prefab pool with prewarm, lifecycle hooks, spawn generations to defeat stale release
    /// callbacks, double-release protection and diagnostics. One pool service is authoritative.
    /// </summary>
    public sealed class ObjectPoolService : GameKitServiceBehaviour
    {
        [SerializeField] private int defaultMaxPooledPerPrefab = 64;
        [SerializeField] private int defaultMaxActivePerPrefab = 256;
        private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>(ReferenceEqualityComparer<GameObject>.Instance);
        private readonly Dictionary<GameObject, PoolSettings> settingsByPrefab = new Dictionary<GameObject, PoolSettings>(ReferenceEqualityComparer<GameObject>.Instance);
        private readonly Dictionary<GameObject, int> activeByPrefab = new Dictionary<GameObject, int>(ReferenceEqualityComparer<GameObject>.Instance);
        private Transform poolRoot;
        private PoolDiagnostics diagnostics = new PoolDiagnostics();

        public sealed class PoolSettings
        {
            public int maxPooled = -1;
            public int maxActive = -1;
            public int prewarm = -1;
        }

        private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T> where T : class
        {
            public static readonly ReferenceEqualityComparer<T> Instance = new ReferenceEqualityComparer<T>();
            public bool Equals(T x, T y) { return ReferenceEquals(x, y); }
            public int GetHashCode(T obj) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj); }
        }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            EnsureRoot();
        }

        private void EnsureRoot()
        {
            if (poolRoot != null) return;
            GameObject root = new GameObject("GameKitPools");
            root.transform.SetParent(transform, false);
            poolRoot = root.transform;
        }

        private void OnDestroy()
        {
            foreach (KeyValuePair<GameObject, Queue<GameObject>> pair in pools)
            {
                while (pair.Value.Count > 0)
                {
                    GameObject instance = pair.Value.Dequeue();
                    if (instance != null)
                    {
                        DOTween.Kill(instance);
                        if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
                    }
                }
            }
            pools.Clear();
            activeByPrefab.Clear();
            settingsByPrefab.Clear();
        }

        public void Configure(GameObject prefab, int prewarm, int maxPooled, int maxActive)
        {
            if (prefab == null) return;
            PoolSettings settings;
            if (!settingsByPrefab.TryGetValue(prefab, out settings)) { settings = new PoolSettings(); settingsByPrefab[prefab] = settings; }
            settings.prewarm = prewarm;
            settings.maxPooled = maxPooled;
            settings.maxActive = maxActive;
            if (prewarm > 0) Prewarm(prefab, prewarm);
        }

        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            EnsureRoot();
            int maxPooled = MaxPooledFor(prefab);
            Queue<GameObject> queue = GetQueue(prefab);
            int target = Mathf.Min(count, maxPooled);
            while (queue.Count < target) queue.Enqueue(Create(prefab, false));
            if (diagnostics.active == 0) { }
            RefreshDiagnostics();
        }

        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;
            EnsureRoot();
            Queue<GameObject> queue = GetQueue(prefab);
            int maxActive = MaxActiveFor(prefab);
            GameObject instance = null;
            while (queue.Count > 0 && instance == null) instance = queue.Dequeue();
            if (instance == null)
            {
                int active;
                activeByPrefab.TryGetValue(prefab, out active);
                if (maxActive > 0 && active >= maxActive)
                {
                    diagnostics.overflowRejected++;
                    return null;
                }
                instance = Create(prefab, true);
                diagnostics.totalMisses++;
            }
            else
            {
                diagnostics.totalHits++;
            }
            int activeCount;
            activeByPrefab.TryGetValue(prefab, out activeCount);
            activeByPrefab[prefab] = activeCount + 1;
            instance.transform.SetParent(null, false);
            instance.transform.SetPositionAndRotation(position, rotation);
            PooledObject pooled = instance.GetComponent<PooledObject>();
            pooled.spawnVersion++;
            pooled.activeInPool = true;
            instance.SetActive(true);
            InvokeLifecycle(instance, true);
            RefreshDiagnostics();
            return instance;
        }

        public int GetSpawnVersion(GameObject instance)
        {
            if (instance == null) return -1;
            PooledObject pooled = instance.GetComponent<PooledObject>();
            return pooled == null ? -1 : pooled.spawnVersion;
        }

        public bool ReleaseIfCurrent(GameObject instance, int expectedVersion)
        {
            if (instance == null) return false;
            PooledObject pooled = instance.GetComponent<PooledObject>();
            if (pooled == null || pooled.spawnVersion != expectedVersion) return false;
            return ReleaseInternal(instance, pooled);
        }

        public void Release(GameObject instance)
        {
            if (instance == null) return;
            PooledObject pooled = instance.GetComponent<PooledObject>();
            if (pooled == null || pooled.prefab == null || pooled.owner != this)
            {
                instance.SetActive(false);
                return;
            }
            ReleaseInternal(instance, pooled);
        }

        private bool ReleaseInternal(GameObject instance, PooledObject pooled)
        {
            if (!pooled.activeInPool)
            {
                diagnostics.doubleReleaseIgnored++;
                return false;
            }
            pooled.activeInPool = false;
            pooled.spawnVersion++;
            int active;
            if (activeByPrefab.TryGetValue(pooled.prefab, out active) && active > 0) activeByPrefab[pooled.prefab] = active - 1;
            DOTween.Kill(instance);
            InvokeLifecycle(instance, false);
            if (instance == null || instance.Equals(null)) return true;
            instance.SetActive(false);
            Queue<GameObject> queue = GetQueue(pooled.prefab);
            if (queue.Count >= MaxPooledFor(pooled.prefab))
            {
                diagnostics.totalDestroyed++;
                Destroy(instance);
                RefreshDiagnostics();
                return true;
            }
            instance.transform.SetParent(poolRoot, false);
            queue.Enqueue(instance);
            diagnostics.totalReleased++;
            RefreshDiagnostics();
            return true;
        }

        public int Available(GameObject prefab)
        {
            Queue<GameObject> queue;
            return prefab != null && pools.TryGetValue(prefab, out queue) ? queue.Count : 0;
        }

        public int[] ClearPool(GameObject prefab)
        {
            if (prefab == null) return new int[0];
            Queue<GameObject> queue;
            if (!pools.TryGetValue(prefab, out queue)) return new int[0];
            int removed = 0;
            while (queue.Count > 0)
            {
                GameObject instance = queue.Dequeue();
                if (instance != null) { if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance); removed++; }
            }
            RefreshDiagnostics();
            return new[] { removed };
        }

        public PoolDiagnostics GetDiagnostics()
        {
            RefreshDiagnostics();
            return diagnostics;
        }

        private void RefreshDiagnostics()
        {
            int pooledCount = 0;
            foreach (KeyValuePair<GameObject, Queue<GameObject>> pair in pools) pooledCount += pair.Value.Count;
            int activeCount = 0;
            foreach (KeyValuePair<GameObject, int> pair in activeByPrefab) activeCount += pair.Value;
            diagnostics.pools = pools.Count;
            diagnostics.pooled = pooledCount;
            diagnostics.active = activeCount;
        }

        private int MaxPooledFor(GameObject prefab)
        {
            PoolSettings settings;
            if (settingsByPrefab.TryGetValue(prefab, out settings) && settings.maxPooled >= 0) return settings.maxPooled;
            return Mathf.Max(0, defaultMaxPooledPerPrefab);
        }

        private int MaxActiveFor(GameObject prefab)
        {
            PoolSettings settings;
            if (settingsByPrefab.TryGetValue(prefab, out settings) && settings.maxActive >= 0) return settings.maxActive;
            return Mathf.Max(0, defaultMaxActivePerPrefab);
        }

        private Queue<GameObject> GetQueue(GameObject prefab)
        {
            Queue<GameObject> queue;
            if (!pools.TryGetValue(prefab, out queue)) { queue = new Queue<GameObject>(); pools.Add(prefab, queue); }
            return queue;
        }

        private GameObject Create(GameObject prefab, bool countAsCreated)
        {
            EnsureRoot();
            GameObject instance = Instantiate(prefab, poolRoot);
            instance.name = prefab.name + "_Pooled";
            PooledObject pooled = instance.GetComponent<PooledObject>();
            if (pooled == null) pooled = instance.AddComponent<PooledObject>();
            pooled.prefab = prefab;
            pooled.owner = this;
            pooled.activeInPool = false;
            pooled.spawnVersion = 0;
            instance.SetActive(false);
            if (countAsCreated) diagnostics.totalCreated++;
            if (!pools.ContainsKey(prefab)) pools[prefab] = new Queue<GameObject>();
            if (!activeByPrefab.ContainsKey(prefab)) activeByPrefab[prefab] = 0;
            return instance;
        }

        private static void InvokeLifecycle(GameObject instance, bool spawned)
        {
            if (instance == null) return;
            MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                IPooledObjectLifecycle lifecycle = behaviours[i] as IPooledObjectLifecycle;
                if (lifecycle == null) continue;
                try
                {
                    if (spawned) lifecycle.OnSpawnedFromPool(); else lifecycle.OnReturnedToPool();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[GameKit] Pool lifecycle failed on " + behaviours[i].name + ": " + exception.Message);
                }
            }
        }
    }
}
