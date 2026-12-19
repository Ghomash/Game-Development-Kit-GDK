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
        public int wrongPoolReleaseIgnored;
        public int invalidReleaseIgnored;
        public int externalDestroyed;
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
        [NonSerialized] internal IPooledObjectLifecycle[] lifecycleCache;
        [NonSerialized] internal bool lifecycleCached;
        [NonSerialized] internal bool storedInPool;
        [NonSerialized] internal Vector3 defaultLocalScale = Vector3.one;
        [NonSerialized] internal Rigidbody body;
        [NonSerialized] internal Rigidbody2D body2D;

        public void Release() { if (owner != null) owner.Release(gameObject); else gameObject.SetActive(false); }

        private void OnDestroy()
        {
            if (owner != null) owner.NotifyInstanceDestroyed(this);
        }
    }

    /// <summary>
    /// Bounded prefab pool with prewarm, lifecycle hooks, spawn generations to defeat stale release
    /// callbacks, double/wrong-pool release protection, external-destroy reconciliation and
    /// incremental diagnostics. One pool service is authoritative.
    /// </summary>
    public sealed class ObjectPoolService : GameKitServiceBehaviour
    {
        [SerializeField] private int defaultMaxPooledPerPrefab = 64;
        [SerializeField] private int defaultMaxActivePerPrefab = 256;
        private readonly Dictionary<GameObject, List<PooledObject>> pools = new Dictionary<GameObject, List<PooledObject>>(ReferenceEqualityComparer<GameObject>.Instance);
        private readonly Dictionary<GameObject, HashSet<PooledObject>> activeByPrefab = new Dictionary<GameObject, HashSet<PooledObject>>(ReferenceEqualityComparer<GameObject>.Instance);
        private readonly Dictionary<GameObject, PoolSettings> settingsByPrefab = new Dictionary<GameObject, PoolSettings>(ReferenceEqualityComparer<GameObject>.Instance);
        private readonly Dictionary<GameObject, PooledObject> entries = new Dictionary<GameObject, PooledObject>(ReferenceEqualityComparer<GameObject>.Instance);
        private Transform poolRoot;
        private PoolDiagnostics diagnostics = new PoolDiagnostics();
        private bool shuttingDown;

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
            shuttingDown = false;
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
            shuttingDown = true;
            List<PooledObject> toDestroy = new List<PooledObject>();
            foreach (KeyValuePair<GameObject, List<PooledObject>> pair in pools)
            {
                for (int i = 0; i < pair.Value.Count; i++) if (pair.Value[i] != null) toDestroy.Add(pair.Value[i]);
                pair.Value.Clear();
            }
            foreach (KeyValuePair<GameObject, HashSet<PooledObject>> pair in activeByPrefab)
            {
                foreach (PooledObject pooled in pair.Value) if (pooled != null) toDestroy.Add(pooled);
                pair.Value.Clear();
            }
            HashSet<PooledObject> unique = new HashSet<PooledObject>();
            for (int i = 0; i < toDestroy.Count; i++)
            {
                PooledObject pooled = toDestroy[i];
                if (pooled == null || !unique.Add(pooled)) continue;
                GameObject instance = pooled.gameObject;
                pooled.owner = null;
                pooled.activeInPool = false;
                pooled.storedInPool = false;
                if (instance != null)
                {
                    DOTween.Kill(instance);
                    DestroyInstance(instance);
                }
            }
            pools.Clear();
            activeByPrefab.Clear();
            settingsByPrefab.Clear();
            entries.Clear();
            diagnostics.active = 0;
            diagnostics.pooled = 0;
            diagnostics.pools = 0;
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
            if (prefab == null || count <= 0 || shuttingDown) return;
            EnsureRoot();
            int maxPooled = MaxPooledFor(prefab);
            List<PooledObject> list = GetPool(prefab);
            int target = Mathf.Min(count, maxPooled);
            while (list.Count < target)
            {
                PooledObject pooled = Create(prefab, false);
                pooled.storedInPool = true;
                list.Add(pooled);
                diagnostics.pooled++;
            }
            diagnostics.pools = pools.Count;
        }

        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null || shuttingDown) return null;
            EnsureRoot();
            List<PooledObject> list = GetPool(prefab);
            int maxActive = MaxActiveFor(prefab);
            HashSet<PooledObject> activeSet = GetActiveSet(prefab);
            PruneActive(prefab, activeSet);
            if (maxActive > 0 && activeSet.Count >= maxActive)
            {
                diagnostics.overflowRejected++;
                return null;
            }
            PooledObject pooled = null;
            while (list.Count > 0 && pooled == null)
            {
                int index = list.Count - 1;
                pooled = list[index];
                list.RemoveAt(index);
                if (pooled != null)
                {
                    diagnostics.pooled = Mathf.Max(0, diagnostics.pooled - 1);
                    diagnostics.totalHits++;
                }
            }
            if (pooled == null)
            {
                pooled = Create(prefab, true);
                diagnostics.totalMisses++;
            }
            GameObject instance = pooled.gameObject;
            activeSet.Add(pooled);
            diagnostics.active = CountActive();
            pooled.storedInPool = false;
            instance.transform.SetParent(null, false);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.transform.localScale = pooled.defaultLocalScale;
            pooled.spawnVersion++;
            pooled.activeInPool = true;
            instance.SetActive(true);
            InvokeLifecycle(pooled, true);
            return instance;
        }

        public int GetSpawnVersion(GameObject instance)
        {
            if (instance == null) return -1;
            PooledObject pooled;
            return entries.TryGetValue(instance, out pooled) && pooled != null ? pooled.spawnVersion : -1;
        }

        public bool ReleaseIfCurrent(GameObject instance, int expectedVersion)
        {
            if (instance == null) return false;
            PooledObject pooled;
            if (!entries.TryGetValue(instance, out pooled) || pooled == null || pooled.owner != this) return false;
            if (pooled.spawnVersion != expectedVersion) return false;
            return ReleaseInternal(instance, pooled);
        }

        public void Release(GameObject instance)
        {
            if (instance == null) return;
            PooledObject pooled;
            if (!entries.TryGetValue(instance, out pooled) || pooled == null)
            {
                PooledObject foreign = instance.GetComponent<PooledObject>();
                if (foreign != null && foreign.owner != null && foreign.owner != this) diagnostics.wrongPoolReleaseIgnored++;
                else diagnostics.invalidReleaseIgnored++;
                return;
            }
            if (pooled.owner != this)
            {
                diagnostics.wrongPoolReleaseIgnored++;
                return;
            }
            ReleaseInternal(instance, pooled);
        }

        private bool ReleaseInternal(GameObject instance, PooledObject pooled)
        {
            if (pooled == null || pooled.owner != this)
            {
                diagnostics.wrongPoolReleaseIgnored++;
                return false;
            }
            if (!pooled.activeInPool)
            {
                diagnostics.doubleReleaseIgnored++;
                return false;
            }
            if (instance == null || pooled.gameObject == null)
            {
                pooled.activeInPool = false;
                pooled.storedInPool = false;
                pooled.spawnVersion++;
                RemoveFromActive(pooled);
                pooled.owner = null;
                diagnostics.totalDestroyed++;
                diagnostics.active = CountActive();
                return true;
            }
            pooled.activeInPool = false;
            pooled.spawnVersion++;
            RemoveFromActive(pooled);
            diagnostics.active = CountActive();
            DOTween.Kill(instance);
            ResetPhysics(pooled);
            instance.transform.localScale = pooled.defaultLocalScale;
            InvokeLifecycle(pooled, false);
            if (pooled == null || pooled.gameObject == null)
            {
                diagnostics.totalDestroyed++;
                diagnostics.active = CountActive();
                return true;
            }
            instance.SetActive(false);
            List<PooledObject> list = GetPool(pooled.prefab);
            if (list.Count >= MaxPooledFor(pooled.prefab))
            {
                diagnostics.totalDestroyed++;
                DestroyOwnedInstance(pooled);
                return true;
            }
            instance.transform.SetParent(poolRoot, false);
            pooled.storedInPool = true;
            list.Add(pooled);
            diagnostics.pooled++;
            diagnostics.totalReleased++;
            diagnostics.pools = pools.Count;
            return true;
        }

        private void DestroyOwnedInstance(PooledObject pooled)
        {
            if (pooled == null) return;
            GameObject instance = pooled.gameObject;
            pooled.owner = null;
            pooled.storedInPool = false;
            pooled.activeInPool = false;
            if (instance != null)
            {
                entries.Remove(instance);
                DestroyInstance(instance);
            }
        }

        private static void DestroyInstance(GameObject instance)
        {
            if (instance == null) return;
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }

        public int Available(GameObject prefab)
        {
            List<PooledObject> list;
            if (prefab == null || !pools.TryGetValue(prefab, out list)) return 0;
            int count = 0;
            for (int i = 0; i < list.Count; i++) if (list[i] != null) count++;
            return count;
        }

        public int[] ClearPool(GameObject prefab)
        {
            if (prefab == null) return new int[0];
            List<PooledObject> list;
            if (!pools.TryGetValue(prefab, out list)) return new int[0];
            int removed = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                PooledObject pooled = list[i];
                list.RemoveAt(i);
                if (pooled == null) continue;
                diagnostics.pooled = Mathf.Max(0, diagnostics.pooled - 1);
                diagnostics.totalDestroyed++;
                DestroyOwnedInstance(pooled);
                removed++;
            }
            if (list.Count == 0) pools.Remove(prefab);
            diagnostics.pools = pools.Count;
            return new[] { removed };
        }

        public PoolDiagnostics GetDiagnostics()
        {
            PruneAllActive();
            diagnostics.pools = pools.Count;
            return diagnostics;
        }

        internal void NotifyInstanceDestroyed(PooledObject pooled)
        {
            if (pooled == null) return;
            GameObject instance = pooled.gameObject;
            if (instance != null) entries.Remove(instance);
            if (shuttingDown)
            {
                pooled.owner = null;
                pooled.activeInPool = false;
                pooled.storedInPool = false;
                return;
            }
            if (pooled.owner != this)
            {
                pooled.owner = null;
                return;
            }
            if (pooled.activeInPool)
            {
                pooled.activeInPool = false;
                RemoveFromActive(pooled);
                diagnostics.externalDestroyed++;
                diagnostics.active = CountActive();
            }
            else if (pooled.storedInPool)
            {
                List<PooledObject> list;
                if (pooled.prefab != null && pools.TryGetValue(pooled.prefab, out list))
                {
                    if (list.Remove(pooled))
                    {
                        diagnostics.pooled = Mathf.Max(0, diagnostics.pooled - 1);
                        diagnostics.externalDestroyed++;
                    }
                }
                pooled.storedInPool = false;
            }
            pooled.owner = null;
            pooled.prefab = null;
        }

        private void RemoveFromActive(PooledObject pooled)
        {
            if (pooled == null || pooled.prefab == null) return;
            HashSet<PooledObject> activeSet;
            if (activeByPrefab.TryGetValue(pooled.prefab, out activeSet)) activeSet.Remove(pooled);
        }

        private void PruneActive(GameObject prefab, HashSet<PooledObject> activeSet)
        {
            if (activeSet.Count == 0) return;
            List<PooledObject> dead = null;
            foreach (PooledObject pooled in activeSet)
            {
                if (pooled != null) continue;
                if (dead == null) dead = new List<PooledObject>();
                dead.Add(pooled);
            }
            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++) activeSet.Remove(dead[i]);
            diagnostics.active = CountActive();
        }

        private void PruneAllActive()
        {
            bool changed = false;
            foreach (KeyValuePair<GameObject, HashSet<PooledObject>> pair in activeByPrefab)
            {
                if (pair.Value.Count == 0) continue;
                List<PooledObject> dead = null;
                foreach (PooledObject pooled in pair.Value)
                {
                    if (pooled != null) continue;
                    if (dead == null) dead = new List<PooledObject>();
                    dead.Add(pooled);
                }
                if (dead == null) continue;
                for (int i = 0; i < dead.Count; i++) pair.Value.Remove(dead[i]);
                changed = true;
            }
            if (changed) diagnostics.active = CountActive();
        }

        private int CountActive()
        {
            int active = 0;
            foreach (KeyValuePair<GameObject, HashSet<PooledObject>> pair in activeByPrefab)
            {
                foreach (PooledObject pooled in pair.Value) if (pooled != null) active++;
            }
            return active;
        }

        private HashSet<PooledObject> GetActiveSet(GameObject prefab)
        {
            HashSet<PooledObject> set;
            if (!activeByPrefab.TryGetValue(prefab, out set))
            {
                set = new HashSet<PooledObject>();
                activeByPrefab[prefab] = set;
            }
            return set;
        }

        private int MaxPooledFor(GameObject prefab)
        {
            PoolSettings settings;
            if (prefab != null && settingsByPrefab.TryGetValue(prefab, out settings) && settings.maxPooled >= 0) return settings.maxPooled;
            return Mathf.Max(0, defaultMaxPooledPerPrefab);
        }

        private int MaxActiveFor(GameObject prefab)
        {
            PoolSettings settings;
            if (prefab != null && settingsByPrefab.TryGetValue(prefab, out settings) && settings.maxActive >= 0) return settings.maxActive;
            return Mathf.Max(0, defaultMaxActivePerPrefab);
        }

        private List<PooledObject> GetPool(GameObject prefab)
        {
            List<PooledObject> list;
            if (!pools.TryGetValue(prefab, out list))
            {
                list = new List<PooledObject>();
                pools[prefab] = list;
            }
            return list;
        }

        private PooledObject Create(GameObject prefab, bool countAsCreated)
        {
            EnsureRoot();
            GameObject instance = Instantiate(prefab, poolRoot);
            instance.name = prefab.name + "_Pooled";
            PooledObject pooled = instance.GetComponent<PooledObject>();
            if (pooled == null) pooled = instance.AddComponent<PooledObject>();
            pooled.prefab = prefab;
            pooled.owner = this;
            pooled.activeInPool = false;
            pooled.storedInPool = false;
            pooled.spawnVersion = 0;
            pooled.defaultLocalScale = prefab.transform.localScale;
            pooled.body = instance.GetComponent<Rigidbody>();
            pooled.body2D = instance.GetComponent<Rigidbody2D>();
            pooled.lifecycleCache = BuildLifecycleCache(instance);
            pooled.lifecycleCached = true;
            entries[instance] = pooled;
            instance.SetActive(false);
            if (countAsCreated) diagnostics.totalCreated++;
            if (!pools.ContainsKey(prefab)) pools[prefab] = new List<PooledObject>();
            if (!activeByPrefab.ContainsKey(prefab)) activeByPrefab[prefab] = new HashSet<PooledObject>();
            return pooled;
        }

        private static IPooledObjectLifecycle[] BuildLifecycleCache(GameObject instance)
        {
            MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
            List<IPooledObjectLifecycle> result = new List<IPooledObjectLifecycle>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                IPooledObjectLifecycle lifecycle = behaviours[i] as IPooledObjectLifecycle;
                if (lifecycle != null) result.Add(lifecycle);
            }
            return result.ToArray();
        }

        private static void InvokeLifecycle(PooledObject pooled, bool spawned)
        {
            if (pooled == null) return;
            if (!pooled.lifecycleCached)
            {
                pooled.lifecycleCache = BuildLifecycleCache(pooled.gameObject);
                pooled.lifecycleCached = true;
            }
            IPooledObjectLifecycle[] lifecycles = pooled.lifecycleCache;
            if (lifecycles == null) return;
            for (int i = 0; i < lifecycles.Length; i++)
            {
                IPooledObjectLifecycle lifecycle = lifecycles[i];
                if (lifecycle == null) continue;
                try
                {
                    if (spawned) lifecycle.OnSpawnedFromPool(); else lifecycle.OnReturnedToPool();
                }
                catch (Exception exception)
                {
                    MonoBehaviour behaviour = lifecycle as MonoBehaviour;
                    string label = behaviour != null ? behaviour.name : "pooled object";
                    Debug.LogWarning("[GameKit] Pool lifecycle failed on " + label + ": " + exception.Message);
                }
            }
        }

        private static void ResetPhysics(PooledObject pooled)
        {
            if (pooled == null) return;
            if (pooled.body != null)
            {
                pooled.body.linearVelocity = Vector3.zero;
                pooled.body.angularVelocity = Vector3.zero;
            }
            if (pooled.body2D != null)
            {
                pooled.body2D.linearVelocity = Vector2.zero;
                pooled.body2D.angularVelocity = 0f;
            }
        }
    }
}
