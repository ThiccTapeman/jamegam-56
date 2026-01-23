using UnityEngine;

namespace ThiccTapeman.Player
{
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerHurtSfxManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerHealth health;

        [Header("SFX")]
        [SerializeField] private string hurtSfxName;
        [SerializeField, Min(0f)] private float sfxVolume = 1f;
        [SerializeField] private bool followPlayer = false;

        private void Reset()
        {
            health = GetComponent<PlayerHealth>();
        }

        private void OnEnable()
        {
            if (health == null)
            {
                health = GetComponent<PlayerHealth>();
            }

            if (health != null && health.OnDamaged != null)
            {
                health.OnDamaged.AddListener(HandleDamaged);
            }
        }

        private void OnDisable()
        {
            if (health != null && health.OnDamaged != null)
            {
                health.OnDamaged.RemoveListener(HandleDamaged);
            }
        }

        private void HandleDamaged(int currentHealth, int maxHealth)
        {
            if (string.IsNullOrWhiteSpace(hurtSfxName)) return;
            if (SoundManager.Instance == null) return;

            var follow = followPlayer ? transform : null;
            SoundManager.Instance.PlaySfx(hurtSfxName, transform.position, follow, sfxVolume);
        }
    }
}
