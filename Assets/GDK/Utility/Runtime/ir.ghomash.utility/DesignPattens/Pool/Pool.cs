using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.Utility
{
    public class Pool<T> where T : Component
    {
        public T source { get; protected set; }
        public Transform container { get; protected set; }
        public bool isFlexible { get; set; }
        public bool reparentPooledObjects { get; set; }
        public Queue<T> pooledObjects { get; protected set; }
        public T acquire { get { return Get(); } }
        public int Count { get { return pooledObjects == null ? 0 : pooledObjects.Count; } }
        public event Action<T> onAddObjectInPool;
        public event Action<T> onReleseObject;
        public event Action<T> onAcquireObject;

        public Pool() { pooledObjects = new Queue<T>(); }
        public Pool(T source, bool isFlexible = false, int initialSizeOnStart = 0, Transform container = null, bool reparentPooledObjects = true)
        {
            this.source = source;
            this.isFlexible = isFlexible;
            this.container = container;
            this.reparentPooledObjects = reparentPooledObjects;
            pooledObjects = new Queue<T>(Mathf.Max(0, initialSizeOnStart));
            for (int i = 0; i < initialSizeOnStart; i++) Add(Create());
        }

        protected virtual T Create() { return source == null ? null : UnityEngine.Object.Instantiate(source, container); }
        public virtual void Add(T item) { if (item == null || Contains(item)) return; ResetObject(item); pooledObjects.Enqueue(item); if (onAddObjectInPool != null) onAddObjectInPool(item); }
        public virtual void Relese(T item) { if (item == null || Contains(item)) return; ResetObject(item); pooledObjects.Enqueue(item); if (onReleseObject != null) onReleseObject(item); }
        public virtual T Get()
        {
            T obj = pooledObjects.Count > 0 ? pooledObjects.Dequeue() : (isFlexible ? Create() : null);
            if (obj != null) obj.gameObject.SetActive(true);
            if (onAcquireObject != null) onAcquireObject(obj);
            return obj;
        }
        public virtual T Get(float lifeTime) { T obj = Get(); if (obj != null && lifeTime > 0f) PoolReleaseScheduler.Schedule(this, obj, lifeTime); return obj; }
        private void ResetObject(T item) { item.gameObject.SetActive(false); if (reparentPooledObjects && container != null) item.transform.SetParent(container, false); }
        private bool Contains(T item) { return pooledObjects.Contains(item); }
    }

    internal static class PoolReleaseScheduler
    {
        private static PoolReleaseRunner runner;
        public static void Schedule<T>(Pool<T> pool, T item, float delay) where T : Component
        {
            if (runner == null) { GameObject go = new GameObject("GhomashPoolReleaseScheduler"); runner = go.AddComponent<PoolReleaseRunner>(); UnityEngine.Object.DontDestroyOnLoad(go); }
            runner.StartCoroutine(runner.Release(pool, item, delay));
        }
    }

    internal sealed class PoolReleaseRunner : MonoBehaviour
    {
        public System.Collections.IEnumerator Release<T>(Pool<T> pool, T item, float delay) where T : Component { yield return new WaitForSeconds(delay); if (item != null && pool != null) pool.Relese(item); }
    }
}
