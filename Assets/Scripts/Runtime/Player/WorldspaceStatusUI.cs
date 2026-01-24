using UnityEngine;
using ThiccTapeman.Movement;

namespace ThiccTapeman.Player
{
    public class WorldspaceStatusUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private MovementManager movementManager;
        [SerializeField] private Rigidbody2D playerRb;
        [SerializeField] private bool autoResolveSwimAbility = true;

        [Header("Health")]
        [SerializeField] private GameObject healthRoot;
        [SerializeField] private SpriteRenderer[] healthSlots;
        [SerializeField] private Sprite healthFullSprite;
        [SerializeField] private Sprite healthEmptySprite;
        [SerializeField, Min(0f)] private float hideHealthAfterSeconds = 0f;
        [SerializeField] private Color damageFlashColor = Color.black;
        [SerializeField, Min(0f)] private float damageFlashSeconds = 0.12f;

        [Header("Water")]
        [SerializeField] private GameObject waterRoot;
        [SerializeField] private SpriteRenderer[] waterSlots;
        [SerializeField] private Sprite waterFullSprite;
        [SerializeField] private Sprite waterEmptySprite;

        [Header("Motion")]
        [SerializeField] private float tiltAngle = 6f;
        [SerializeField] private float tiltLerpSpeed = 12f;
        [SerializeField] private float tiltVelocityThreshold = 0.1f;
        [SerializeField] private float jumpDipAmount = 0.05f;
        [SerializeField] private float jumpDipDuration = 0.18f;
        [SerializeField] private float jumpVelocityThreshold = 0.1f;
        [SerializeField] private float positionLerpSpeed = 12f;

        [Header("Debug")]
        [SerializeField] private bool logWaterState = false;

        private SwimMovementAbility swimAbility;
        private Vector3 baseLocalPosition;
        private Quaternion baseLocalRotation;
        private float jumpDipTimer;
        private bool wasRising;
        private float healthHideTimer;
        private Coroutine healthFlashRoutine;
        private Color[] healthOriginalColors;

        private bool hasResolved = false;

        private void Awake()
        {
            if (playerHealth == null)
            {
                playerHealth = GetComponentInParent<PlayerHealth>();
            }
            if (movementManager == null)
            {
                movementManager = GetComponentInParent<MovementManager>();
            }
            if (playerRb == null)
            {
                playerRb = GetComponentInParent<Rigidbody2D>();
            }

            swimAbility = movementManager.GetAbility<SwimMovementAbility>();

            baseLocalPosition = transform.localPosition;
            baseLocalRotation = transform.localRotation;
            CacheHealthColors();
        }

        private void OnEnable()
        {
            ResolveSwimAbility();

            if (playerHealth != null)
            {
                if (playerHealth.OnDamaged != null)
                {
                    playerHealth.OnDamaged.AddListener(HandleHealthChanged);
                    playerHealth.OnDamaged.AddListener(HandleDamagedFlash);
                }
                if (playerHealth.OnHealed != null)
                {
                    playerHealth.OnHealed.AddListener(HandleHealthChanged);
                }
            }

            if (swimAbility != null && swimAbility.OnUnderwaterTimeChanged != null)
            {
                swimAbility.OnUnderwaterTimeChanged.AddListener(HandleUnderwaterTimeChanged);
            }

            RefreshAll();
        }

        private void LateUpdate()
        {
            if (autoResolveSwimAbility && !hasResolved)
            {
                ResolveSwimAbility();

                if (hasResolved && swimAbility != null)
                {
                    if (swimAbility.OnUnderwaterTimeChanged != null)
                    {
                        swimAbility.OnUnderwaterTimeChanged.AddListener(HandleUnderwaterTimeChanged);
                    }
                }


            }
            ApplyMotion();
            UpdateHealthVisibilityTimer();
            UpdateWaterVisibility();
            LogWaterState();
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                if (playerHealth.OnDamaged != null)
                {
                    playerHealth.OnDamaged.RemoveListener(HandleHealthChanged);
                    playerHealth.OnDamaged.RemoveListener(HandleDamagedFlash);
                }
                if (playerHealth.OnHealed != null)
                {
                    playerHealth.OnHealed.RemoveListener(HandleHealthChanged);
                }
            }

