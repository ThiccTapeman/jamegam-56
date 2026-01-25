using ThiccTapeman.Input;
using UnityEngine;
using UnityEngine.Events;

namespace ThiccTapeman.Movement
{
    [CreateAssetMenu(menuName = "Movement/Swim Movement Ability")]
    public class SwimMovementAbility : MovementAbility
    {
        [System.Serializable]
        public class UnderwaterTimeChangedEvent : UnityEvent<float, float> { }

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
        [SerializeField] private float waterDrag = 6f;
        [SerializeField] private float entryDragMultiplier = 2.5f;
        [SerializeField] private float entryDragDuration = 0.25f;
        [SerializeField] private float freeSwimDragMultiplier = 0.3f;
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
        [SerializeField] private bool clampToSurface = true;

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

        [Header("Speed Limits")]
        [SerializeField] private bool clampVerticalSpeed = true;
        [SerializeField] private float maxUpwardSpeed = 6f;
        [SerializeField] private float maxDownwardSpeed = 12f;

        [Header("Checks")]
        [SerializeField] private CheckArea waterCheck;

        [Header("Particles")]
        [SerializeField] private PlayerParticleManager particleManager;
        [SerializeField] private Vector2 bubbleOffset = new Vector2(0f, 0.2f);
        private ThiccTapeman.Player.PlayerHealth playerHealth;

        [Header("Audio")]
        [SerializeField] private string diveSfx;
        [SerializeField] private string swimLoopSfx;
        [SerializeField] private string freeSwimLoopSfx;
        [SerializeField] private string surfaceBobSfx;
        [SerializeField] private float surfaceBobSfxInterval = 0.6f;
        [SerializeField] private float surfaceBobSfxSpeedThreshold = 0.4f;
        [SerializeField] private float sfxVolume = 1f;
        [SerializeField] private bool loopSwimSfx = true;

        [Header("Animation")]
        [SerializeField] private AnimationManager animationManagerOverride;
        [SerializeField] private string divingTrigger = "Diving";
        [SerializeField] private string swimmingBool = "IsSwimming";
        [SerializeField] private string freeSwimBool = "IsFreeSwimming";
        [SerializeField] private string absSwimSpeedFloat = "AbsSwimSpeed";
        [SerializeField] private string absHorizontalSwimSpeedFloat = "AbsHorizontalSwimming";
        [SerializeField] private string verticalSwimSpeedFloat = "VerticalSwimming";

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private Color inWaterColor = Color.cyan;
        [SerializeField] private Color notInWaterColor = Color.gray;
        [SerializeField] private Color surfaceColor = new Color(0.2f, 0.9f, 1f, 0.8f);
        [SerializeField] private Color targetSurfaceColor = new Color(1f, 0.8f, 0.2f, 0.8f);
        [SerializeField] private Color bobTargetColor = new Color(1f, 0.4f, 0.6f, 0.8f);
        [SerializeField] private bool drawStateLabel = true;

        [Header("Underwater Time")]
        [SerializeField, Min(0f)] private float maxUnderwaterSeconds = 6f;
        [SerializeField, Min(0f)] private float underwaterRechargeSeconds = 2f;
        [SerializeField] private UnderwaterTimeChangedEvent onUnderwaterTimeChanged;
        [SerializeField, Min(0f)] private float drownDamageInterval = 1f;
        [SerializeField, Min(0)] private int drownDamage = 1;
        [SerializeField] private string drownDamageReason = "Drowning";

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
        private AnimationManager animationManager;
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
        private float entryDragTimer;
        private SwimState lastState;
        private AudioSource swimLoopSource;
        private AudioSource freeSwimLoopSource;
        private float surfaceBobSfxTimer;
        private float lastSurfaceBobVy;
        private float timeLeftUnderWater;
        private bool isUnderwater;
        private bool isInWater;
        private float drownTimer;

        public float TimeLeftUnderWater => timeLeftUnderWater;
        public UnderwaterTimeChangedEvent OnUnderwaterTimeChanged => onUnderwaterTimeChanged;
        public float MaxUnderwaterSeconds => maxUnderwaterSeconds;
        public bool IsUnderwater => isUnderwater;
        public bool IsInWater => isInWater;

        public override void Awake()
        {
            timeLeftUnderWater = Mathf.Max(0f, maxUnderwaterSeconds);
        }

