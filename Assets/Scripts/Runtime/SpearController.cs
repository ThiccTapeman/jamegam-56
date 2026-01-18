
using UnityEngine;
using ThiccTapeman.Input;

namespace ThiccTapeman.Combat
{
    public class SpearManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject spearPrefab;
        [SerializeField] private GameObject visualSpear; 
        [SerializeField] private LayerMask aimLayerMask;

        [Header("Input")]
        [SerializeField] private string actionMap = "Player";
        [SerializeField] private string meleeAction = "SpearMelee";
        [SerializeField] private string throwAction = "SpearThrow";

        [Header("Melee")]
        [SerializeField] private float meleeRange = 1.2f;
        [SerializeField] private int meleeDamage = 1;
        [SerializeField] private LayerMask enemyLayer;

        [Header("Throwing")]
        [SerializeField] private float minThrowForce = 6f;
        [SerializeField] private float maxThrowForce = 18f;
        [SerializeField] private float maxChargeTime = 1.25f;
        [SerializeField] private float spearReturnTime = 10f; //failsafe

        [Header("Debug")]
        [SerializeField] private bool enableDebug = true;
        [SerializeField] private bool showMeleeGizmos = true;

        private InputManager inputManager;
        private InputItem meleeInput;
        private InputItem throwInput;

        private bool inputLoaded;
        private bool isCharging;
        private float chargeTime;
        private float startupDelay = 0.5f;
        private float startTime;

        private GameObject currentSpear;
        private Spear currentSpearScript;
        private float spearThrownTime;

        private bool showMeleeHitbox = false;
        private Vector2 lastMeleeCenter;
        private float lastMeleeRadius;
        private float meleeGizmoDisplayTime = 0.2f;
        private float meleeGizmoTimer;

        private void Awake()
        {
            inputManager = InputManager.GetInstance();
            inputManager.OnLoad += OnInputLoaded;
            startTime = Time.time;

            if (visualSpear == null)
            {
                visualSpear = GetComponentInChildren<SpriteRenderer>()?.gameObject;
                
                if (visualSpear == null && enableDebug)
                {
                    Debug.LogWarning("SpearManager: No visual spear assigned or found. Please assign the visual spear GameObject.");
                }
            }

            SetVisualSpearVisible(true);
        }

        private void OnDestroy()
        {
            if (inputManager != null)
                inputManager.OnLoad -= OnInputLoaded;
        }

        private void OnInputLoaded()
        {
            inputLoaded = true;

            meleeInput = inputManager.GetAction(actionMap, meleeAction);
            throwInput = inputManager.GetAction(actionMap, throwAction);

            if (meleeInput == null)
            {
                Debug.LogError("SpearManager: Missing SpearMelee input action.");
            }

            if (throwInput == null)
            {
                Debug.LogError("SpearManager: Missing SpearThrow input action.");
            }

            if (enableDebug)
            {
                Debug.Log("SpearManager: Input loaded successfully");
            }
        }

        private void Update()
        {
            if (!inputLoaded || meleeInput == null || throwInput == null) return;

            // Prevent input during startup period
            if (Time.time - startTime < startupDelay) return;

            // Auto-recall spear after timeout
            if (currentSpear != null && Time.time - spearThrownTime > spearReturnTime)
            {
                if (enableDebug) Debug.Log("Auto-recalling spear after timeout");
                RecallSpear();
            }

            // Update melee gizmo timer
            if (showMeleeHitbox)
            {
                meleeGizmoTimer -= Time.deltaTime;
                if (meleeGizmoTimer <= 0)
                {
                    showMeleeHitbox = false;
                }
            }

            HandleMeleeInput();
            HandleThrowInput();
        }

        private void HandleMeleeInput()
        {
            if (meleeInput.Triggered())
            {
                if (enableDebug) Debug.Log("Melee input triggered");
                PerformMelee();
            }
        }

