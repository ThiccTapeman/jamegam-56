using UnityEngine;
using UnityEngine.Audio;

namespace ThiccTapeman.Movement
{
    public class WaterDetector : MonoBehaviour
    {
        [SerializeField] private LayerMask waterLayer;
        [SerializeField] private PlayerParticleManager particleManager;

        [Header("Audio")]
        [SerializeField] private AudioMixerGroup lowpassMixerGroup;
        [SerializeField] private string lowpassParam = "LowpassCutoff";
        [SerializeField] private float inWaterCutoff = 800f;
        [SerializeField] private float outOfWaterCutoff = 22000f;
        [SerializeField, Min(0f)] private float filterFadeSeconds = 0.2f;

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
            if (waterContacts == 1)
            {
                FadeLowpass(true);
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
            if (waterContacts == 0)
            {
                FadeLowpass(false);
            }
        }

        private bool IsWater(Collider2D other)
        {
            return (waterLayer.value & (1 << other.gameObject.layer)) != 0;
        }

        private void FadeLowpass(bool inWater)
        {
            if (lowpassMixerGroup == null) return;
            if (SoundManager.Instance == null) return;
            float target = inWater ? inWaterCutoff : outOfWaterCutoff;
            SoundManager.Instance.FadeMixerFilter(lowpassMixerGroup, lowpassParam, target, filterFadeSeconds);
        }
    }
}
