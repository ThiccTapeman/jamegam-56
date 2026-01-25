using UnityEngine;
using UnityEngine.Events;

namespace ThiccTapeman.Player
{
    public class PlayerHealth : MonoBehaviour
    {
        [System.Serializable]
        public class HealthChangedEvent : UnityEvent<int, int> { }

        [Header("Health")]
        [SerializeField] private int maxHealth = 3;
        [SerializeField] private int currentHealth;
        [SerializeField] private bool initializeOnEnable = true;
        [SerializeField, Min(0f)] private float invulnerableSeconds = 0.2f;
        [SerializeField, Min(0f)] private float regenDelaySeconds = 2f;
        [SerializeField, Min(0f)] private float regenPerSecond = 0.5f;
        [SerializeField] private string defaultDamageReason = "Unknown";

        [Header("Events")]
        [SerializeField] private HealthChangedEvent onDamaged;
        [SerializeField] private HealthChangedEvent onHealed;
        [SerializeField] private UnityEvent onDied;

        private float invulnerableUntil;
        private float lastDamageTime;
        private float regenAccumulator;
        private string lastDamageReason;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public bool IsAlive => currentHealth > 0;
        public string LastDamageReason => lastDamageReason;
        public HealthChangedEvent OnDamaged => onDamaged;
        public HealthChangedEvent OnHealed => onHealed;
        public UnityEvent OnDied => onDied;

        private void OnEnable()
        {
            if (initializeOnEnable || currentHealth <= 0)
            {
                currentHealth = Mathf.Max(1, maxHealth);
            }
            regenAccumulator = 0f;
        }

        public void SetMaxHealth(int newMax, bool resetCurrent = false)
        {
            maxHealth = Mathf.Max(1, newMax);
            if (resetCurrent)
            {
                currentHealth = maxHealth;
            }
            else
            {
                currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            }
        }

        public void TakeDamage(int amount, string reason = null)
        {
            if (amount <= 0) return;
            if (Time.time < invulnerableUntil) return;
            if (currentHealth <= 0) return;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                lastDamageReason = reason;
            }
            else if (string.IsNullOrWhiteSpace(lastDamageReason))
            {
                lastDamageReason = defaultDamageReason;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);
            invulnerableUntil = Time.time + Mathf.Max(0f, invulnerableSeconds);
            lastDamageTime = Time.time;
            regenAccumulator = 0f;
            onDamaged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0)
            {
                onDied?.Invoke();
            }
        }

        public void Heal(int amount)
        {
            if (amount <= 0) return;
            if (currentHealth <= 0) return;

            int previous = currentHealth;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            if (currentHealth != previous)
            {
                onHealed?.Invoke(currentHealth, maxHealth);
            }
        }

        private void Update()
        {
            if (currentHealth <= 0) return;
            if (currentHealth >= maxHealth) return;
            if (regenPerSecond <= 0f) return;
            if (Time.time - lastDamageTime < regenDelaySeconds) return;

            regenAccumulator += regenPerSecond * Time.deltaTime;
            if (regenAccumulator < 1f) return;

            int toHeal = Mathf.FloorToInt(regenAccumulator);
            regenAccumulator -= toHeal;
            Heal(toHeal);
        }
    }
}
