using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace PyroCrafter.Core
{
    /// <summary>Reuses short-lived objects, with one pool per prefab.</summary>
    public sealed class PoolService : MonoBehaviour
    {
        // Each value is an ObjectPool<T> of the same type as its prefab key.
        private readonly Dictionary<Component, IDisposable> _pools = new();

        // Unity keeps its own static list of pools and empties them on the next Play. With Domain Reload off
        // that would reach objects of the previous session, so they must be emptied while they still exist.
        private void OnDestroy()
        {
            foreach (var pool in _pools.Values) pool.Dispose();
        }

        public T Get<T>(T prefab) where T : Component => PoolOf(prefab).Get();

        /// <param name="prefab">The same prefab the instance was requested with.</param>
        public void Release<T>(T prefab, T instance) where T : Component => PoolOf(prefab).Release(instance);

        private ObjectPool<T> PoolOf<T>(T prefab) where T : Component
        {
            if (_pools.TryGetValue(prefab, out var existing)) return (ObjectPool<T>)existing;

            var pool = new ObjectPool<T>(
                () => Instantiate(prefab, transform),
                instance => instance.gameObject.SetActive(true),
                instance => instance.gameObject.SetActive(false),
                DestroyInstance);
            _pools.Add(prefab, pool);
            return pool;
        }

        private static void DestroyInstance<T>(T instance) where T : Component
        {
            // Unloading the scene may have destroyed it before this service.
            if (instance != null) Destroy(instance.gameObject);
        }
    }
}
