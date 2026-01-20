using ThiccTapeman.Input;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    [CreateAssetMenu(menuName = "Movement/Swim Movement Ability")]
    public class SwimMovementAbility : MovementAbility
    {
        [System.Serializable]
        private class CheckArea
        {
            public Vector2 offset;
            public Vector2 scale = Vector2.one;

            public void DrawGizmos(Vector2 origin)
            {
                Gizmos.DrawWireCube(origin + offset, scale);
            }
        }

        [Header("Actions")]
        [SerializeField] private string moveAction = "Move";
        [SerializeField] private string jumpAction = "Jump";

        [Header("Swimming")]
        [SerializeField] private float swimSpeed = 4f;
        [SerializeField] private float surfaceSnapDistance = 0.35f;
        [SerializeField] private float surfaceStickSpeed = 12f;
        [SerializeField] private float surfaceOffset = 0.1f;
        [SerializeField] private float surfaceBobAmplitude = 0.08f;
        [SerializeField] private float surfaceBobFrequency = 1.5f;
        [SerializeField] private bool disableGravityWhileSwimming = true;
        [SerializeField] private LayerMask waterLayer;
        [SerializeField] private float surfaceUpdateThreshold = 0.2f;
        [SerializeField] private bool lockSurfaceWhileInWater = true;

        [Header("Surface Jump")]
        [SerializeField] private float surfaceJumpVelocity = 8f;
        [SerializeField] private float surfaceJumpGraceTime = 0.15f;

        [Header("Dive")]
        [SerializeField] private float diveDistance = 3f;
        [SerializeField] private float diveDuration = 0.35f;
        [SerializeField] private float diveInputThreshold = -0.5f;

        [Header("Sink On Entry")]
        [SerializeField] private float minSinkSpeed = 2f;
        [SerializeField] private float maxSinkSpeed = 20f;
        [SerializeField] private float minSinkDistance = 0.5f;
        [SerializeField] private float maxSinkDistance = 3f;
        [SerializeField] private float sinkMoveSpeed = 10f;

        [Header("Free Swim")]
        [SerializeField] private float floatUpSpeed = 0.4f;
        [SerializeField] private float strokeCycleSeconds = 0.6f;
        [SerializeField] private AnimationCurve strokeSpeedCurve = AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1f);
        [SerializeField] private float minStrokeInput = 0.15f;

        [Header("Checks")]
        [SerializeField] private CheckArea waterCheck;

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private Color inWaterColor = Color.cyan;
        [SerializeField] private Color notInWaterColor = Color.gray;
        [SerializeField] private Color surfaceColor = new Color(0.2f, 0.9f, 1f, 0.8f);
        [SerializeField] private Color targetSurfaceColor = new Color(1f, 0.8f, 0.2f, 0.8f);
        [SerializeField] private Color bobTargetColor = new Color(1f, 0.4f, 0.6f, 0.8f);
        [SerializeField] private bool drawStateLabel = true;

        private enum SwimState
        {
            None,
            Surface,
            Dive,
            Sink,
            FreeSwim,
            SurfaceJump
        }

        private InputItem moveInput;
        private InputItem jumpInput;
        private Rigidbody2D rb;
        private Collider2D rbCollider;
        private float cachedGravityScale;
        private bool gravityCached;
        private Vector2 moveVector;
        private bool jumpPressed;
        private float strokeTimer;
        private bool isDiving;
        private float diveTimer;
        private float diveStartY;
        private float diveTargetY;
        private bool isSinking;
        private float sinkTargetY;
        private float surfaceJumpTimer;
        private bool wasInWater;
        private Vector2 lastVelocity;
        private float cachedSurfaceY;
        private bool hasSurfaceCache;
        private float debugSurfaceY;
        private float debugTargetSurfaceY;
        private float debugBobSurfaceY;
        private bool debugInWater;
        private SwimState currentState;
        private float surfaceHoldTimer;

        public override void Initialize(InputManager inputManager, Rigidbody2D rb)
        {
            this.rb = rb;
            if (rb != null)
            {
                rbCollider = rb.GetComponent<Collider2D>();
            }
            if (inputManager != null)
            {
                moveInput = inputManager.GetAction(actionMap, moveAction);
                jumpInput = inputManager.GetAction(actionMap, jumpAction);
            }
        }

        public override void Inputs()
        {
            if (moveInput == null) return;
            moveVector = moveInput.ReadValue<Vector2>();
            jumpPressed = jumpInput != null && jumpInput.Triggered();
        }

        public override void Tick()
        {
            if (rb == null) return;

            bool inWater = TryGetWaterSurface(out float surfaceY);
            isPerforming = inWater;
            lockOthersWhilePerforming = true;

            if (!inWater)
            {
                RestoreGravity();
                wasInWater = false;
                isDiving = false;
                isSinking = false;
                hasSurfaceCache = false;
                debugInWater = false;
                currentState = SwimState.None;
                return;
            }

            CacheAndDisableGravity();

            if (!hasSurfaceCache || !wasInWater)
            {
                cachedSurfaceY = surfaceY;
                hasSurfaceCache = true;
            }
            else if (!lockSurfaceWhileInWater && Mathf.Abs(surfaceY - cachedSurfaceY) > surfaceUpdateThreshold)
            {
                cachedSurfaceY = surfaceY;
            }

            Vector2 velocity = rb.linearVelocity;
            float targetSurface = cachedSurfaceY - Mathf.Max(0f, surfaceOffset);
            debugSurfaceY = cachedSurfaceY;
            debugTargetSurfaceY = targetSurface;
            debugInWater = true;
            float signedDist = targetSurface - rb.position.y;
            float distToSurface = Mathf.Abs(signedDist);

            if (!wasInWater)
            {
                float entrySpeed = Mathf.Max(0f, -lastVelocity.y);
                float sinkT = Mathf.InverseLerp(minSinkSpeed, maxSinkSpeed, entrySpeed);
                float sinkDistance = Mathf.Lerp(minSinkDistance, maxSinkDistance, sinkT);
                float minSurfaceY = targetSurface - 0.01f;
                sinkTargetY = Mathf.Max(rb.position.y - sinkDistance, minSurfaceY);
                isSinking = sinkTargetY < rb.position.y - 0.01f;
                isDiving = false;
                surfaceJumpTimer = 0f;
                surfaceHoldTimer = 0f;
            }
            wasInWater = true;

            if (!isDiving && !isSinking && distToSurface <= surfaceSnapDistance && moveVector.y <= diveInputThreshold)
            {
                isDiving = true;
                diveTimer = 0f;
                diveStartY = rb.position.y;
                diveTargetY = rb.position.y - Mathf.Max(0.1f, diveDistance);
            }

            if (isSinking && moveVector.y > 0.25f)
            {
                isSinking = false;
            }

            if (!isDiving && !isSinking && distToSurface <= surfaceSnapDistance && jumpPressed)
            {
                velocity = new Vector2(velocity.x, surfaceJumpVelocity);
                surfaceJumpTimer = surfaceJumpGraceTime;
                rb.linearVelocity = velocity;
                lastVelocity = velocity;
                currentState = SwimState.SurfaceJump;
                return;
            }

            if (surfaceJumpTimer > 0f)
            {
                surfaceJumpTimer -= Time.deltaTime;
                rb.linearVelocity = velocity;
                lastVelocity = velocity;
                currentState = SwimState.SurfaceJump;
                return;
            }

            if (isDiving)
            {
                diveTimer += Time.deltaTime;
                float t = Mathf.Clamp01(diveTimer / Mathf.Max(0.01f, diveDuration));
                float desiredY = Mathf.Lerp(diveStartY, diveTargetY, t);
                float vy = (desiredY - rb.position.y) * surfaceStickSpeed;
                velocity = new Vector2(0f, vy);
                if (t >= 1f)
                {
                    isDiving = false;
                    strokeTimer = 0f;
                }
                currentState = SwimState.Dive;
            }
            else if (isSinking)
            {
                float vy = (sinkTargetY - rb.position.y) * sinkMoveSpeed;
                velocity = new Vector2(velocity.x, vy);
                if (Mathf.Abs(rb.position.y - sinkTargetY) <= 0.05f)
                {
                    isSinking = false;
                    surfaceHoldTimer = 0.35f;
                }
                currentState = SwimState.Sink;
            }
            else if (distToSurface <= surfaceSnapDistance || surfaceHoldTimer > 0f)
            {
                float bob = Mathf.Abs(Mathf.Sin(Time.time * surfaceBobFrequency)) * surfaceBobAmplitude;
                float desiredSurface = targetSurface - bob;
                desiredSurface = Mathf.Min(desiredSurface, targetSurface - 0.001f);
                debugBobSurfaceY = desiredSurface;
                velocity.x = moveVector.x * swimSpeed;
                float desiredVy = (desiredSurface - rb.position.y) * surfaceStickSpeed;
                velocity.y = desiredVy;
                currentState = SwimState.Surface;
                surfaceHoldTimer = Mathf.Max(0f, surfaceHoldTimer - Time.deltaTime);
            }
            else
            {
                if (signedDist > 0f && moveVector.y > 0.1f)
                {
                    Vector2 input = moveVector.normalized;
                    velocity = input * swimSpeed;
                    rb.linearVelocity = velocity;
                    lastVelocity = velocity;
                    currentState = SwimState.FreeSwim;
                    return;
                }

                Vector2 inputDir = moveVector.sqrMagnitude > 0.0001f ? moveVector.normalized : Vector2.zero;
                if (moveVector.magnitude >= minStrokeInput)
                {
                    strokeTimer += Time.deltaTime;
                    float cycle = Mathf.Max(0.05f, strokeCycleSeconds);
                    float phase = (strokeTimer % cycle) / cycle;
                    float strokeMultiplier = Mathf.Max(0f, strokeSpeedCurve.Evaluate(phase));
                    velocity = inputDir * (swimSpeed * strokeMultiplier);
                    currentState = SwimState.FreeSwim;
                }
                else
                {
                    velocity.x = 0f;
                    velocity.y = floatUpSpeed;
                    strokeTimer = 0f;
                    currentState = SwimState.FreeSwim;
                }
            }

            rb.linearVelocity = velocity;
            lastVelocity = velocity;
        }

        private void CacheAndDisableGravity()
        {
            if (!disableGravityWhileSwimming || rb == null) return;
            if (!gravityCached)
            {
                cachedGravityScale = rb.gravityScale;
                gravityCached = true;
            }
            rb.gravityScale = 0f;
        }

        private void RestoreGravity()
        {
            if (!disableGravityWhileSwimming || rb == null) return;
            if (!gravityCached) return;
            rb.gravityScale = cachedGravityScale;
            gravityCached = false;
        }

        private bool TryGetWaterSurface(out float surfaceY)
        {
            surfaceY = 0f;
            if (waterCheck == null) return false;

            Vector2 center = rb.position + waterCheck.offset;
            if (rbCollider != null)
            {
                center = rbCollider.bounds.center + (Vector3)waterCheck.offset;
            }

            var hits = Physics2D.OverlapBoxAll(center, waterCheck.scale, 0f, waterLayer);
            if (hits == null || hits.Length == 0) return false;

            bool found = false;
            float bestSurface = 0f;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null) continue;
                if (rbCollider != null && hit == rbCollider) continue;
                if (!hit.bounds.Contains(rb.position)) continue;

                bestSurface = hit.bounds.max.y;
                found = true;
                break;
            }

            if (found)
            {
                surfaceY = bestSurface;
                return true;
            }

            float bestDistance = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null) continue;
                if (rbCollider != null && hit == rbCollider) continue;
                float top = hit.bounds.max.y;
                float dist = Mathf.Abs(top - rb.position.y);
                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    bestSurface = top;
                    found = true;
                }
            }

            if (!found) return false;
            surfaceY = bestSurface;
            return true;
        }

        public override void DrawGizmos()
        {
            if (!drawDebugGizmos || rb == null || waterCheck == null) return;

            bool inWater = TryGetWaterSurface(out float surfaceY);
            Gizmos.color = inWater ? inWaterColor : notInWaterColor;
            waterCheck.DrawGizmos(rb.position);

            if (inWater)
            {
                float surface = hasSurfaceCache ? cachedSurfaceY : surfaceY;
                Gizmos.color = surfaceColor;
                Gizmos.DrawLine(new Vector3(rb.position.x - 1.5f, surface, 0f), new Vector3(rb.position.x + 1.5f, surface, 0f));

                Gizmos.color = targetSurfaceColor;
                Gizmos.DrawLine(new Vector3(rb.position.x - 1.2f, debugTargetSurfaceY, 0f), new Vector3(rb.position.x + 1.2f, debugTargetSurfaceY, 0f));

                Gizmos.color = bobTargetColor;
                Gizmos.DrawLine(new Vector3(rb.position.x - 0.9f, debugBobSurfaceY, 0f), new Vector3(rb.position.x + 0.9f, debugBobSurfaceY, 0f));

#if UNITY_EDITOR
                if (drawStateLabel)
                {
                    UnityEditor.Handles.color = Color.white;
                    Vector3 labelPos = new Vector3(rb.position.x, surface + 0.5f, 0f);
                    UnityEditor.Handles.Label(labelPos, $"Swim: {currentState}");
                }
#endif
            }
        }
    }
}
