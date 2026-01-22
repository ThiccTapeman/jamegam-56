using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Enemies
{
    public class EnemyManager : MonoBehaviour
    {
        private static EnemyManager instance;

        public static EnemyManager Instance => instance;

        public static EnemyManager GetInstance()
        {
            if (instance != null) return instance;

            instance = FindFirstObjectByType<EnemyManager>();
            if (instance != null) return instance;

            GameObject obj = new GameObject("EnemyManager");
            instance = obj.AddComponent<EnemyManager>();
            return instance;
        }

        private readonly List<Enemy> enemies = new();

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void Register(Enemy enemy)
        {
            if (enemy == null) return;
            if (!enemies.Contains(enemy))
            {
                enemies.Add(enemy);
            }
        }

        public void Unregister(Enemy enemy)
        {
            if (enemy == null) return;
            enemies.Remove(enemy);
        }

        public void AlertNearby(Vector3 position, float radius, Transform target, Enemy source)
        {
            if (radius <= 0f) return;
            float radiusSqr = radius * radius;

            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (enemy == null) continue;
                if (enemy == source) continue;

                float distSqr = (enemy.transform.position - position).sqrMagnitude;
                if (distSqr <= radiusSqr)
                {
                    enemy.ReceiveAlert(target);
                }
            }
        }
    }
}
