using UnityEngine;
using ThiccTapeman.Player;

namespace ThiccTapeman.Enemies
{
    public class PooledProjectile : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float lifetimeSeconds = 6f;
        [SerializeField] private bool despawnOnCollision = true;
        [SerializeField] private bool despawnOnTrigger = true;
        [SerializeField, Min(0)] private int damage = 1;
        [SerializeField] private string playerDamageReason = "Projectile";

        private ProjectilePool pool;
        private int poolKey;
        private float spawnTime;
        private bool despawned;
        private Rigidbody2D rb;
        private bool hasDamaged;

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
            hasDamaged = false;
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
            TryDamage(collision.collider);
            if (!despawnOnCollision) return;
            Despawn();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            Debug.Log("PooledProjectile OnTriggerEnter2D");
            TryDamage(other);
            if (!despawnOnTrigger) return;
            Despawn();
        }

        private void TryDamage(Collider2D other)
        {
            if (hasDamaged || damage <= 0) return;
            if (other == null) return;

            var playerHealth = other.GetComponentInParent<PlayerHealth>();
            if (playerHealth == null) return;

            hasDamaged = true;
            playerHealth.TakeDamage(damage, playerDamageReason);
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
