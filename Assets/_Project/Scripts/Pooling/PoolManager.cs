using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace SpaceAdventure
{
    /// <summary>
    /// One pool per prefab, built on Unity's built-in ObjectPool. Reusing objects avoids
    /// Instantiate/Destroy garbage-collection spikes during gameplay.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        public static PoolManager Instance { get; private set; }

        private readonly Dictionary<GameObject, ObjectPool<GameObject>> pools =
            new Dictionary<GameObject, ObjectPool<GameObject>>();
        private readonly Dictionary<GameObject, GameObject> instanceToPrefab =
            new Dictionary<GameObject, GameObject>();
        private Transform poolRoot;

        public int TotalSpawnedFromPools { get; private set; }
        public int TotalDespawnedToPools { get; private set; }

        void Awake()
        {
            Instance = this;
            GameObject root = new GameObject("PooledObjects");
            root.transform.SetParent(transform, false);
            poolRoot = root.transform;
        }

        private ObjectPool<GameObject> GetOrCreatePool(GameObject prefab)
        {
            ObjectPool<GameObject> pool;
            if (pools.TryGetValue(prefab, out pool)) return pool;

            pool = new ObjectPool<GameObject>(
                createFunc: () =>
                {
                    GameObject instance = Instantiate(prefab, poolRoot);
                    instanceToPrefab[instance] = prefab;
                    return instance;
                },
                actionOnGet: instance => instance.SetActive(true),
                actionOnRelease: instance => instance.SetActive(false),
                actionOnDestroy: instance => Destroy(instance),
                collectionCheck: false,
                defaultCapacity: 8,
                maxSize: 300);
            pools[prefab] = pool;
            return pool;
        }

        /// <summary>Creates the pool and fills it with inactive instances before gameplay starts.</summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            ObjectPool<GameObject> pool = GetOrCreatePool(prefab);
            // Get all instances first, then release them together. Getting and releasing one at a
            // time would keep retrieving the same single item and the pool would only ever hold 1.
            List<GameObject> created = new List<GameObject>(count);
            for (int i = 0; i < count; i++) created.Add(pool.Get());
            for (int i = 0; i < created.Count; i++) pool.Release(created[i]);
        }

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;
            ObjectPool<GameObject> pool = GetOrCreatePool(prefab);
            GameObject instance = pool.Get();
            instance.transform.SetPositionAndRotation(position, rotation);
            TotalSpawnedFromPools++;
            IPooled pooled;
            if (instance.TryGetComponent(out pooled)) pooled.OnSpawned();
            return instance;
        }

        public void Despawn(GameObject instance)
        {
            if (instance == null) return;
            GameObject prefab;
            if (!instanceToPrefab.TryGetValue(instance, out prefab))
            {
                Destroy(instance); // Not pooled: fall back to normal destroy.
                return;
            }
            IPooled pooled;
            if (instance.TryGetComponent(out pooled)) pooled.OnDespawned();
            TotalDespawnedToPools++;
            pools[prefab].Release(instance);
        }

        public int CountAll(GameObject prefab)
        {
            if (prefab == null) return 0;
            return GetOrCreatePool(prefab).CountAll;
        }

        public int CountInactive(GameObject prefab)
        {
            if (prefab == null) return 0;
            return GetOrCreatePool(prefab).CountInactive;
        }
    }
}
