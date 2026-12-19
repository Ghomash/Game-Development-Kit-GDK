using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.Utility
{
    public class PoolsManager : SingletonDontDestroyOnLoad<PoolsManager>
    {
        private readonly Dictionary<string, object> pools = new Dictionary<string, object>();
        public bool AddPool<T>(Pool<T> pool, string id) where T : Component
        {
            if (pool == null || string.IsNullOrEmpty(id) || pools.ContainsKey(id)) return false;
            pools.Add(id, pool);
            return true;
        }
        public T GetObjectFromPool<T>(string poolId) where T : Component
        {
            object value;
            if (!pools.TryGetValue(poolId, out value)) return null;
            Pool<T> pool = value as Pool<T>;
            return pool == null ? null : pool.Get();
        }
        public bool Release<T>(string poolId, T item) where T : Component
        {
            object value;
            Pool<T> pool = pools.TryGetValue(poolId, out value) ? value as Pool<T> : null;
            if (pool == null || item == null) return false;
            pool.Relese(item);
            return true;
        }
    }
}