        private void HandleThrowInput()
        {
            // If spear is already thrown, recall it instead
            if (currentSpear != null)
            {
                if (throwInput.Triggered())
                {
                    if (currentSpearScript != null && currentSpearScript.IsStuck)
                    {
                        if (enableDebug) Debug.Log("Recalling stuck spear");
                        RecallSpear();
                    }
                    else if (enableDebug)
                    {
                        Debug.Log("Spear is not stuck yet, cannot recall");
                    }
                }
                return;
            }

            // Normal throw logic when no spear is active
            if (throwInput.Triggered() && !isCharging)
            {
                if (enableDebug) Debug.Log("Starting spear charge");
                isCharging = true;
                chargeTime = 0f;
            }

            if (isCharging && throwInput.inputAction.IsPressed())
            {
                chargeTime += Time.deltaTime;
                chargeTime = Mathf.Clamp(chargeTime, 0f, maxChargeTime);
            }

            if (isCharging && !throwInput.inputAction.IsPressed())
            {
                if (enableDebug) Debug.Log($"Throwing spear with {chargeTime:F2}s charge");
                ThrowSpear();
                isCharging = false;
            }
        }

        private void PerformMelee()
        {
            // Can't melee if spear is thrown
            if (currentSpear != null)
            {
                if (enableDebug) Debug.Log("Cannot melee - spear is thrown");
                return;
            }

            Vector2 direction = GetAimDirection();
            Vector2 center = (Vector2)firePoint.position + direction * meleeRange * 0.6f;
            float radius = meleeRange * 0.5f;

            if (showMeleeGizmos)
            {
                lastMeleeCenter = center;
                lastMeleeRadius = radius;
                showMeleeHitbox = true;
                meleeGizmoTimer = meleeGizmoDisplayTime;
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyLayer);

            if (enableDebug) Debug.Log($"Melee attack hit {hits.Length} targets");

            //foreach (Collider2D hit in hits)
            //{
            //    Enemy enemy = hit.GetComponent<Enemy>();
            //    if (enemy != null)
            //    {
            //        enemy.TakeDamage(meleeDamage);
            //    }
            //}
        }

        private void ThrowSpear()
        {
            Vector2 direction = GetAimDirection();
            float percent = chargeTime / maxChargeTime;
            float force = Mathf.Lerp(minThrowForce, maxThrowForce, percent);

            if (enableDebug) Debug.Log($"Throwing spear: direction={direction}, force={force:F1}, charge%={percent:F2}");

            SetVisualSpearVisible(false);

            currentSpear = Instantiate(
                spearPrefab,
                firePoint.position,
                Quaternion.identity
            );

            currentSpearScript = currentSpear.GetComponent<Spear>();
            currentSpearScript.Throw(direction * force);
            spearThrownTime = Time.time;
        }

        private void RecallSpear()
        {
            if (currentSpear == null) return;

            if (enableDebug) Debug.Log("Recalling spear");

            SetVisualSpearVisible(true);

            Destroy(currentSpear);
            currentSpear = null;
            currentSpearScript = null;
        }

        private void SetVisualSpearVisible(bool visible)
        {
            if (visualSpear == null) return;

            visualSpear.SetActive(visible);
            
            if (enableDebug)
            {
                Debug.Log($"Visual spear set to: {(visible ? "visible" : "hidden")}");
            }
        }

        private Vector2 GetAimDirection()
        {
            Vector3 mouseWorld = inputManager.GetMouseWorldPosition(aimLayerMask);
    
            if (enableDebug) 
            {
                Debug.Log($"Mouse world pos: {mouseWorld}, Fire point: {firePoint.position}");
            }

            Vector2 dir = mouseWorld - firePoint.position;
            dir.Normalize();
    
            if (enableDebug)
            {
                Debug.Log($"Aim direction: {dir}");
            }
    
            return dir;
        }

        // GIZMOS
        private void OnDrawGizmosSelected()
        {
            if (firePoint == null) return;

            Gizmos.color = Color.yellow;
            Vector2 dir = Application.isPlaying ? GetAimDirection() : Vector2.right;
            Vector2 center = (Vector2)firePoint.position + dir * meleeRange * 0.6f;
            Gizmos.DrawWireSphere(center, meleeRange * 0.5f);

            if (showMeleeGizmos && showMeleeHitbox)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(lastMeleeCenter, lastMeleeRadius);
                
                Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
                Gizmos.DrawSphere(lastMeleeCenter, lastMeleeRadius);
            }
        }

        private void OnDrawGizmos()
        {
            if (showMeleeGizmos && showMeleeHitbox)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(lastMeleeCenter, lastMeleeRadius);
            }
        }
    }
}