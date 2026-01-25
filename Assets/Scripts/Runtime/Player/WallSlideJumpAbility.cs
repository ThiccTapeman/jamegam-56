using ThiccTapeman.Input;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    [CreateAssetMenu(menuName = "Movement/Wall Slide Jump Ability")]
    public class WallSlideJumpAbility : MovementAbility
    {
        private enum DebugMoveState
        {
            Idle,
            Walking,
            Jumping,
            Falling,
            WallSlide,
            SlidingDownWall
        }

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

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private float groundDecel = 5f;
        [SerializeField] private float airDecel = 5f;

        [Header("Jump")]
        [SerializeField] private float minJumpVelocity = 8f;
        [SerializeField] private float maxJumpVelocity = 14f;
        [SerializeField] private float jumpHoldAcceleration = 30f;
        [SerializeField] private float coyoteTime = 0.15f;
        [SerializeField] private float jumpBufferSeconds = 0.1f;
        [SerializeField] private float maxJumpHoldTime = 0.2f;
        [SerializeField] private float jumpHoldGraceTime = 0.05f;

        [Header("Gravity")]
        [SerializeField] private float fallGravityMultiplier = 2.5f;
        [SerializeField] private float lowJumpGravityMultiplier = 2f;
        [SerializeField] private float riseGravityMultiplier = 1.4f;
        [SerializeField] private float maxFallSpeed = 20f;

        [Header("Wall Slide")]
        [SerializeField] private LayerMask wallLayer;
        [SerializeField] private CheckArea leftWallCheck;
        [SerializeField] private CheckArea rightWallCheck;
        [SerializeField] private float wallSlideSpeed = 2.5f;
        [SerializeField] private float wallSlipSpeed = 8f;
        [SerializeField] private bool requireInputTowardWall = true;
        [SerializeField] private bool lockHorizontalWhileSliding = true;

        [Header("Wall Slide Zone")]
        [SerializeField] private WallSlideZoneTracker wallSlideZone;

        [Header("Wall Jump")]
        [SerializeField] private float wallJumpX = 8f;
        [SerializeField] private float wallJumpY = 11f;
        [SerializeField] private float wallJumpLockTime = 0.12f;
        [SerializeField] private float wallCoyoteTime = 0.15f;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private CheckArea groundCheck;

        [Header("Particles")]
        [SerializeField] private PlayerParticleManager particleManager;
        [SerializeField] private Vector2 wallParticleOffset = new Vector2(0.3f, 0.1f);

        [Header("Audio")]
        [SerializeField] private string jumpSfx;
        [SerializeField] private string landSfx;
        [SerializeField] private string wallJumpSfx;
        [SerializeField] private string wallSlideLoopSfx;
        [SerializeField] private float sfxVolume = 1f;
        [SerializeField] private bool loopWallSlideSfx = true;

        [Header("Landing Sfx Volume")]
        [SerializeField] private float minLandSfxSpeed = 2f;
        [SerializeField] private float maxLandSfxSpeed = 18f;
        [SerializeField] private float minLandSfxVolume = 0.4f;
        [SerializeField] private float maxLandSfxVolume = 1f;
        [SerializeField] private float minLandSfxInterval = 0.1f;

        [Header("Footsteps")]
        [SerializeField] private bool enableFootsteps = true;
        [SerializeField] private float stepDistance = 0.8f;
        [SerializeField] private float minStepSpeed = 0.2f;
        [SerializeField] private int footstepSubsteps = 5;

        [Header("Animation")]
        [SerializeField] private AnimationManager animationManagerOverride;
        [SerializeField] private string jumpTrigger = "Jump";
        [SerializeField] private string wallJumpTrigger = "WallJump";
        [SerializeField] private string landTrigger = "Land";
        [SerializeField] private string wallSlideBool = "WallSliding";
        [SerializeField] private string groundedBool = "Grounded";
        [SerializeField] private string verticalSpeedFloat = "VerticalSpeed";
        [SerializeField] private string horizontalSpeedFloat = "HorizontalSpeed";
        [SerializeField] private string facingFloat = "Facing";
        [SerializeField] private string absHorizontalSpeedFloat = "AbsHorizontalSpeed";
        [SerializeField] private string absVerticalSpeedFloat = "AbsVerticalSpeed";

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private bool drawStateLabel = true;
        [SerializeField] private Color groundedColor = Color.green;
        [SerializeField] private Color notGroundedColor = Color.red;
        [SerializeField] private Color wallColor = Color.yellow;

        private InputItem moveInput;
        private InputItem jumpInput;
        private Rigidbody2D rb;
        private Collider2D rbCollider;
        private AnimationManager animationManager;
        private Transform feetTransform;
        private AudioSource wallSlideSource;

        private Vector2 moveVector;
        private bool jumpHeld;
        private bool wasGrounded;
        private bool isWallSliding;
        private bool isJumping;
        private bool hasJumped;
        private float lastGroundedTime;
        private float jumpHoldTimer;
        private float lastWallJumpTime;
        private float lastWallContactTime;
        private float lastJumpStartTime = -999f;
        private int wallDir;
        private float stepDistanceCounter;
        private Collider2D lastGroundCollider;
        private Vector2 lastVelocity;
        private int footstepSubstepIndex;
        private float lastFacing = 1f;
        private string activeWallSlideSfx;
        private DebugMoveState currentDebugState = DebugMoveState.Idle;
        private float lastLandSfxTime = -999f;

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
                if (wallSlideZone == null)
                {
                    wallSlideZone = rb.GetComponentInChildren<WallSlideZoneTracker>();
                    if (wallSlideZone == null)
                    {
                        wallSlideZone = rb.GetComponent<WallSlideZoneTracker>();
                    }
                }
            }

            if (inputManager != null)
            {
                moveInput = inputManager.GetAction(actionMap, moveAction);
                jumpInput = inputManager.GetAction(actionMap, jumpAction);
            }
        }

        public override void Inputs()
        {
            if (moveInput != null)
            {
                moveVector = moveInput.ReadValue<Vector2>();
            }

            jumpHeld = jumpInput != null && jumpInput.inputAction != null && jumpInput.inputAction.IsPressed();
        }

        public override void Tick()
        {
            if (rb == null) return;

            bool grounded = IsGrounded();
            if (grounded && hasJumped && rb.linearVelocity.y > 0.01f)
            {
                grounded = false;
            }
            if (grounded)
            {
                lastGroundedTime = Time.time;
                jumpHoldTimer = 0f;
                isJumping = false;
                hasJumped = false;
            }

            if (!wasGrounded && grounded)
            {
                float impactSpeed = Mathf.Max(0f, -lastVelocity.y);
                if (particleManager != null)
                {
                    Vector2 facing = GetFacingDirection();
                    particleManager.PlayLand(impactSpeed, GetFeetPosition(), facing);
                }
                PlayLandSfx(impactSpeed);
                SetAnimatorTrigger(landTrigger);
            }

            wasGrounded = grounded;

            bool onWall = CheckWall(out int newWallDir);
            if (newWallDir != 0) wallDir = newWallDir;
            if (onWall)
            {
                lastWallContactTime = Time.time;
            }

            bool pressingTowardWall = Mathf.Abs(moveVector.x) > 0.01f && Mathf.Sign(moveVector.x) == Mathf.Sign(wallDir);
            bool wallContact = onWall && !grounded && rb.linearVelocity.y <= 0.01f;
            if (requireInputTowardWall)
            {
                wallContact &= pressingTowardWall;
            }

            bool canWallSlide = wallContact && wallSlideZone != null && wallSlideZone.CanWallSlide;
            bool canWallSlip = wallContact && !canWallSlide;
            bool isWallSlidingLike = canWallSlide || canWallSlip;

            if (Time.time - lastWallJumpTime < wallJumpLockTime)
            {
                canWallSlide = false;
                canWallSlip = false;
                isWallSlidingLike = false;
            }

            Vector2 velocity = rb.linearVelocity;
            float targetSpeed = moveVector.x * moveSpeed;
            bool lockHorizontal = isWallSlidingLike && lockHorizontalWhileSliding
                && (Mathf.Abs(moveVector.x) <= 0.01f || Mathf.Sign(moveVector.x) == Mathf.Sign(wallDir));
            if (!lockHorizontal)
            {
                if (Mathf.Abs(moveVector.x) > 0.01f)
                {
                    velocity.x = targetSpeed;
                }
                else
                {
                    float decel = grounded ? groundDecel : airDecel;
                    velocity.x = Mathf.MoveTowards(velocity.x, 0f, decel * Time.deltaTime);
                }
            }

            bool canGroundJump = !hasJumped && Time.time - lastGroundedTime <= coyoteTime;
            bool canWallJump = wallSlideZone != null && wallSlideZone.CanWallSlide
                && Time.time - lastWallContactTime <= wallCoyoteTime
                && Time.time - lastWallJumpTime >= wallJumpLockTime;
            bool jumpPressed = (canGroundJump || canWallJump)
                && jumpInput != null
                && jumpInput.BufferedTriggered(jumpBufferSeconds);
            if (jumpPressed)
            {
                if (canGroundJump)
                {
                    DoJump(ref velocity);
                }
                else if (canWallJump)
                {
                    DoWallJump(wallDir, ref velocity);
                }
            }

            bool holdActive = jumpHeld || (Time.time - lastJumpStartTime <= jumpHoldGraceTime);
            ApplyVariableJump(ref velocity, holdActive);
            ApplyExtraGravity(ref velocity, isWallSlidingLike, holdActive);
            ApplyWallSlide(ref velocity, isWallSlidingLike, lockHorizontal, canWallSlide ? wallSlideSpeed : wallSlipSpeed);
            rb.linearVelocity = velocity;
            lastVelocity = velocity;
            UpdateDebugState(grounded, velocity, canWallSlip);
            UpdateAnimatorState(grounded);

            if (enableFootsteps)
            {
                UpdateFootsteps(grounded, velocity);
            }
        }

        private void DoJump(ref Vector2 velocity)
        {
            velocity.y = Mathf.Max(velocity.y, minJumpVelocity);
            jumpHoldTimer = 0f;
            isJumping = true;
            hasJumped = true;
            lastJumpStartTime = Time.time;

            if (particleManager != null)
            {
                particleManager.PlayJump(velocity.y, GetFeetPosition());
            }
            PlaySfx(particleManager != null ? particleManager.GetJumpSfx(jumpSfx) : jumpSfx);
            SetAnimatorTrigger(jumpTrigger);
        }

        private void DoWallJump(int direction, ref Vector2 velocity)
        {
            if (direction == 0) return;

            velocity.x = -direction * wallJumpX;
            velocity.y = wallJumpY;
            lastWallJumpTime = Time.time;
            jumpHoldTimer = 0f;
            isJumping = true;
            hasJumped = true;
            lastJumpStartTime = Time.time;

            if (particleManager != null)
            {
                particleManager.PlayJump(velocity.y, GetFeetPosition());
            }
            PlaySfx(particleManager != null ? particleManager.GetJumpSfx(wallJumpSfx) : wallJumpSfx);
            SetAnimatorTrigger(wallJumpTrigger);
        }

        private void ApplyVariableJump(ref Vector2 velocity, bool holdActive)
        {
            if (rb == null) return;

            if (!holdActive)
            {
                isJumping = false;
            }

            if (isJumping && holdActive && velocity.y > 0f && jumpHoldTimer < maxJumpHoldTime)
            {
                velocity.y = Mathf.Min(maxJumpVelocity, velocity.y + jumpHoldAcceleration * Time.deltaTime);
                jumpHoldTimer += Time.deltaTime;
                if (jumpHoldTimer >= maxJumpHoldTime)
                {
                    isJumping = false;
                }
            }
        }

        private void ApplyExtraGravity(ref Vector2 velocity, bool isSliding, bool holdActive)
        {
            if (rb == null || isSliding) return;

            float gravity = Physics2D.gravity.y * rb.gravityScale;
            if (velocity.y < 0f)
            {
                velocity.y += gravity * (fallGravityMultiplier - 1f) * Time.deltaTime;
            }
            else if (velocity.y > 0f)
            {
                float riseMultiplier = holdActive ? riseGravityMultiplier : lowJumpGravityMultiplier;
                velocity.y += gravity * (riseMultiplier - 1f) * Time.deltaTime;
            }

            if (maxFallSpeed > 0f)
            {
                velocity.y = Mathf.Max(velocity.y, -Mathf.Abs(maxFallSpeed));
            }
        }

        private void ApplyWallSlide(ref Vector2 velocity, bool shouldSlide, bool lockHorizontal, float slideSpeed)
        {
            isWallSliding = shouldSlide;
            if (!isWallSliding)
            {
                StopWallSlideEffects();
                return;
            }

            if (slideSpeed > 0f)
            {
                velocity.y = Mathf.Max(velocity.y, -Mathf.Abs(slideSpeed));
            }
            if (lockHorizontal)
            {
                velocity.x = 0f;
            }

            UpdateWallSlideEffects();
        }

        private void UpdateWallSlideEffects()
        {
            Vector3 pos = GetWallParticlePosition();
            if (particleManager != null)
            {
                particleManager.StartWallSlide(pos);
            }

            if (loopWallSlideSfx)
            {
                string resolvedSfx = particleManager != null ? particleManager.GetWallSlideLoopSfx(wallSlideLoopSfx) : wallSlideLoopSfx;
                if (string.IsNullOrWhiteSpace(resolvedSfx))
                {
                    StopWallSlideSfx();
                    return;
                }

                if (wallSlideSource != null && resolvedSfx != activeWallSlideSfx)
                {
                    StopWallSlideSfx();
                }

                if (wallSlideSource == null && SoundManager.Instance != null)
                {
                    wallSlideSource = SoundManager.Instance.PlaySfx(resolvedSfx, pos, null, sfxVolume, true);
                    activeWallSlideSfx = resolvedSfx;
                }
            }
        }

        private void StopWallSlideEffects()
        {
            if (particleManager != null)
            {
                particleManager.StopWallSlide();
            }

            StopWallSlideSfx();
        }

        private bool IsGrounded()
        {
            if (groundCheck == null) return false;
            Vector2 center = rb.position + groundCheck.offset;
            if (rbCollider != null)
            {
                center = rbCollider.bounds.center + (Vector3)groundCheck.offset;
            }
            return OverlapBoxHasHit(center, groundCheck.scale, groundLayer);
        }

        private bool CheckWall(out int direction)
        {
            direction = 0;
            bool left = false;
            bool right = false;

            if (leftWallCheck != null)
            {
                Vector2 center = rb.position + leftWallCheck.offset;
                if (rbCollider != null)
                {
                    center = rbCollider.bounds.center + (Vector3)leftWallCheck.offset;
                }
                left = OverlapBoxHasHit(center, leftWallCheck.scale, wallLayer);
            }

            if (rightWallCheck != null)
            {
                Vector2 center = rb.position + rightWallCheck.offset;
                if (rbCollider != null)
                {
                    center = rbCollider.bounds.center + (Vector3)rightWallCheck.offset;
                }
                right = OverlapBoxHasHit(center, rightWallCheck.scale, wallLayer);
            }

            if (left && right)
            {
                direction = Mathf.Abs(moveVector.x) > 0.01f ? (int)Mathf.Sign(moveVector.x) : 1;
            }
            else if (left)
            {
                direction = -1;
            }
            else if (right)
            {
                direction = 1;
            }

            return left || right;
        }

        private bool OverlapBoxHasHit(Vector2 center, Vector2 size, LayerMask mask)
        {
            var hits = Physics2D.OverlapBoxAll(center, size, 0f, mask);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null) continue;
                if (rbCollider != null && hit == rbCollider) continue;
                return true;
            }

            return false;
        }

        private void UpdateFootsteps(bool grounded, Vector2 velocity)
        {
            if (!grounded || isWallSliding) return;
            if (Mathf.Abs(velocity.x) < minStepSpeed) return;

            int substeps = Mathf.Max(1, footstepSubsteps);
            float subDistance = stepDistance / substeps;
            if (subDistance <= 0.0001f) return;

            stepDistanceCounter += Mathf.Abs(velocity.x) * Time.deltaTime;
            if (stepDistanceCounter < subDistance) return;

            while (stepDistanceCounter >= subDistance)
            {
                stepDistanceCounter -= subDistance;
                bool playSfx = footstepSubstepIndex == 0;
                float countScale = 1f / substeps;
                if (particleManager != null)
                {
                    Vector2 dir = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.right;
                    particleManager.PlayFootstep(Mathf.Abs(velocity.x), GetFeetPosition(), dir, countScale, playSfx);
                }
                footstepSubstepIndex = (footstepSubstepIndex + 1) % substeps;
            }
        }

        private Collider2D GetGroundCollider()
        {
            if (groundCheck == null) return null;
            Vector2 center = rb.position + groundCheck.offset;
            if (rbCollider != null)
            {
                center = rbCollider.bounds.center + (Vector3)groundCheck.offset;
            }

            var hits = Physics2D.OverlapBoxAll(center, groundCheck.scale, 0f, groundLayer);
            if (hits == null || hits.Length == 0) return null;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null) continue;
                if (rbCollider != null && hit == rbCollider) continue;
                return hit;
            }

            return null;
        }

        private Vector2 GetFacingDirection()
        {
            if (Mathf.Abs(moveVector.x) > 0.01f)
            {
                return new Vector2(Mathf.Sign(moveVector.x), 0f);
            }

            if (Mathf.Abs(lastVelocity.x) > 0.01f)
            {
                return new Vector2(Mathf.Sign(lastVelocity.x), 0f);
            }

            return Vector2.right;
        }

        private Vector3 GetFeetPosition()
        {
            if (particleManager != null)
            {
                return particleManager.GetFeetPosition();
            }

            return rb.transform.position;
        }

        private Vector3 GetWallParticlePosition()
        {
            Vector3 origin = GetFeetPosition();
            if (wallDir == 0) return origin;
            return origin + new Vector3(wallParticleOffset.x * wallDir, wallParticleOffset.y, 0f);
        }

        private void StopWallSlideSfx()
        {
            if (wallSlideSource != null && SoundManager.Instance != null)
            {
                SoundManager.Instance.StopSfx(wallSlideSource, 0.1f);
            }
            wallSlideSource = null;
            activeWallSlideSfx = null;
        }


        private void PlaySfx(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(name, GetFeetPosition(), null, sfxVolume);
        }

        private void PlaySfx(string name, float volumeScale)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (SoundManager.Instance == null) return;
            float volume = Mathf.Clamp01(sfxVolume * Mathf.Max(0f, volumeScale));
            SoundManager.Instance.PlaySfx(name, GetFeetPosition(), null, volume);
        }

        private void PlayLandSfx(float impactSpeed)
        {
            string sfx = particleManager != null ? particleManager.GetLandSfx(landSfx) : landSfx;
            if (string.IsNullOrWhiteSpace(sfx)) return;
            if (Time.time - lastLandSfxTime < minLandSfxInterval) return;

            float maxSpeed = Mathf.Max(minLandSfxSpeed + 0.01f, maxLandSfxSpeed);
            float t = Mathf.InverseLerp(minLandSfxSpeed, maxSpeed, impactSpeed);
            float volumeScale = Mathf.Lerp(minLandSfxVolume, maxLandSfxVolume, t);
            PlaySfx(sfx, volumeScale);
            lastLandSfxTime = Time.time;
        }

        private void SetAnimatorTrigger(string name)
        {
            if (animationManager == null || string.IsNullOrWhiteSpace(name)) return;
            animationManager.SetTrigger(name);
        }

        private void UpdateAnimatorState(bool grounded)
        {
            if (animationManager == null) return;

            if (!string.IsNullOrWhiteSpace(groundedBool))
            {
                animationManager.SetBool(groundedBool, grounded);
            }
            if (!string.IsNullOrWhiteSpace(wallSlideBool))
            {
                animationManager.SetBool(wallSlideBool, isWallSliding);
            }
            if (!string.IsNullOrWhiteSpace(verticalSpeedFloat))
            {
                animationManager.SetFloat(verticalSpeedFloat, rb.linearVelocity.y);
            }
            if (!string.IsNullOrWhiteSpace(horizontalSpeedFloat))
            {
                animationManager.SetFloat(horizontalSpeedFloat, Mathf.Abs(rb.linearVelocity.x));
            }
            if (!string.IsNullOrWhiteSpace(absHorizontalSpeedFloat))
            {
                animationManager.SetFloat(absHorizontalSpeedFloat, Mathf.Abs(rb.linearVelocity.x));
            }
            if (!string.IsNullOrWhiteSpace(absVerticalSpeedFloat))
            {
                animationManager.SetFloat(absVerticalSpeedFloat, Mathf.Abs(rb.linearVelocity.y));
            }
            if (!string.IsNullOrWhiteSpace(facingFloat))
            {
                float newFacing;
                
                // When wall sliding, face away from the wall (opposite direction)
                if (isWallSliding && wallDir != 0)
                {
                    newFacing = -wallDir; // Face away from wall
                }
                else
                {
                    // Normal facing based on movement input/velocity
                    newFacing = Mathf.Abs(moveVector.x) > 0.01f
                        ? Mathf.Sign(moveVector.x)
                        : (Mathf.Abs(lastVelocity.x) > 0.01f ? Mathf.Sign(lastVelocity.x) : lastFacing);
                }
                
                lastFacing = newFacing;
                animationManager.SetFloat(facingFloat, newFacing);
                animationManager.SetFacing(newFacing);
            }
        }

        private void UpdateDebugState(bool grounded, Vector2 velocity, bool isWallSlipping)
        {
            if (isWallSliding)
            {
                currentDebugState = DebugMoveState.WallSlide;
                return;
            }

            if (isWallSlipping)
            {
                currentDebugState = DebugMoveState.SlidingDownWall;
                return;
            }

            if (grounded)
            {
                currentDebugState = Mathf.Abs(velocity.x) > 0.01f ? DebugMoveState.Walking : DebugMoveState.Idle;
                return;
            }

            currentDebugState = velocity.y > 0.01f ? DebugMoveState.Jumping : DebugMoveState.Falling;
        }

        public override void DrawGizmos()
        {
            if (!drawDebugGizmos || rb == null) return;

            bool grounded = IsGrounded();
            Gizmos.color = grounded ? groundedColor : notGroundedColor;
            if (groundCheck != null) groundCheck.DrawGizmos(rb.position);

            Gizmos.color = wallColor;
            if (leftWallCheck != null) leftWallCheck.DrawGizmos(rb.position);
            if (rightWallCheck != null) rightWallCheck.DrawGizmos(rb.position);

#if UNITY_EDITOR
            if (drawStateLabel)
            {
                UnityEditor.Handles.color = Color.white;
                float labelY = rbCollider != null ? rbCollider.bounds.max.y + 0.2f : rb.position.y + 0.6f;
                Vector3 labelPos = new Vector3(rb.position.x, labelY, 0f);
                UnityEditor.Handles.Label(labelPos, $"Move: {currentDebugState}");
            }
#endif
        }
    }
}
