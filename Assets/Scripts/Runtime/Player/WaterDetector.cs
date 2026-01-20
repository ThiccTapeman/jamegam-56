using UnityEngine;

namespace ThiccTapeman.Movement
{
    public class WaterDetector : MonoBehaviour
    {
        [SerializeField] private LayerMask waterLayer;
        [SerializeField] private PlayerParticleManager particleManager;

        private int waterContacts;

        private void Awake()
        {
            if (particleManager == null)
            {
                particleManager = GetComponentInChildren<PlayerParticleManager>();
                if (particleManager == null)
                {
                    particleManager = GetComponent<PlayerParticleManager>();
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsWater(other)) return;
            waterContacts++;
            if (particleManager != null)
            {
                particleManager.SetInWater(waterContacts > 0);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!IsWater(other)) return;
            waterContacts = Mathf.Max(0, waterContacts - 1);
            if (particleManager != null)
            {
                particleManager.SetInWater(waterContacts > 0);
            }
        }

        private bool IsWater(Collider2D other)
        {
            return (waterLayer.value & (1 << other.gameObject.layer)) != 0;
        }
    }
}