        public override void Initialize(InputManager inputManager, Rigidbody2D rb)
        {
            this.rb = rb;
            if (rb != null)
            {
                rbCollider = rb.GetComponent<Collider2D>();
                animationManager = animationManagerOverride != null
                    ? animationManagerOverride
                    : rb.GetComponentInChildren<AnimationManager>();
                if (particleManager == null)
                {
                    particleManager = rb.GetComponentInChildren<PlayerParticleManager>();
                    if (particleManager == null)
                    {
                        particleManager = rb.GetComponent<PlayerParticleManager>();
                    }
                }
                playerHealth = rb.GetComponentInParent<ThiccTapeman.Player.PlayerHealth>();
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
                UpdateUnderwaterTime(false);
                isUnderwater = false;
                isInWater = false;
                drownTimer = 0f;
                RestoreGravity();
                wasInWater = false;
                isDiving = false;
                isSinking = false;
                hasSurfaceCache = false;
                debugInWater = false;
                currentState = SwimState.None;
                UpdateAnimatorState(false, Vector2.zero, false);
                if (particleManager != null)
                {
                    particleManager.SetInWater(false);
                    particleManager.StopSwimBubbles();
                }
                StopSwimSfx();
                lastState = SwimState.None;
                return;
            }

            CacheAndDisableGravity();
            isInWater = true;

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
            bool inSurfaceZone = distToSurface <= surfaceSnapDistance || surfaceHoldTimer > 0f;
            bool inFreeSwimZone = !isDiving && !isSinking && !inSurfaceZone;
            bool underwaterNow = inWater && distToSurface > surfaceSnapDistance;

            if (!wasInWater)
            {
                float entrySpeed = Mathf.Max(0f, -rb.linearVelocity.y);
                float sinkT = Mathf.InverseLerp(minSinkSpeed, maxSinkSpeed, entrySpeed);
                float sinkDistance = Mathf.Lerp(minSinkDistance, maxSinkDistance, sinkT);
                float minSurfaceY = targetSurface - 0.01f;
                sinkTargetY = Mathf.Max(rb.position.y - sinkDistance, minSurfaceY);
                isSinking = sinkTargetY < rb.position.y - 0.01f;
                isDiving = false;
                surfaceJumpTimer = 0f;
                surfaceHoldTimer = 0f;
                entryDragTimer = entryDragDuration;
                if (particleManager != null)
                {
                    Vector3 splashPos = new Vector3(rb.position.x, targetSurface, 0f);
                    particleManager.PlayWaterSplash(entrySpeed, splashPos);
                }
            }
            wasInWater = true;
            if (particleManager != null)
            {
                particleManager.SetInWater(true);
            }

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
                velocity.y = Mathf.Lerp(velocity.y, vy, Mathf.Clamp01(surfaceStickSpeed * Time.deltaTime));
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
                velocity.y = Mathf.Lerp(velocity.y, vy, Mathf.Clamp01(sinkMoveSpeed * Time.deltaTime));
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
                float targetX = moveVector.x * swimSpeed;
                velocity.x = Mathf.MoveTowards(velocity.x, targetX, surfaceStickSpeed * Time.deltaTime);
                float desiredVy = (desiredSurface - rb.position.y) * surfaceStickSpeed;
                velocity.y = Mathf.MoveTowards(velocity.y, desiredVy, surfaceStickSpeed * Time.deltaTime);
                if (clampToSurface)
                {
                    rb.position = new Vector2(rb.position.x, Mathf.Min(rb.position.y, targetSurface));
                }
                currentState = SwimState.Surface;
                surfaceHoldTimer = Mathf.Max(0f, surfaceHoldTimer - Time.deltaTime);
                lastSurfaceBobVy = desiredVy;
            }
            else
            {
                if (signedDist > 0f && moveVector.y > 0.1f)
                {
                    Vector2 input = moveVector.normalized;
                    velocity = input * swimSpeed;
                    currentState = SwimState.FreeSwim;
                }
                else
                {
                    Vector2 inputDir = moveVector.sqrMagnitude > 0.0001f ? moveVector.normalized : Vector2.zero;
                    if (moveVector.magnitude >= minStrokeInput)
                    {
                        strokeTimer += Time.deltaTime;
                        float cycle = Mathf.Max(0.05f, strokeCycleSeconds);
                        float phase = (strokeTimer % cycle) / cycle;
                        float strokeMultiplier = Mathf.Max(0f, strokeSpeedCurve.Evaluate(phase));
                        Vector2 target = inputDir * (swimSpeed * strokeMultiplier);
                        velocity = Vector2.MoveTowards(velocity, target, swimSpeed * Time.deltaTime);
                        currentState = SwimState.FreeSwim;
                    }
                    else
                    {
                        velocity.x = Mathf.MoveTowards(velocity.x, 0f, swimSpeed * Time.deltaTime);
                        velocity.y = Mathf.MoveTowards(velocity.y, floatUpSpeed, surfaceStickSpeed * Time.deltaTime);
                        strokeTimer = 0f;
                        currentState = SwimState.FreeSwim;
                    }
                }
            }

