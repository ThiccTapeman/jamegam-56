using UnityEngine;
using ThiccTapeman.LevelSystem;

namespace ThiccTapeman.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerDeathReset : MonoBehaviour
    {
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private LevelManager levelManager;
        [SerializeField] private bool useLevelManagerSingleton = true;
        [SerializeField] private int respawnHealth = 5;
        [SerializeField] private string fallbackDeathReason = "Unknown";
        [SerializeField] private bool restartMusicOnDeath = true;
        [SerializeField] private string deathSfxName;
        [SerializeField, Min(0f)] private float deathSfxVolume = 1f;

        private Vector3 sceneLoadPosition;
        private Quaternion sceneLoadRotation;

        private void Awake()
        {
            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>();
            }

            sceneLoadPosition = transform.position;
            sceneLoadRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (useLevelManagerSingleton && levelManager == null)
            {
                levelManager = LevelManager.GetInstance();
            }

            if (levelManager != null)
            {
                levelManager.OnCheckpoint += HandleCheckpoint;
            }

            if (playerHealth != null && playerHealth.OnDied != null)
            {
                playerHealth.OnDied.AddListener(HandleDied);
            }
        }

        private void OnDisable()
        {
            if (playerHealth != null && playerHealth.OnDied != null)
            {
                playerHealth.OnDied.RemoveListener(HandleDied);
            }

            if (levelManager != null)
            {
                levelManager.OnCheckpoint -= HandleCheckpoint;
            }
        }

        private void HandleDied()
        {
            if (useLevelManagerSingleton && levelManager == null)
            {
                levelManager = LevelManager.GetInstance();
            }

            string reason = !string.IsNullOrWhiteSpace(playerHealth != null ? playerHealth.LastDamageReason : null)
                ? playerHealth.LastDamageReason
                : fallbackDeathReason;

            if (levelManager != null)
            {
                levelManager.Died(reason);
            }

            if (restartMusicOnDeath)
            {
                DynamicMusic.GetInstance()?.RestartAfterDeath();
            }

            PlayDeathSfx();
            RespawnPlayer();

            if (levelManager != null)
            {
                levelManager.ResetLevel();
            }
        }

        private void HandleCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint == null) return;
            sceneLoadPosition = checkpoint.transform.position;
            sceneLoadRotation = checkpoint.transform.rotation;
        }

        private void RespawnPlayer()
        {
            Transform respawnTransform = levelManager != null && levelManager.CurrentCheckpoint != null
                ? levelManager.CurrentCheckpoint.transform
                : null;

            if (respawnTransform != null)
            {
                transform.SetPositionAndRotation(respawnTransform.position, respawnTransform.rotation);
            }
            else
            {
                transform.SetPositionAndRotation(sceneLoadPosition, sceneLoadRotation);
            }

            if (playerHealth != null)
            {
                int targetHealth = Mathf.Max(1, respawnHealth);
                playerHealth.SetMaxHealth(targetHealth, true);
            }

            var body2D = GetComponent<Rigidbody2D>();
            if (body2D != null)
            {
                body2D.linearVelocity = Vector2.zero;
                body2D.angularVelocity = 0f;
            }

            var body3D = GetComponent<Rigidbody>();
            if (body3D != null)
            {
                body3D.linearVelocity = Vector3.zero;
                body3D.angularVelocity = Vector3.zero;
            }
        }

        private void PlayDeathSfx()
        {
            if (string.IsNullOrWhiteSpace(deathSfxName)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(deathSfxName, transform.position, transform, Mathf.Max(0f, deathSfxVolume));
        }
    }
}
