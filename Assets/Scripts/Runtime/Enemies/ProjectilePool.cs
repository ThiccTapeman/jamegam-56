using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Enemies
{
    public class ProjectilePool : MonoBehaviour
    {
        private static ProjectilePool instance;

        public static ProjectilePool GetInstance()
        {
            if (instance != null) return instance;

            instance = FindFirstObjectByType<ProjectilePool>();
            if (instance != null) return instance;

            GameObject obj = new GameObject("ProjectilePool");
            instance = obj.AddComponent<ProjectilePool>();
            return instance;
        }

        private readonly Dictionary<int, Queue<Rigidbody2D>> pools = new();
        private readonly Dictionary<Rigidbody2D, int> instanceKeys = new();

        public Rigidbody2D Spawn(Rigidbody2D prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;

            int key = prefab.GetInstanceID();
            if (!pools.TryGetValue(key, out Queue<Rigidbody2D> pool))
            {
                pool = new Queue<Rigidbody2D>();
                pools[key] = pool;
            }

            Rigidbody2D instanceRb = null;
            while (pool.Count > 0 && instanceRb == null)
            {
                instanceRb = pool.Dequeue();
            }

            if (instanceRb == null)
            {
                instanceRb = Instantiate(prefab, position, rotation);
                instanceKeys[instanceRb] = key;
            }

            if (instanceRb.TryGetComponent(out PooledProjectile pooled))
            {
                pooled.Initialize(this, key);
            }
            else
            {
                pooled = instanceRb.gameObject.AddComponent<PooledProjectile>();
                pooled.Initialize(this, key);
            }

            instanceRb.transform.position = position;
            instanceRb.transform.rotation = rotation;
            instanceRb.gameObject.SetActive(true);
            instanceRb.linearVelocity = Vector2.zero;
            instanceRb.angularVelocity = 0f;
            return instanceRb;
        }

        public void Despawn(Rigidbody2D instanceRb)
        {
            if (instanceRb == null) return;

            if (!instanceKeys.TryGetValue(instanceRb, out int key))
            {
                Destroy(instanceRb.gameObject);
                return;
            }

            if (!pools.TryGetValue(key, out Queue<Rigidbody2D> pool))
            {
                pool = new Queue<Rigidbody2D>();
                pools[key] = pool;
            }

            instanceRb.linearVelocity = Vector2.zero;
            instanceRb.angularVelocity = 0f;
            instanceRb.transform.SetParent(transform);
            instanceRb.gameObject.SetActive(false);
            pool.Enqueue(instanceRb);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }
    }

}
