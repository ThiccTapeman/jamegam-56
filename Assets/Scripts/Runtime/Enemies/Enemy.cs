using System.Collections.Generic;
using UnityEngine;
using ThiccTapeman;
using ThiccTapeman.LevelSystem;

namespace ThiccTapeman.Enemies
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Enemy : MonoBehaviour
    {
        public enum EnemyType
        {
            Weak,
            Ranged,
            AirRanged
        }

        private enum EnemyState
        {
            Idle,
            Walking,
            Attacking,
            Falling,
            Alerted,
            Fleeing,
            Dead
        }

        private enum WeakPatternState
        {
            Approach,
            BackOff,
            Hold
        }

        [Header("Type")]
        [SerializeField] private EnemyType enemyType = EnemyType.Weak;

        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private bool autoFindPlayer = true;
        [SerializeField] private string playerTag = "Player";

        [Header("Sight")]
        [SerializeField] private float viewRange = 7f;
        [SerializeField] private LayerMask sightBlockers;
        [SerializeField] private float alertRadius = 8f;
        [SerializeField] private float alertMemorySeconds = 2f;
        [SerializeField] private float alertIntervalSeconds = 0.5f;

        [Header("Flee")]
        [SerializeField] private bool fleeWhenLowHealth = false;
        [SerializeField] private int fleeHealthThreshold = 1;

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 2f;
        [SerializeField] private float chaseSpeed = 3f;
        [SerializeField] private float stoppingDistance = 1.2f;
        [SerializeField] private float weakBackoffDistance = 1f;
        [SerializeField] private float weakAttackInterval = 0.8f;
        [SerializeField] private float returnPointReachDistance = 0.3f;

        [Header("Melee")]
        [SerializeField] private bool useMeleeAttack = true;
        [SerializeField] private bool allowMeleeForRanged = true;
        [SerializeField] private int meleeDamage = 1;
        [SerializeField] private string playerDamageReason = "Enemy";
        [SerializeField] private float meleeRange = 1f;
        [SerializeField] private float meleeCooldown = 0.8f;
        [SerializeField] private Vector2 meleeOffset = new Vector2(0.5f, 0f);
        [SerializeField] private LayerMask meleeTargets;
        [SerializeField] private bool damageEnemies = false;

        [Header("Patrol")]
        [SerializeField] private Curve patrolCurve = new();
        [SerializeField] private bool patrolWorldSpace = true;
        [SerializeField] private float patrolPointReachDistance = 0.2f;
        [SerializeField] private bool patrolLoop = true;

        [Header("Grounding")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.1f);
        [SerializeField] private float groundCheckDistance = 0.2f;

        [Header("Ranged")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private Rigidbody2D projectilePrefab;
        [SerializeField] private float attackRange = 8f;
        [SerializeField] private float fireCooldown = 1.2f;
        [SerializeField] private float projectileSpeed = 12f;
        [SerializeField] private bool preferHighArc;
        [SerializeField] private bool avoidEdges = true;
        [SerializeField] private Vector2 edgeCheckOffset = new Vector2(0.5f, 0.1f);
        [SerializeField] private float edgeCheckForwardOffset = 0.3f;
        [SerializeField] private float edgeCheckDistance = 1f;
        [SerializeField] private float jumpVelocity = 6f;
        [SerializeField] private float maxJumpHeight = 2f;
        [SerializeField] private float wallCheckDistance = 0.4f;
        [SerializeField] private float wallCheckHeightOffset = 0.1f;
        [SerializeField] private float wallCheckForwardOffset = 0.2f;
        [SerializeField] private float jumpCooldownSeconds = 0.2f;

        [Header("Air")]
        [SerializeField] private float airMoveSpeed = 3f;
        [SerializeField] private float airRangeBuffer = 0.5f;

        [Header("Audio")]
        [SerializeField] private string moveLoopSfxName;
        [SerializeField] private string moveLoopSfxLightName;
        [SerializeField] private string moveLoopSfxDarkName;
        [SerializeField, Min(0f)] private float moveLoopSfxVolume = 1f;
        [SerializeField] private float moveLoopSpeedThreshold = 0.05f;
        [SerializeField] private ThiccTapeman.Mask.IsInLight lightSensor;
        [SerializeField] private bool autoFindLightSensor = true;

        [Header("Debug")]
        [SerializeField] private bool drawStateLabel = true;
        [SerializeField] private Color viewColor = new Color(1f, 0.5f, 0f, 0.3f);
        [SerializeField] private Color alertColor = new Color(1f, 0.1f, 0.1f, 0.3f);
        [SerializeField] private Color attackColor = new Color(0.2f, 0.9f, 1f, 0.3f);

        private readonly List<Vector3> patrolPoints = new();
        private int patrolIndex;
        private int patrolDirection = 1;

        private Rigidbody2D rb;
        private Collider2D rbCollider;
        private EnemyHealth health;
        private EnemyState currentState = EnemyState.Idle;
        private WeakPatternState weakPatternState = WeakPatternState.Approach;
        private bool isAlerted;
        private bool returningToStart;
        private Vector3 spawnPosition;
        private float lastSeenTime;
        private float lastFireTime;
        private float lastAlertTime = -999f;
        private float lastJumpTime = -999f;
        private float lastWeakAttackTime = -999f;
        private float lastMeleeTime = -999f;
        private float lastMoveDir = 1f;
        private bool isDead;
        private AudioSource moveLoopSource;
        private Quaternion spawnRotation;
        private LevelManager levelManager;

        public EnemyType Type => enemyType;
        public bool IsAirEnemy => enemyType == EnemyType.AirRanged;
        public float LastMoveDir => lastMoveDir;
        public Transform Target => target;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rbCollider = GetComponent<Collider2D>();
            health = GetComponentInChildren<EnemyHealth>();
            RefreshPatrolPath();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void OnEnable()
        {
            EnemyManager.GetInstance().Register(this);
            isDead = false;
            if (levelManager == null)
            {
                levelManager = LevelManager.GetInstance();
            }
            if (levelManager != null)
            {
                levelManager.OnReset += HandleLevelReset;
            }
            if (lightSensor == null && autoFindLightSensor)
            {
                lightSensor = GetComponentInChildren<ThiccTapeman.Mask.IsInLight>();
                if (lightSensor == null)
                {
                    lightSensor = GetComponentInParent<ThiccTapeman.Mask.IsInLight>();
                }
            }
            if (rbCollider != null)
            {
                rbCollider.enabled = true;
            }
            if (health != null)
            {
                health.OnDied.AddListener(SetDead);
            }
        }

        private void OnDisable()
        {
            if (EnemyManager.Instance != null)
            {
                EnemyManager.Instance.Unregister(this);
            }
            if (health != null)
            {
                health.OnDied.RemoveListener(SetDead);
            }
            if (levelManager != null)
            {
                levelManager.OnReset -= HandleLevelReset;
            }
            StopMoveLoop();
        }

        private void Update()
        {
            if (IsDeadOrDying())
            {
                return;
            }

            if (autoFindPlayer && target == null)
            {
                GameObject playerObj = GameObject.FindWithTag(playerTag);
                if (playerObj != null) target = playerObj.transform;
            }

            bool canSeePlayer = CanSeeTarget();
            if (canSeePlayer)
            {
                lastSeenTime = Time.time;
                isAlerted = true;
                returningToStart = false;

                float interval = Mathf.Max(0f, alertIntervalSeconds);
                if (Time.time - lastAlertTime >= interval)
                {
                    lastAlertTime = Time.time;
                    if (EnemyManager.Instance != null)
                    {
                        EnemyManager.Instance.AlertNearby(transform.position, alertRadius, target, this);
                    }
                }
            }
            else if (isAlerted && Time.time - lastSeenTime > alertMemorySeconds)
            {
                isAlerted = false;
                returningToStart = true;
            }

            bool hasTarget = target != null && (canSeePlayer || isAlerted);
            bool shouldFlee = ShouldFlee(hasTarget);
            UpdateMovement(canSeePlayer, shouldFlee);
            UpdateState(canSeePlayer, shouldFlee);
            UpdateMoveLoopSfx();
        }

        public void ReceiveAlert(Transform newTarget)
        {
            if (isDead) return;
            if (newTarget != null)
            {
                target = newTarget;
            }

            isAlerted = true;
            lastSeenTime = Time.time;
            returningToStart = false;
        }

        private void UpdateMovement(bool canSeePlayer, bool shouldFlee)
        {
            if (isDead) return;
            if (enemyType == EnemyType.AirRanged)
            {
                UpdateAirMovement(canSeePlayer, shouldFlee);
                return;
            }

            Vector2 velocity = rb.linearVelocity;
            float targetSpeed = 0f;
            float moveDir = 0f;
            bool hasTarget = target != null && (canSeePlayer || isAlerted);

            if (returningToStart && !hasTarget)
            {
                float dx = spawnPosition.x - transform.position.x;
                float dist = Mathf.Abs(dx);
                if (dist <= returnPointReachDistance)
                {
                    returningToStart = false;
                    targetSpeed = 0f;
                }
                else
                {
                    moveDir = GetDirectionToTarget(dx);
                    targetSpeed = chaseSpeed;
                }
            }
            else if (hasTarget)
            {
                float dx = target.position.x - transform.position.x;
                float dirToTarget = GetDirectionToTarget(dx);
                float dist = Mathf.Abs(dx);
                bool inAttackRange = dist <= attackRange;
                if (shouldFlee)
                {
                    moveDir = -dirToTarget;
                    targetSpeed = chaseSpeed;
                }
                else if (enemyType == EnemyType.Ranged)
                {
                    moveDir = dirToTarget;
                    if (inAttackRange)
                    {
                        targetSpeed = 0f;
                        TryFire();
                    }
                    else
                    {
                        targetSpeed = chaseSpeed;
                    }
                }
                else
                {
                    UpdateWeakPattern(dist, dirToTarget, ref moveDir, ref targetSpeed);
                }

                if (useMeleeAttack && enemyType != EnemyType.AirRanged)
                {
                    bool canMelee = enemyType == EnemyType.Weak || (enemyType == EnemyType.Ranged && allowMeleeForRanged);
                    if (canMelee && dist <= meleeRange)
                    {
                        TryMeleeAttack();
                    }
                }
            }
            else if (patrolPoints.Count > 0)
            {
                Vector3 patrolTarget = patrolPoints[patrolIndex];
                float dx = patrolTarget.x - transform.position.x;
                moveDir = GetDirectionToTarget(dx);
                targetSpeed = moveSpeed;

                float dist = Vector2.Distance(transform.position, patrolTarget);
                if (dist <= patrolPointReachDistance)
                {
                    AdvancePatrol();
                }
            }
            else
            {
                targetSpeed = 0f;
            }

            if (enemyType == EnemyType.Ranged && avoidEdges && targetSpeed > 0f && groundLayer.value != 0)
            {
                if (!HasGroundAhead(moveDir))
                {
                    targetSpeed = 0f;
                }
            }

            if ((enemyType == EnemyType.Ranged || enemyType == EnemyType.Weak) && targetSpeed > 0f)
            {
                if (IsGrounded() && IsBlockedByWall(moveDir))
                {
                    if (CanClearWall(moveDir) && Time.time - lastJumpTime >= jumpCooldownSeconds)
                    {
                        lastJumpTime = Time.time;
                        velocity.y = Mathf.Max(velocity.y, jumpVelocity);
                    }
                    else
                    {
                        targetSpeed = 0f;
                    }
                }
            }

            if (Mathf.Abs(targetSpeed) > 0.01f)
            {
                velocity.x = moveDir * targetSpeed;
            }
            else
            {
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, chaseSpeed * Time.deltaTime);
            }

            rb.linearVelocity = velocity;
        }

        private void UpdateState(bool canSeePlayer, bool shouldFlee)
        {
            if (isDead)
            {
                currentState = EnemyState.Dead;
                return;
            }
            if (enemyType == EnemyType.AirRanged)
            {
                if (shouldFlee)
                {
                    currentState = EnemyState.Fleeing;
                    return;
                }
                if (canSeePlayer && target != null)
                {
                    float dist = Vector2.Distance(transform.position, target.position);
                    if (dist <= attackRange)
                    {
                        currentState = EnemyState.Attacking;
                        return;
                    }
                }

                if (rb.linearVelocity.sqrMagnitude > 0.05f)
                {
                    currentState = EnemyState.Walking;
                    return;
                }

                currentState = isAlerted ? EnemyState.Alerted : EnemyState.Idle;
                return;
            }

            if (!IsGrounded() && rb.linearVelocity.y < -0.05f)
            {
                currentState = EnemyState.Falling;
                return;
            }

            if (shouldFlee)
            {
                currentState = EnemyState.Fleeing;
                return;
            }

            if (canSeePlayer && target != null)
            {
                float dist = Vector2.Distance(transform.position, target.position);
                bool inAttackRange = dist <= attackRange;
                if (enemyType == EnemyType.Ranged && inAttackRange)
                {
                    currentState = EnemyState.Attacking;
                    return;
                }

                if (enemyType == EnemyType.Weak && dist <= stoppingDistance)
                {
                    currentState = EnemyState.Attacking;
                    return;
                }
            }

            if (Mathf.Abs(rb.linearVelocity.x) > 0.05f)
            {
                currentState = EnemyState.Walking;
                return;
            }

            currentState = isAlerted ? EnemyState.Alerted : EnemyState.Idle;
        }

        private void UpdateAirMovement(bool canSeePlayer, bool shouldFlee)
        {
            if (isDead) return;
            Vector2 velocity = rb.linearVelocity;
            Vector2 desiredDir = Vector2.zero;
            float speed = airMoveSpeed;
            bool hasTarget = target != null && (canSeePlayer || isAlerted);

            if (hasTarget)
            {
                Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
                float dist = toTarget.magnitude;
                float minRange = Mathf.Max(0f, attackRange - airRangeBuffer);
                float maxRange = attackRange + airRangeBuffer;

                if (shouldFlee)
                {
                    desiredDir = dist > 0.01f ? -toTarget.normalized : Vector2.zero;
                }
                else if (dist > maxRange)
                {
                    desiredDir = toTarget.normalized;
                }
                else if (dist < minRange)
                {
                    desiredDir = -toTarget.normalized;
                }

                if (!shouldFlee && canSeePlayer && dist <= attackRange)
                {
                    TryFire();
                }
            }
            else if (returningToStart)
            {
                Vector2 toSpawn = (Vector2)spawnPosition - (Vector2)transform.position;
                if (toSpawn.magnitude <= returnPointReachDistance)
                {
                    returningToStart = false;
                }
                else
                {
                    desiredDir = toSpawn.normalized;
                }
            }
            else if (patrolPoints.Count > 0)
            {
                Vector3 patrolTarget = patrolPoints[patrolIndex];
                Vector2 toPatrol = (Vector2)patrolTarget - (Vector2)transform.position;
                if (toPatrol.magnitude <= patrolPointReachDistance)
                {
                    AdvancePatrol();
                }
                else
                {
                    desiredDir = toPatrol.normalized;
                }
            }
            else
            {
                Vector2 toSpawn = (Vector2)spawnPosition - (Vector2)transform.position;
                if (toSpawn.magnitude > returnPointReachDistance)
                {
                    desiredDir = toSpawn.normalized;
                }
            }

            velocity = desiredDir * speed;
            rb.linearVelocity = velocity;
        }

        private void UpdateWeakPattern(float distance, float dirToTarget, ref float moveDir, ref float targetSpeed)
        {
            bool inAttackRange = distance <= stoppingDistance;
            switch (weakPatternState)
            {
                case WeakPatternState.Approach:
                    if (inAttackRange)
                    {
                        lastWeakAttackTime = Time.time;
                        weakPatternState = WeakPatternState.BackOff;
                        targetSpeed = 0f;
                    }
                    else
                    {
                        moveDir = dirToTarget;
                        targetSpeed = chaseSpeed;
                    }
                    break;
                case WeakPatternState.BackOff:
                    moveDir = -dirToTarget;
                    targetSpeed = chaseSpeed;
                    if (distance >= stoppingDistance + Mathf.Max(0f, weakBackoffDistance))
                    {
                        weakPatternState = WeakPatternState.Hold;
                    }
                    break;
                case WeakPatternState.Hold:
                    targetSpeed = 0f;
                    if (Time.time - lastWeakAttackTime >= Mathf.Max(0f, weakAttackInterval))
                    {
                        weakPatternState = WeakPatternState.Approach;
                    }
                    break;
            }
        }

        private float GetDirectionToTarget(float dx)
        {
            float dir = Mathf.Sign(dx);
            if (Mathf.Abs(dir) < 0.01f)
            {
                dir = lastMoveDir;
            }
            else
            {
                lastMoveDir = dir;
            }

            return dir;
        }

        private bool CanSeeTarget()
        {
            if (isDead) return false;
            if (target == null) return false;
            Vector2 origin = rbCollider != null ? rbCollider.bounds.center : (Vector2)transform.position;
            Vector2 toTarget = (Vector2)target.position - origin;
            float dist = toTarget.magnitude;
            if (dist > viewRange) return false;

            if (sightBlockers.value == 0) return true;

            RaycastHit2D hit = Physics2D.Raycast(origin, toTarget.normalized, dist, sightBlockers);
            if (hit.collider == null) return true;
            if (hit.transform == target || hit.transform.IsChildOf(target)) return true;
            return false;
        }

        private bool HasGroundAhead(float direction)
        {
            if (Mathf.Abs(direction) < 0.01f) return true;
            Vector2 origin = GetFeetPosition();
            float sign = Mathf.Sign(direction);
            origin += new Vector2(edgeCheckOffset.x * sign + edgeCheckForwardOffset * sign, edgeCheckOffset.y);
            return RaycastHitsAnything(origin, Vector2.down, edgeCheckDistance, groundLayer);
        }

        private bool IsBlockedByWall(float direction)
        {
            if (Mathf.Abs(direction) < 0.01f) return false;
            Vector2 origin = GetFeetPosition();
            float sign = Mathf.Sign(direction);
            origin += new Vector2(wallCheckForwardOffset * sign, wallCheckHeightOffset);
            return RaycastHitsAnything(origin, Vector2.right * sign, wallCheckDistance, groundLayer);
        }

        private bool CanClearWall(float direction)
        {
            if (Mathf.Abs(direction) < 0.01f) return false;
            Vector2 origin = GetFeetPosition();
            float sign = Mathf.Sign(direction);
            origin += new Vector2(wallCheckForwardOffset * sign, maxJumpHeight + wallCheckHeightOffset);
            return !RaycastHitsAnything(origin, Vector2.right * sign, wallCheckDistance, groundLayer);
        }

        private bool IsGrounded()
        {
            Vector2 origin = GetFeetPosition();
            origin += groundCheckOffset;
            return RaycastHitsAnything(origin, Vector2.down, groundCheckDistance, groundLayer);
        }

        private Vector2 GetFeetPosition()
        {
            if (rbCollider == null) return transform.position;
            return new Vector2(rbCollider.bounds.center.x, rbCollider.bounds.min.y);
        }

        private bool RaycastHitsAnything(Vector2 origin, Vector2 direction, float distance, LayerMask mask)
        {
            var hits = Physics2D.RaycastAll(origin, direction, distance, mask);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null) continue;
                if (rbCollider != null && hit.collider == rbCollider) continue;
                return true;
            }

            return false;
        }

        private void TryFire()
        {
            if (isDead) return;
            if (projectilePrefab == null) return;
            if (target == null) return;
            if (Time.time - lastFireTime < fireCooldown) return;

            lastFireTime = Time.time;
            Vector2 origin = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
            Rigidbody2D projectile = ProjectilePool.GetInstance().Spawn(projectilePrefab, origin, Quaternion.identity);
            if (projectile == null) return;

            float gravityScale = Mathf.Abs(projectile.gravityScale) > 0.001f ? projectile.gravityScale : 1f;
            float gravity = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
            Vector2 velocity;
            if (!TryGetBallisticVelocity(origin, target.position, projectileSpeed, gravity, preferHighArc, out velocity))
            {
                Vector2 dir = ((Vector2)target.position - origin).normalized;
                velocity = dir * projectileSpeed;
            }

            projectile.linearVelocity = velocity;
        }

        private void TryMeleeAttack()
        {
            if (Time.time - lastMeleeTime < Mathf.Max(0f, meleeCooldown)) return;
            if (meleeDamage <= 0) return;

            Vector2 origin = rbCollider != null ? rbCollider.bounds.center : (Vector2)transform.position;
            float facing = Mathf.Abs(lastMoveDir) > 0.01f ? Mathf.Sign(lastMoveDir) : 1f;
            Vector2 offset = new Vector2(meleeOffset.x * facing, meleeOffset.y);
            Vector2 center = origin + offset;

            Collider2D[] hits = Physics2D.OverlapCircleAll(center, Mathf.Max(0f, meleeRange), meleeTargets);
            if (hits == null || hits.Length == 0) return;

            bool hitSomething = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null) continue;
                if (rbCollider != null && hit == rbCollider) continue;

                var playerHealth = hit.GetComponentInParent<ThiccTapeman.Player.PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.TakeDamage(meleeDamage, playerDamageReason);
                    hitSomething = true;
                    continue;
                }

                if (damageEnemies)
                {
                    var enemyHealth = hit.GetComponentInParent<EnemyHealth>();
                    if (enemyHealth != null && enemyHealth != health)
                    {
                        enemyHealth.TakeDamage(meleeDamage);
                        hitSomething = true;
                    }
                }
            }

            if (hitSomething)
            {
                lastMeleeTime = Time.time;
            }
        }

        private static bool TryGetBallisticVelocity(Vector2 origin, Vector2 targetPos, float speed, float gravity, bool highArc, out Vector2 velocity)
        {
            velocity = Vector2.zero;
            float dx = targetPos.x - origin.x;
            float dy = targetPos.y - origin.y;
            float dxAbs = Mathf.Abs(dx);

            if (dxAbs < 0.01f || gravity <= 0f)
            {
                velocity = new Vector2(0f, speed);
                return false;
            }

            float speedSqr = speed * speed;
            float term = speedSqr * speedSqr - gravity * (gravity * dxAbs * dxAbs + 2f * dy * speedSqr);
            if (term < 0f) return false;

            float root = Mathf.Sqrt(term);
            float tan = (speedSqr + (highArc ? root : -root)) / (gravity * dxAbs);
            float angle = Mathf.Atan(tan);

            float vx = Mathf.Cos(angle) * speed;
            float vy = Mathf.Sin(angle) * speed;
            velocity = new Vector2(vx * Mathf.Sign(dx), vy);
            return true;
        }

        private void AdvancePatrol()
        {
            if (patrolPoints.Count == 0) return;
            if (patrolCurve != null && patrolCurve.closed)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                return;
            }

            if (patrolLoop)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                return;
            }

            int next = patrolIndex + patrolDirection;
            if (next >= patrolPoints.Count || next < 0)
            {
                patrolDirection *= -1;
                next = Mathf.Clamp(patrolIndex + patrolDirection, 0, patrolPoints.Count - 1);
            }
            patrolIndex = next;
        }

        private void RefreshPatrolPath()
        {
            patrolPoints.Clear();
            if (patrolCurve == null) return;
            if (patrolCurve.points == null || patrolCurve.points.Count < 2) return;

            Transform space = patrolWorldSpace ? null : transform;
            patrolPoints.AddRange(patrolCurve.GetSampledPoints(space));
            patrolIndex = 0;
            patrolDirection = 1;
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                RefreshPatrolPath();
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = viewColor;
            Gizmos.DrawWireSphere(transform.position, viewRange);
            Gizmos.color = alertColor;
            Gizmos.DrawWireSphere(transform.position, alertRadius);
            Gizmos.color = attackColor;
            Gizmos.DrawWireSphere(transform.position, attackRange);

            Collider2D gizmoCollider = rbCollider != null ? rbCollider : GetComponent<Collider2D>();
            Vector2 groundOrigin = gizmoCollider != null ? (Vector2)gizmoCollider.bounds.center : (Vector2)transform.position;
            groundOrigin += groundCheckOffset;
            Gizmos.color = Color.green;
            Gizmos.DrawLine(groundOrigin, groundOrigin + Vector2.down * groundCheckDistance);

            if (patrolPoints.Count > 1)
            {
                Gizmos.color = Color.green;
                for (int i = 1; i < patrolPoints.Count; i++)
                {
                    Gizmos.DrawLine(patrolPoints[i - 1], patrolPoints[i]);
                }
            }

            if (enemyType == EnemyType.Ranged && avoidEdges)
            {
                Vector2 origin = rbCollider != null ? rbCollider.bounds.center : transform.position;
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(origin + new Vector2(edgeCheckOffset.x, edgeCheckOffset.y),
                    origin + new Vector2(edgeCheckOffset.x, edgeCheckOffset.y - edgeCheckDistance));
                Gizmos.DrawLine(origin - new Vector2(edgeCheckOffset.x, -edgeCheckOffset.y),
                    origin - new Vector2(edgeCheckOffset.x, -edgeCheckOffset.y + edgeCheckDistance));
            }

#if UNITY_EDITOR
            if (drawStateLabel)
            {
                UnityEditor.Handles.color = Color.white;
                Vector3 pos = transform.position + Vector3.up * 1.2f;
                UnityEditor.Handles.Label(pos, currentState.ToString());
            }
#endif
        }

        private bool ShouldFlee(bool hasTarget)
        {
            if (!fleeWhenLowHealth || !hasTarget || health == null) return false;
            int threshold = Mathf.Max(0, fleeHealthThreshold);
            return health.CurrentHealth <= threshold && health.IsAlive;
        }

        public void SetDead()
        {
            if (isDead) return;
            isDead = true;
            currentState = EnemyState.Dead;
            isAlerted = false;
            returningToStart = false;
            weakPatternState = WeakPatternState.Approach;
            if (rbCollider != null)
            {
                rbCollider.enabled = false;
            }
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            StopMoveLoop();
        }

        private bool IsDeadOrDying()
        {
            if (isDead)
            {
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                }
                currentState = EnemyState.Dead;
                return true;
            }

            if (health != null && !health.IsAlive)
            {
                SetDead();
                return true;
            }

            return false;
        }

        private void HandleLevelReset()
        {
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }
            if (rbCollider != null)
            {
                rbCollider.enabled = true;
            }
            isDead = false;
            isAlerted = false;
            returningToStart = false;
            weakPatternState = WeakPatternState.Approach;
            lastSeenTime = 0f;
            lastFireTime = 0f;
            lastAlertTime = -999f;
            lastJumpTime = -999f;
            lastWeakAttackTime = -999f;
            lastMeleeTime = -999f;
            if (health != null)
            {
                health.SetMaxHealth(health.MaxHealth, true);
            }
            StopMoveLoop();
        }

        private void UpdateMoveLoopSfx()
        {
            string sfxName = ResolveLightBasedMoveSfx();
            if (SoundManager.Instance == null || string.IsNullOrWhiteSpace(sfxName))
            {
                StopMoveLoop();
                return;
            }

            if (enemyType == EnemyType.AirRanged)
            {
                StartMoveLoop(sfxName);
                return;
            }

            if (rb == null)
            {
                StopMoveLoop();
                return;
            }

            float speed = rb.linearVelocity.magnitude;
            if (speed >= Mathf.Max(0f, moveLoopSpeedThreshold))
            {
                StartMoveLoop(sfxName);
            }
            else
            {
                StopMoveLoop();
            }
        }

        private void StartMoveLoop(string sfxName)
        {
            if (moveLoopSource != null) return;
            moveLoopSource = SoundManager.Instance.PlaySfx(
                sfxName,
                transform.position,
                transform,
                Mathf.Max(0f, moveLoopSfxVolume),
                true
            );
        }

        private void StopMoveLoop()
        {
            if (moveLoopSource == null || SoundManager.Instance == null) return;
            SoundManager.Instance.StopSfx(moveLoopSource, 0.1f);
            moveLoopSource = null;
        }

        private string ResolveLightBasedMoveSfx()
        {
            if (!string.IsNullOrWhiteSpace(moveLoopSfxName))
            {
                return moveLoopSfxName;
            }

            bool lit = lightSensor != null && lightSensor.IsLit;
            if (lit && !string.IsNullOrWhiteSpace(moveLoopSfxLightName))
            {
                return moveLoopSfxLightName;
            }

            if (!lit && !string.IsNullOrWhiteSpace(moveLoopSfxDarkName))
            {
                return moveLoopSfxDarkName;
            }

            if (!string.IsNullOrWhiteSpace(moveLoopSfxLightName))
            {
                return moveLoopSfxLightName;
            }

            return moveLoopSfxDarkName;
        }
    }
}
