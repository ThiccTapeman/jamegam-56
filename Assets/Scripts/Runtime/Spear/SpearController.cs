using UnityEngine;
using System.Collections.Generic;
using ThiccTapeman.Enemies;
using ThiccTapeman.Input;
using ThiccTapeman.Movement;

namespace ThiccTapeman.Combat
{
    public class SpearManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject spearPrefab;
        [SerializeField] private GameObject visualSpear;
        [SerializeField] private LayerMask aimLayerMask;
        [SerializeField] private bool useVisualSpearObject = false;

        [Header("Input")]
        [SerializeField] private string actionMap = "Player";
        [SerializeField] private string meleeAction = "SpearMelee";
        [SerializeField] private string throwAction = "SpearThrow";

        [Header("Melee")]
        [SerializeField] private float meleeRange = 1.2f;
        [SerializeField] private int meleeDamage = 1;
        [SerializeField] private LayerMask enemyLayer;

        [Header("Throwing")]
        [SerializeField] private float minThrowForce = 20f;
        [SerializeField] private float maxThrowForce = 30f;
        [SerializeField] private float maxChargeTime = 1.25f;
        [SerializeField] private float spearReturnTime = 50f; //failsafe
        
        [Header("Audio")]
        [SerializeField] private string throwSfxName;
        [SerializeField, Min(0f)] private float throwSfxVolume = 1f;

        [Header("Trajectory Indicator")]
        [SerializeField] private LineRenderer trajectoryLine;
        [SerializeField] private int trajectoryPoints = 30;
        [SerializeField] private float trajectoryTimeStep = 0.1f;
        [SerializeField] private Color trajectoryColor = Color.white;
        [SerializeField] private float trajectoryWidth = 0.05f;
        [SerializeField] private float trajectoryAccuracy = 0.95f;

        [Header("Animation")]
        [SerializeField] private AnimationManager animationManagerOverride;
        [SerializeField] private string meleeAttackTrigger = "MeleeAttack";
        [SerializeField] private string isAimingSpearBool = "IsAimingSpear";
        [SerializeField] private float minAimAngle = -60f;
        [SerializeField] private float maxAimAngle = 60f;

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
        private AnimationManager animationManager;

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

            if (animationManagerOverride != null)
            {
                animationManager = animationManagerOverride;
            }
            else
            {
                animationManager = GetComponentInParent<AnimationManager>();
                if (animationManager == null)
                {
                    animationManager = GetComponentInChildren<AnimationManager>();
                }
            }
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

            // Auto-recall spear after timeout ONLY if it's not stuck or already returning
            if (currentSpear != null && Time.time - spearThrownTime > spearReturnTime)
            {
                if (currentSpearScript != null && !currentSpearScript.IsStuck && !currentSpearScript.IsReturning)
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
            UpdateAimAnimation();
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
                Vector2 direction = ClampAimDirection(GetAimDirection());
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
            const int subcastsPerStep = 4;

            // Simulate physics for trajectory points
            for (int i = 0; i < trajectoryPoints; i++)
            {
                trajectoryLine.SetPosition(i, currentPos);

                currentVel += Physics2D.gravity * trajectoryTimeStep;

                Vector3 step = (Vector3)currentVel * trajectoryTimeStep;
                Vector3 stepStart = currentPos;
                Vector3 stepEnd = currentPos + step;

                bool hitSomething = false;
                for (int s = 1; s <= subcastsPerStep; s++)
                {
                    float t0 = (s - 1) / (float)subcastsPerStep;
                    float t1 = s / (float)subcastsPerStep;
                    Vector3 segStart = Vector3.Lerp(stepStart, stepEnd, t0);
                    Vector3 segEnd = Vector3.Lerp(stepStart, stepEnd, t1);
                    Vector2 segDir = (segEnd - segStart);
                    float segDist = segDir.magnitude;
                    if (segDist <= 0.0001f) continue;

                    RaycastHit2D hit = Physics2D.Raycast(segStart, segDir.normalized, segDist, ~aimLayerMask);
                    if (hit.collider != null)
                    {
                        int startFill = Mathf.Min(i + 1, trajectoryPoints - 1);
                        for (int j = startFill; j < trajectoryPoints; j++)
                        {
                            trajectoryLine.SetPosition(j, hit.point);
                        }
                        currentPos = hit.point;
                        hitSomething = true;
                        break;
                    }
                }

                if (hitSomething) break;

                currentPos = stepEnd;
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
                    else if (currentSpearScript != null && currentSpearScript.IsReturning)
                    {
                        if (enableDebug) Debug.Log("Spear already returning");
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

            TriggerMeleeAnimation();
            Vector2 direction = ClampAimDirection(GetAimDirection());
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

            if (hits == null || hits.Length == 0) return;

            HashSet<EnemyHealth> damaged = new HashSet<EnemyHealth>();
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null) continue;

                EnemyHealth enemyHealth = hit.GetComponentInParent<EnemyHealth>();
                if (enemyHealth == null || !damaged.Add(enemyHealth)) continue;

                enemyHealth.TakeDamage(meleeDamage);
            }
        }

