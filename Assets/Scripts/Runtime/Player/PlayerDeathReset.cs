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

        private void Awake()
        {
            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>();
            }
        }

        private void OnEnable()
        {
            if (useLevelManagerSingleton && levelManager == null)
            {
                levelManager = LevelManager.GetInstance();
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
        }

        private void HandleDied()
        {
            if (useLevelManagerSingleton && levelManager == null)
            {
                levelManager = LevelManager.GetInstance();
            }

            if (levelManager != null)
            {
                levelManager.ResetLevel();
            }
        }
    }
}