            if (swimAbility != null && swimAbility.OnUnderwaterTimeChanged != null)
            {
                swimAbility.OnUnderwaterTimeChanged.RemoveListener(HandleUnderwaterTimeChanged);
            }
        }

        private void ResolveSwimAbility()
        {
            if (movementManager == null)
            {
                if (playerHealth != null)
                {
                    movementManager = playerHealth.GetComponentInParent<MovementManager>();
                }
                if (movementManager == null)
                {
                    movementManager = GetComponentInParent<MovementManager>();
                }
                if (movementManager == null)
                {
                    movementManager = FindFirstObjectByType<MovementManager>();
                }
            }

            if (movementManager != null)
            {
                swimAbility = movementManager.GetAbility<SwimMovementAbility>();
                if (swimAbility != null)
                {
                    if (swimAbility.IsInWater || swimAbility.IsUnderwater)
                    {
                        hasResolved = true;
                        autoResolveSwimAbility = false;
                    }
                }
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            UpdateSlots(healthSlots, healthFullSprite, healthEmptySprite, current, max);
            ShowHealthTemporarily();
        }

        private void HandleDamagedFlash(int current, int max)
        {
            ShowHealthTemporarily();
            FlashHealthDamage();
        }

        private void HandleUnderwaterTimeChanged(float current, float max)
        {
            UpdateSlots(waterSlots, waterFullSprite, waterEmptySprite, current, max);
            UpdateWaterVisibility();
        }

        private void RefreshAll()
        {
            if (playerHealth != null)
            {
                HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }

            if (swimAbility != null)
            {
                HandleUnderwaterTimeChanged(swimAbility.TimeLeftUnderWater, swimAbility.MaxUnderwaterSeconds);
            }
        }

        private void ShowHealthTemporarily()
        {
            if (hideHealthAfterSeconds <= 0f)
            {
                SetHealthVisible(true);
                return;
            }

            if (playerHealth != null && playerHealth.CurrentHealth >= playerHealth.MaxHealth)
            {
                healthHideTimer = hideHealthAfterSeconds;
            }
            else
            {
                healthHideTimer = 0f;
            }
            SetHealthVisible(true);
        }

        private void UpdateHealthVisibilityTimer()
        {
            if (hideHealthAfterSeconds <= 0f) return;

            if (healthHideTimer > 0f)
            {
                healthHideTimer = Mathf.Max(0f, healthHideTimer - Time.deltaTime);
                if (healthHideTimer <= 0f)
                {
                    SetHealthVisible(false);
                }
            }
        }

        private void CacheHealthColors()
        {
            if (healthSlots == null || healthSlots.Length == 0)
            {
                healthOriginalColors = null;
                return;
            }

            healthOriginalColors = new Color[healthSlots.Length];
            for (int i = 0; i < healthSlots.Length; i++)
            {
                healthOriginalColors[i] = healthSlots[i] != null ? healthSlots[i].color : Color.white;
            }
        }

        private void FlashHealthDamage()
        {
            if (healthSlots == null || healthSlots.Length == 0) return;
            if (damageFlashSeconds <= 0f) return;

            if (healthFlashRoutine != null)
            {
                StopCoroutine(healthFlashRoutine);
            }
            healthFlashRoutine = StartCoroutine(HealthFlashRoutine());
        }

        private System.Collections.IEnumerator HealthFlashRoutine()
        {
            if (healthOriginalColors == null || healthOriginalColors.Length != healthSlots.Length)
            {
                CacheHealthColors();
            }

            for (int i = 0; i < healthSlots.Length; i++)
            {
                if (healthSlots[i] != null)
                {
                    healthSlots[i].color = damageFlashColor;
                }
            }

            float elapsed = 0f;
            while (elapsed < damageFlashSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / damageFlashSeconds);
                for (int i = 0; i < healthSlots.Length; i++)
                {
                    var renderer = healthSlots[i];
                    if (renderer == null) continue;
                    Color start = damageFlashColor;
                    Color end = healthOriginalColors != null && i < healthOriginalColors.Length ? healthOriginalColors[i] : Color.white;
                    renderer.color = Color.Lerp(start, end, t);
                }
                yield return null;
            }

            for (int i = 0; i < healthSlots.Length; i++)
            {
                if (healthSlots[i] == null) continue;
                Color target = healthOriginalColors != null && i < healthOriginalColors.Length ? healthOriginalColors[i] : Color.white;
                healthSlots[i].color = target;
            }
        }

        private void UpdateWaterVisibility()
        {
            if (swimAbility == null) return;
            bool hide = !swimAbility.IsInWater &&
                        Mathf.Approximately(swimAbility.TimeLeftUnderWater, swimAbility.MaxUnderwaterSeconds);
            SetWaterVisible(!hide);
        }

        private void SetWaterVisible(bool visible)
        {
            if (waterRoot != null)
            {
                if (waterRoot.activeSelf != visible)
                {
                    waterRoot.SetActive(visible);
                }
                return;
            }

            if (waterSlots == null) return;
            for (int i = 0; i < waterSlots.Length; i++)
            {
                if (waterSlots[i] != null)
                {
                    waterSlots[i].enabled = visible;
                }
            }
        }

        private void UpdateSlots(SpriteRenderer[] slots, Sprite fullSprite, Sprite emptySprite, float current, float max)
        {
            if (slots == null || slots.Length == 0) return;
            if (max <= 0f)
            {
                SetSlots(slots, fullSprite, emptySprite, 0);
                return;
            }

            float ratio = Mathf.Clamp01(current / max);
            int filled = Mathf.CeilToInt(ratio * slots.Length);
            SetSlots(slots, fullSprite, emptySprite, filled);
        }

        private void SetSlots(SpriteRenderer[] slots, Sprite fullSprite, Sprite emptySprite, int filledCount)
        {
            if (slots == null) return;
            filledCount = Mathf.Clamp(filledCount, 0, slots.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                var renderer = slots[i];
                if (renderer == null) continue;
                bool filled = i < filledCount;
                Sprite sprite = filled ? fullSprite : emptySprite;
                renderer.sprite = sprite;
                renderer.enabled = sprite != null;
            }
        }

        private void SetHealthVisible(bool visible)
        {
            if (healthRoot != null)
            {
                if (healthRoot.activeSelf != visible)
                {
                    healthRoot.SetActive(visible);
                }
                return;
            }

            if (healthSlots == null) return;
            for (int i = 0; i < healthSlots.Length; i++)
            {
                if (healthSlots[i] != null)
                {
                    healthSlots[i].enabled = visible && healthSlots[i].sprite != null;
                }
            }
        }

        private void ApplyMotion()
        {
            if (playerRb == null)
            {
                transform.localPosition = baseLocalPosition;
                transform.localRotation = baseLocalRotation;
                return;
            }

            float vx = playerRb.linearVelocity.x;
            float targetTilt = 0f;
            if (Mathf.Abs(vx) >= tiltVelocityThreshold)
            {
                targetTilt = Mathf.Sign(vx) * tiltAngle;
            }

            float tiltT = 1f - Mathf.Exp(-tiltLerpSpeed * Time.deltaTime);
            Quaternion targetRot = baseLocalRotation * Quaternion.Euler(0f, 0f, targetTilt);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, tiltT);

            bool rising = playerRb.linearVelocity.y > jumpVelocityThreshold;
            if (rising && !wasRising)
            {
                jumpDipTimer = 0f;
            }
            wasRising = rising;

            Vector3 pos = baseLocalPosition;
            if (jumpDipAmount > 0f && jumpDipDuration > 0f)
            {
                if (jumpDipTimer < jumpDipDuration)
                {
                    jumpDipTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(jumpDipTimer / jumpDipDuration);
                    float dip = -jumpDipAmount * Mathf.Sin(t * Mathf.PI);
                    pos.y += dip;
                }
            }
            float posT = 1f - Mathf.Exp(-positionLerpSpeed * Time.deltaTime);
            transform.localPosition = Vector3.Lerp(transform.localPosition, pos, posT);
        }

        private void LogWaterState()
        {
            if (!logWaterState || swimAbility == null) return;
            Debug.Log($"WorldspaceStatusUI: InWater={swimAbility.IsInWater} Underwater={swimAbility.IsUnderwater} TimeLeft={swimAbility.TimeLeftUnderWater:F2}/{swimAbility.MaxUnderwaterSeconds:F2}", this);
        }
    }
}
