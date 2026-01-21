using ThiccTapeman.Input;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    [CreateAssetMenu(menuName = "Movement/Dash Ability")]
    public class DashAbility : MovementAbility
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
        [SerializeField] private string dashAction = "Dash";

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 14f;
        [SerializeField] private float dashDuration = 0.18f;
        [SerializeField] private float dashCooldown = 0.2f;
        [SerializeField] private bool lockYAxis = true;
        [SerializeField] private bool allowAirDash = true;
        [SerializeField] private int airDashCount = 1;
        [SerializeField] private bool resetAirDashOnGround = true;
        [SerializeField] private bool disableGravityDuringDash = true;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private CheckArea groundCheck;

        [Header("Particles")]
        [SerializeField] private Transform feetOverride;
        [SerializeField] private string feetTransformName;
        [SerializeField] private Vector2 feetOffset;
        [SerializeField] private ParticleSystem dashParticles;

        [Header("Audio")]
        [SerializeField] private string dashSfx;
        [SerializeField] private float sfxVolume = 1f;

        [Header("Animation")]
        [SerializeField] private AnimationManager animationManagerOverride;
        [SerializeField] private string dashTrigger = "Dash";
        [SerializeField] private string dashingBool = "Dashing";
        [SerializeField] private string dashSpeedFloat = "DashSpeed";

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private Color groundedColor = Color.green;
        [SerializeField] private Color notGroundedColor = Color.red;

        private InputItem moveInput;
        private InputItem dashInput;
        private Rigidbody2D rb;
        private Collider2D rbCollider;
        private AnimationManager animationManager;
        private Transform feetTransform;

        private Vector2 moveVector;
        private int lastMoveDir = 1;
        private float dashStartTime = -999f;
        private float lastDashTime = -999f;
        private float dashStartY;
        private float cachedGravityScale;
        private int remainingAirDashes;
        private bool wasGrounded;

        public override void Initialize(InputManager inputManager, Rigidbody2D rb)
        {
            this.rb = rb;
            if (rb != null)
            {
                rbCollider = rb.GetComponent<Collider2D>();
                animationManager = animationManagerOverride != null
                    ? animationManagerOverride
                    : rb.GetComponentInChildren<AnimationManager>();
                cachedGravityScale = rb.gravityScale;
                CacheFeetTransform();
            }

            if (inputManager != null)
            {
                moveInput = inputManager.GetAction(actionMap, moveAction);
                dashInput = inputManager.GetAction(actionMap, dashAction);
            }

            remainingAirDashes = Mathf.Max(0, airDashCount);
        }

        public override void Inputs()
        {
            if (moveInput != null)
            {
                moveVector = moveInput.ReadValue<Vector2>();
                if (Mathf.Abs(moveVector.x) > 0.01f)
                {
                    lastMoveDir = (int)Mathf.Sign(moveVector.x);
                }
            }
        }

        public override void Tick()
        {
            if (rb == null) return;

            bool grounded = IsGrounded();
            if (!wasGrounded && grounded && resetAirDashOnGround)
            {
                remainingAirDashes = Mathf.Max(0, airDashCount);
            }
            wasGrounded = grounded;

            if (isPerforming)
            {
                UpdateDash();
                UpdateAnimatorState();
                return;
            }

            if (dashInput != null && dashInput.BufferedTriggered(0.05f))
            {
                TryStartDash(grounded);
            }

            UpdateAnimatorState();
        }

        private void TryStartDash(bool grounded)
        {
            if (Time.time - lastDashTime < dashCooldown) return;
            if (!allowAirDash && !grounded) return;
            if (!grounded && remainingAirDashes <= 0) return;

            int dashDir = lastMoveDir;
            if (Mathf.Abs(moveVector.x) > 0.01f)
            {
                dashDir = (int)Mathf.Sign(moveVector.x);
            }

            isPerforming = true;
            dashStartTime = Time.time;
            lastDashTime = Time.time;
            dashStartY = rb.position.y;
            if (!grounded)
            {
                remainingAirDashes = Mathf.Max(0, remainingAirDashes - 1);
            }

            if (disableGravityDuringDash)
            {
                cachedGravityScale = rb.gravityScale;
                rb.gravityScale = 0f;
            }

            Vector2 velocity = rb.linearVelocity;
            velocity.x = dashDir * dashSpeed;
            velocity.y = 0f;
            rb.linearVelocity = velocity;

            PlayParticles(dashParticles, GetFeetPosition());
            PlaySfx(dashSfx);
            SetAnimatorTrigger(dashTrigger);
        }

        private void UpdateDash()
        {
            float elapsed = Time.time - dashStartTime;
            if (elapsed >= dashDuration)
            {
                EndDash();
                return;
            }

            int dashDir = lastMoveDir;
            if (Mathf.Abs(moveVector.x) > 0.01f)
            {
                dashDir = (int)Mathf.Sign(moveVector.x);
            }

            Vector2 velocity = rb.linearVelocity;
            velocity.x = dashDir * dashSpeed;
            velocity.y = 0f;
            rb.linearVelocity = velocity;

            if (lockYAxis)
            {
                rb.position = new Vector2(rb.position.x, dashStartY);
            }
        }

        private void EndDash()
        {
            isPerforming = false;
            if (disableGravityDuringDash)
            {
                rb.gravityScale = cachedGravityScale;
            }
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

        private void CacheFeetTransform()
        {
            if (feetOverride != null)
            {
                feetTransform = feetOverride;
                return;
            }

            if (!string.IsNullOrWhiteSpace(feetTransformName) && rb != null)
            {
                var found = rb.transform.Find(feetTransformName);
                if (found != null)
                {
                    feetTransform = found;
                    return;
                }
            }

            if (rb != null)
            {
                feetTransform = rb.transform;
            }
        }

        private Vector3 GetFeetPosition()
        {
            if (feetTransform == null) CacheFeetTransform();
            Vector3 origin = feetTransform != null ? feetTransform.position : rb.transform.position;
            return origin + (Vector3)feetOffset;
        }

        private void PlayParticles(ParticleSystem prefab, Vector3 position)
        {
            if (prefab == null) return;
            Instantiate(prefab, position, Quaternion.identity);
        }

        private void PlaySfx(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (SoundManager.Instance == null) return;
            SoundManager.Instance.PlaySfx(name, GetFeetPosition(), null, sfxVolume);
        }

        private void SetAnimatorTrigger(string name)
        {
            if (animationManager == null || string.IsNullOrWhiteSpace(name)) return;
            animationManager.SetTrigger(name);
        }

        private void UpdateAnimatorState()
        {
            if (animationManager == null) return;

            if (!string.IsNullOrWhiteSpace(dashingBool))
            {
                animationManager.SetBool(dashingBool, isPerforming);
            }
            if (!string.IsNullOrWhiteSpace(dashSpeedFloat))
            {
                animationManager.SetFloat(dashSpeedFloat, Mathf.Abs(rb.linearVelocity.x));
            }
        }

        public override void DrawGizmos()
        {
            if (!drawDebugGizmos || rb == null) return;

            bool grounded = IsGrounded();
            Gizmos.color = grounded ? groundedColor : notGroundedColor;
            if (groundCheck != null) groundCheck.DrawGizmos(rb.position);
        }
    }
}
