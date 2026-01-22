using UnityEngine;

namespace ThiccTapeman.Enemies
{
    public class PooledProjectile : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float lifetimeSeconds = 6f;
        [SerializeField] private bool despawnOnCollision = true;
        [SerializeField] private bool despawnOnTrigger = true;

        private ProjectilePool pool;
        private int poolKey;
        private float spawnTime;
        private bool despawned;
        private Rigidbody2D rb;

        public void Initialize(ProjectilePool owner, int key)
        {
            pool = owner;
            poolKey = key;
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            despawned = false;
            spawnTime = Time.time;
        }

        private void Update()
        {
            if (lifetimeSeconds <= 0f) return;
            if (Time.time - spawnTime >= lifetimeSeconds)
            {
                Despawn();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!despawnOnCollision) return;
            Despawn();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!despawnOnTrigger) return;
            Despawn();
        }

        private void Despawn()
        {
            if (despawned) return;
            despawned = true;

            if (pool != null)
            {
                pool.Despawn(rb != null ? rb : GetComponent<Rigidbody2D>());
                return;
            }

            Destroy(gameObject);
        }
    }

}