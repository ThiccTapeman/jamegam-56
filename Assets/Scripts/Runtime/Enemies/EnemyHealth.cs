using UnityEngine;
using UnityEngine.Events;
using ThiccTapeman.Mask;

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

        [Header("Audio")]
        [SerializeField] private string hurtSfxName;
        [SerializeField] private string hurtSfxLightName;
        [SerializeField] private string hurtSfxDarkName;
        [SerializeField, Min(0f)] private float hurtSfxVolume = 1f;
        [SerializeField] private string deathSfxName;
        [SerializeField] private string deathSfxLightName;
        [SerializeField] private string deathSfxDarkName;
        [SerializeField, Min(0f)] private float deathSfxVolume = 1f;
        [SerializeField] private IsInLight lightSensor;
        [SerializeField] private bool autoFindLightSensor = true;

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

            if (lightSensor == null && autoFindLightSensor)
            {
                lightSensor = GetComponentInChildren<IsInLight>();
                if (lightSensor == null)
                {
                    lightSensor = GetComponentInParent<IsInLight>();
                }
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
            PlayHurtSfx();

            if (currentHealth <= 0)
            {
                PlayDeathSfx();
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

        private void PlayHurtSfx()
        {
            string sfxName = ResolveLightBasedSfx(hurtSfxName, hurtSfxLightName, hurtSfxDarkName);
            if (string.IsNullOrWhiteSpace(sfxName)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(sfxName, transform.position, transform, Mathf.Max(0f, hurtSfxVolume));
        }

        private void PlayDeathSfx()
        {
            string sfxName = ResolveLightBasedSfx(deathSfxName, deathSfxLightName, deathSfxDarkName);
            if (string.IsNullOrWhiteSpace(sfxName)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(sfxName, transform.position, transform, Mathf.Max(0f, deathSfxVolume));
        }

        private string ResolveLightBasedSfx(string fallback, string lightName, string darkName)
        {
            if (!string.IsNullOrWhiteSpace(fallback))
            {
                return fallback;
            }

            bool lit = lightSensor != null && lightSensor.IsLit;
            if (lit && !string.IsNullOrWhiteSpace(lightName))
            {
                return lightName;
            }

            if (!lit && !string.IsNullOrWhiteSpace(darkName))
            {
                return darkName;
            }

            if (!string.IsNullOrWhiteSpace(lightName))
            {
                return lightName;
            }

            return darkName;
        }
    }
}