        private void ThrowSpear()
        {
            Vector2 direction = ClampAimDirection(GetAimDirection());
            float percent = chargeTime / maxChargeTime;
            float force = Mathf.Lerp(minThrowForce, maxThrowForce, percent);

            if (enableDebug) Debug.Log($"Throwing spear: direction={direction}, force={force:F1}, charge%={percent:F2}");

            SetVisualSpearVisible(false);
            PlaySfx(throwSfxName, throwSfxVolume);

            currentSpear = Instantiate(
                spearPrefab,
                firePoint.position,
                Quaternion.identity
            );

            currentSpearScript = currentSpear.GetComponent<Spear>();
            if (currentSpearScript != null)
            {
                currentSpearScript.OnReturned = HandleSpearReturned;
            }
            currentSpearScript.Throw(direction * force);
            spearThrownTime = Time.time;
        }

        private void PlaySfx(string sfxName, float volume)
        {
            if (string.IsNullOrWhiteSpace(sfxName)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(sfxName, firePoint.position, null, Mathf.Max(0f, volume));
        }

        private void UpdateAimAnimation()
        {
            if (animationManager == null || string.IsNullOrWhiteSpace(isAimingSpearBool))
            {
                return;
            }

            animationManager.SetBool(isAimingSpearBool, isCharging);
            animationManager.SetSpearHeldVisible(currentSpear == null);

            if (isCharging)
            {
                float percent = maxChargeTime > 0f ? chargeTime / maxChargeTime : 0f;
                Vector2 aimDir = GetAimDirection(false);
                aimDir = ClampAimDirection(aimDir);
                animationManager.SetSpearAim(true, percent, aimDir);
            }
            else
            {
                animationManager.SetSpearAim(false, 0f, Vector2.right);
            }
        }

        private void TriggerMeleeAnimation()
        {
            if (animationManager == null || string.IsNullOrWhiteSpace(meleeAttackTrigger))
            {
                return;
            }

            animationManager.SetTrigger(meleeAttackTrigger);
        }

        private void RecallSpear()
        {
            if (currentSpear == null) return;

            if (enableDebug) Debug.Log("Recalling spear");

            SetVisualSpearVisible(false);

            if (currentSpearScript != null && !currentSpearScript.IsReturning)
            {
                currentSpearScript.BeginRecall(firePoint);
            }
            else if (currentSpearScript == null)
            {
                Destroy(currentSpear);
                currentSpear = null;
                currentSpearScript = null;
                SetVisualSpearVisible(true);
            }
        }

        public void RecallIfCurrent(Spear spear)
        {
            if (spear == null) return;
            if (currentSpearScript != spear) return;
            if (currentSpearScript != null && currentSpearScript.IsReturning) return;
            RecallSpear();
        }

        private void HandleSpearReturned(Spear spear)
        {
            if (spear == null) return;

            if (enableDebug) Debug.Log("Spear returned to player");

            if (currentSpear == spear.gameObject)
            {
                Destroy(currentSpear);
                currentSpear = null;
                currentSpearScript = null;
            }

            SetVisualSpearVisible(true);
        }

        private void SetVisualSpearVisible(bool visible)
        {
            if (animationManager != null)
            {
                animationManager.SetSpearHeldVisible(visible);
                if (!useVisualSpearObject)
                {
                    return;
                }
            }

            if (visualSpear == null) return;

            visualSpear.SetActive(visible);

            if (enableDebug)
            {
                Debug.Log($"Visual spear set to: {(visible ? "visible" : "hidden")}");
            }
        }

        private Vector2 GetAimDirection(bool log = true)
        {
            Vector3 mouseWorld = inputManager.GetMouseWorldPosition(aimLayerMask);

            if (enableDebug && log)
            {
                Debug.Log($"Mouse world pos: {mouseWorld}, Fire point: {firePoint.position}");
            }

            Vector2 dir = mouseWorld - firePoint.position;
            dir.Normalize();

            if (enableDebug && log)
            {
                Debug.Log($"Aim direction: {dir}");
            }

            return dir;
        }

        private Vector2 ClampAimDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f)
            {
                return direction;
            }

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float center = animationManager != null && animationManager.FacingSign < 0f ? 180f : 0f;
            float delta = Mathf.DeltaAngle(center, angle);
            delta = Mathf.Clamp(delta, minAimAngle, maxAimAngle);
            float rad = (center + delta) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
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