            float dragMultiplier = inFreeSwimZone ? freeSwimDragMultiplier : 1f;
            velocity = ApplyWaterDrag(velocity, dragMultiplier);
            if (clampVerticalSpeed)
            {
                float upLimit = Mathf.Max(0f, maxUpwardSpeed);
                float downLimit = Mathf.Max(0f, maxDownwardSpeed);
                velocity.y = Mathf.Clamp(velocity.y, -downLimit, upLimit);
            }
            rb.linearVelocity = velocity;
            lastVelocity = velocity;
            bool isFloatingUp = currentState == SwimState.FreeSwim && moveVector.magnitude < minStrokeInput;
            UpdateAnimatorState(true, velocity, isFloatingUp);
            UpdateSurfaceBobSfx();
            UpdateSwimSfx();
            isUnderwater = underwaterNow;
            UpdateUnderwaterTime(isUnderwater);
            ApplyDrownDamage();

            if (particleManager != null)
            {
                if (currentState == SwimState.FreeSwim)
                {
                    particleManager.UpdateSwimBubbles(velocity.magnitude, (Vector3)(rb.position + bubbleOffset));
                }
                else
                {
                    particleManager.StopSwimBubbles();
                }
            }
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

        private Vector2 ApplyWaterDrag(Vector2 velocity, float multiplier)
        {
            if (multiplier <= 0f) return velocity;

            float drag = waterDrag * multiplier;
            if (entryDragTimer > 0f)
            {
                float entryBoost = waterDrag * Mathf.Max(0f, entryDragMultiplier - 1f);
                drag += entryBoost;
                entryDragTimer = Mathf.Max(0f, entryDragTimer - Time.deltaTime);
            }

            float damp = Mathf.Exp(-drag * Time.deltaTime);
            return velocity * damp;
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

        private void UpdateAnimatorState(bool inWater, Vector2 velocity, bool isFloatingUp)
        {
            if (animationManager == null) return;

            if (!string.IsNullOrWhiteSpace(swimmingBool))
            {
                animationManager.SetBool(swimmingBool, inWater);
            }
            if (!string.IsNullOrWhiteSpace(freeSwimBool))
            {
                animationManager.SetBool(freeSwimBool, currentState == SwimState.FreeSwim);
            }
            if (!string.IsNullOrWhiteSpace(absSwimSpeedFloat))
            {
                float absY = Mathf.Abs(velocity.y);
                if (isFloatingUp)
                {
                    absY = Mathf.Max(0f, absY - Mathf.Abs(floatUpSpeed));
                }
                float absSpeed = new Vector2(Mathf.Abs(velocity.x), absY).magnitude;
                animationManager.SetFloat(absSwimSpeedFloat, inWater ? absSpeed : 0f);
            }
            if (!string.IsNullOrWhiteSpace(absHorizontalSwimSpeedFloat))
            {
                animationManager.SetFloat(absHorizontalSwimSpeedFloat, inWater ? Mathf.Abs(velocity.x) : 0f);
            }
            if (!string.IsNullOrWhiteSpace(verticalSwimSpeedFloat))
            {
                animationManager.SetFloat(verticalSwimSpeedFloat, inWater ? velocity.y : 0f);
            }
            if (inWater)
            {
                if (Mathf.Abs(moveVector.x) > 0.01f)
                {
                    animationManager.SetFacing(Mathf.Sign(moveVector.x));
                }
                else if (Mathf.Abs(velocity.x) > 0.01f)
                {
                    animationManager.SetFacing(Mathf.Sign(velocity.x));
                }
            }
        }

        private void UpdateSwimSfx()
        {
            if (SoundManager.Instance == null) return;

            if (currentState == SwimState.Dive && lastState != SwimState.Dive)
            {
                TriggerAnimator(divingTrigger);
                PlaySfx(diveSfx);
            }

            if (currentState == SwimState.FreeSwim)
            {
                StopLoop(ref swimLoopSource);
                StartLoop(ref freeSwimLoopSource, freeSwimLoopSfx);
            }
            else if (currentState == SwimState.Surface || currentState == SwimState.Sink)
            {
                StopLoop(ref freeSwimLoopSource);
                StartLoop(ref swimLoopSource, swimLoopSfx);
            }
            else
            {
                StopLoop(ref swimLoopSource);
                StopLoop(ref freeSwimLoopSource);
            }

            lastState = currentState;
        }

        private void UpdateUnderwaterTime(bool underwater)
        {
            float previous = timeLeftUnderWater;

            if (maxUnderwaterSeconds <= 0f)
            {
                timeLeftUnderWater = 0f;
            }
            else if (underwater)
            {
                timeLeftUnderWater = Mathf.Max(0f, timeLeftUnderWater - Time.deltaTime);
            }
            else
            {
                if (underwaterRechargeSeconds <= 0f)
                {
                    timeLeftUnderWater = maxUnderwaterSeconds;
                }
                else
                {
                    float rate = maxUnderwaterSeconds / underwaterRechargeSeconds;
                    timeLeftUnderWater = Mathf.Min(maxUnderwaterSeconds, timeLeftUnderWater + rate * Time.deltaTime);
                }
            }

            if (!Mathf.Approximately(previous, timeLeftUnderWater))
            {
                onUnderwaterTimeChanged?.Invoke(timeLeftUnderWater, maxUnderwaterSeconds);
            }
        }

        private void ApplyDrownDamage()
        {
            if (!isUnderwater) 
            {
                drownTimer = 0f;
                return;
            }
            if (timeLeftUnderWater > 0f) return;
            if (drownDamage <= 0) return;
            if (drownDamageInterval <= 0f) return;

            if (playerHealth == null)
            {
                playerHealth = rb != null ? rb.GetComponentInParent<ThiccTapeman.Player.PlayerHealth>() : null;
            }
            if (playerHealth == null) return;

            drownTimer += Time.deltaTime;
            if (drownTimer < drownDamageInterval) return;
            drownTimer = 0f;
            playerHealth.TakeDamage(drownDamage, drownDamageReason);
        }

        private void TriggerAnimator(string triggerName)
        {
            if (animationManager == null || string.IsNullOrWhiteSpace(triggerName)) return;
            animationManager.SetTrigger(triggerName);
        }

        private void UpdateSurfaceBobSfx()
        {
            if (currentState != SwimState.Surface)
            {
                surfaceBobSfxTimer = 0f;
                return;
            }

            if (string.IsNullOrWhiteSpace(surfaceBobSfx)) return;
            if (surfaceBobSfxInterval <= 0f) return;
            if (Mathf.Abs(lastSurfaceBobVy) < surfaceBobSfxSpeedThreshold) return;

            surfaceBobSfxTimer += Time.deltaTime;
            if (surfaceBobSfxTimer < surfaceBobSfxInterval) return;

            surfaceBobSfxTimer = 0f;
            PlaySfx(surfaceBobSfx);
        }

        private void StopSwimSfx()
        {
            StopLoop(ref swimLoopSource);
            StopLoop(ref freeSwimLoopSource);
        }

        private void StartLoop(ref AudioSource source, string sfxName)
        {
            if (source != null || string.IsNullOrWhiteSpace(sfxName) || !loopSwimSfx) return;
            source = SoundManager.Instance.PlaySfx(sfxName, rb.position, rb.transform, sfxVolume, true);
        }

        private void StopLoop(ref AudioSource source)
        {
            if (source == null || SoundManager.Instance == null) return;
            SoundManager.Instance.StopSfx(source, 0.1f);
            source = null;
        }

        private void PlaySfx(string sfxName)
        {
            if (string.IsNullOrWhiteSpace(sfxName)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(sfxName, rb.position, rb.transform, sfxVolume);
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
                    UnityEditor.Handles.Label(labelPos, $"Swim: {currentState} | InWater: {isInWater} | Underwater: {isUnderwater}");
                }
#endif
            }
        }
    }
}
