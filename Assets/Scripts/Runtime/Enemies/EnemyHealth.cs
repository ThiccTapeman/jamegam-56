using UnityEngine;
using UnityEngine.Events;

namespace ThiccTapeman.Enemies
{
    public class EnemyHealth : MonoBehaviour
    {
        [System.Serializable]
        public class HealthChangedEvent : UnityEvent<int, int> { }

        [Header("Health")]
        [SerializeField] private int maxHealth = 3;
        [SerializeField] private int currentHealth;
        [SerializeField] private bool initializeOnEnable = true;
        [SerializeField, Min(0f)] private float invulnerableSeconds = 0f;

        [Header("Events")]
        [SerializeField] private HealthChangedEvent onDamaged;
        [SerializeField] private HealthChangedEvent onHealed;
        [SerializeField] private UnityEvent onDied;

        private float invulnerableUntil;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public bool IsAlive => currentHealth > 0;
        public HealthChangedEvent OnDamaged => onDamaged;
        public UnityEvent OnDied => onDied;

        private void OnEnable()
        {
            if (initializeOnEnable || currentHealth <= 0)
            {
                currentHealth = Mathf.Max(1, maxHealth);
            }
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

        public void TakeDamage(int amount)
        {
            if (amount <= 0) return;
            if (Time.time < invulnerableUntil) return;
            if (currentHealth <= 0) return;

            currentHealth = Mathf.Max(0, currentHealth - amount);
            invulnerableUntil = Time.time + Mathf.Max(0f, invulnerableSeconds);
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
    }
}
