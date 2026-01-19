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

        [Header("Trajectory Indicator")]
        [SerializeField] private LineRenderer trajectoryLine;
        [SerializeField] private int trajectoryPoints = 30;
        [SerializeField] private float trajectoryTimeStep = 0.1f;
        [SerializeField] private Color trajectoryColor = Color.white;
        [SerializeField] private float trajectoryWidth = 0.05f;
        [SerializeField] private float trajectoryAccuracy = 0.95f;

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

        private Material trajectoryMaterial;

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

            SetupTrajectoryLine();
            SetVisualSpearVisible(true);
        }

        private void SetupTrajectoryLine()
        {
            if (trajectoryLine == null)
            {
                GameObject trajectoryObj = new GameObject("TrajectoryLine");
                trajectoryObj.transform.SetParent(transform);
                trajectoryLine = trajectoryObj.AddComponent<LineRenderer>();
            }

            trajectoryMaterial = new Material(Shader.Find("Sprites/Default"));
            trajectoryMaterial.color = trajectoryColor;
            
            trajectoryLine.material = trajectoryMaterial;
            trajectoryLine.startWidth = trajectoryWidth;
            trajectoryLine.endWidth = trajectoryWidth;
            trajectoryLine.positionCount = trajectoryPoints;
            trajectoryLine.useWorldSpace = true;
            trajectoryLine.enabled = false;
        }

        private void OnDestroy()
        {
            if (inputManager != null)
                inputManager.OnLoad -= OnInputLoaded;
                
            if (trajectoryMaterial != null)
                DestroyImmediate(trajectoryMaterial);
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

            if (Time.time - startTime < startupDelay) return;

            // Auto-recall spear after timeout ONLY if it's not stuck
            if (currentSpear != null && Time.time - spearThrownTime > spearReturnTime)
            {
                if (currentSpearScript != null && !currentSpearScript.IsStuck)
                {
                    if (enableDebug) Debug.Log("Auto-recalling spear after timeout (not stuck)");
                    RecallSpear();
                }
                else if (enableDebug && currentSpearScript != null && currentSpearScript.IsStuck)
                {
                    Debug.Log("Spear is stuck, not auto-recalling");
                }
            }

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
            UpdateTrajectoryLine();
        }

        private void UpdateTrajectoryLine()
        {
            if (currentSpear != null)
            {
                trajectoryLine.enabled = false;
                return;
            }

            if (isCharging)
            {
                trajectoryLine.enabled = true;
                Vector2 direction = GetAimDirection();
                float percent = chargeTime / maxChargeTime;
                float force = Mathf.Lerp(minThrowForce, maxThrowForce, percent);
                
                Color currentColor = Color.Lerp(Color.white, Color.red, percent);
                trajectoryMaterial.color = currentColor;
                
                // Apply accuracy multiplier to match actual spear physics
                DrawTrajectory(direction * force * trajectoryAccuracy);
            }
            else
            {
                trajectoryLine.enabled = false;
            }
        }

        private void DrawTrajectory(Vector2 velocity)
        {
            Vector3 startPos = firePoint.position;
            Vector3 currentPos = startPos;
            Vector2 currentVel = velocity; 
    
            // Simulate physics for trajectory points
            for (int i = 0; i < trajectoryPoints; i++)
            {
                trajectoryLine.SetPosition(i, currentPos);
        
                currentVel += Physics2D.gravity * trajectoryTimeStep;
        
                currentPos += (Vector3)currentVel * trajectoryTimeStep; 
        
                //this isnt working idk why
                RaycastHit2D hit = Physics2D.Raycast(trajectoryLine.GetPosition(i), currentVel.normalized, 
                    currentVel.magnitude * trajectoryTimeStep, ~aimLayerMask);
        
                if (hit.collider != null)
                {
                    for (int j = i + 1; j < trajectoryPoints; j++)
                    {
                        trajectoryLine.SetPosition(j, hit.point);
                    }
                    break;
                }
            }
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