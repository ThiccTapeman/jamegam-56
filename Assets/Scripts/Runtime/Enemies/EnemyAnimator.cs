using UnityEngine;
using System.Collections;

namespace ThiccTapeman.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Enemy))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator primaryAnimator;
        [SerializeField] private Animator secondaryAnimator;

        [Header("Parameters")]
        [SerializeField] private string walkingBool = "Walking";
        [SerializeField] private string fallingBool = "Falling";
        [SerializeField] private string takingDamageTrigger = "TakingDamage";
        [SerializeField] private string deadBool = "Dead";

        [Header("Movement")]
        [SerializeField] private float walkSpeedThreshold = 0.05f;
        [SerializeField] private float fallSpeedThreshold = -0.05f;

        [Header("Grounding")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.1f);
        [SerializeField] private float groundCheckDistance = 0.2f;

        [Header("Death Visuals")]
        [SerializeField] private bool hideOnDeath = true;
        [SerializeField] private float hideDelaySeconds = 0f;
        [SerializeField] private string deathStateName = "Dead";
        [SerializeField] private bool disableAnimatorOnHide = true;

        private Enemy enemy;
        private EnemyHealth health;
        private Rigidbody2D rb;
        private Collider2D cachedCollider;
        private Coroutine hideRoutine;

        private void Awake()
        {
            enemy = GetComponent<Enemy>();
            rb = GetComponent<Rigidbody2D>();
            cachedCollider = GetComponent<Collider2D>();
            health = GetComponentInChildren<EnemyHealth>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                if (health.OnDamaged != null)
                {
                    health.OnDamaged.AddListener(HandleDamaged);
                }
                health.OnDied.AddListener(HandleDied);
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                if (health.OnDamaged != null)
                {
                    health.OnDamaged.RemoveListener(HandleDamaged);
                }
                health.OnDied.RemoveListener(HandleDied);
            }
        }

        private void Update()
        {
            if (rb == null || (primaryAnimator == null && secondaryAnimator == null))
            {
                return;
            }

            Vector2 velocity = rb.linearVelocity;
            bool moving = Mathf.Abs(velocity.x) > walkSpeedThreshold;
            bool isAirEnemy = enemy != null && enemy.IsAirEnemy;

            bool grounded = !isAirEnemy && IsGrounded();
            bool falling = !isAirEnemy && !grounded && velocity.y < fallSpeedThreshold;

            if (!isAirEnemy && !grounded && moving)
            {
                falling = false;
            }

            SetBoolIfValid(walkingBool, moving);
            SetBoolIfValid(fallingBool, falling);
        }

        private void HandleDamaged(int current, int max)
        {
            TriggerIfValid(takingDamageTrigger);
        }

        private void HandleDied()
        {
            SetBoolIfValid(deadBool, true);
            if (hideOnDeath)
            {
                if (hideRoutine != null)
                {
                    StopCoroutine(hideRoutine);
                }
                hideRoutine = StartCoroutine(HideAfterDeathAnimation());
            }
        }

        private bool IsGrounded()
        {
            if (groundLayer.value == 0)
            {
                return rb != null && Mathf.Abs(rb.linearVelocity.y) < 0.01f;
            }

            Vector2 origin = GetFeetPosition();
            origin += groundCheckOffset;
            return RaycastHitsAnything(origin, Vector2.down, groundCheckDistance, groundLayer);
        }

        private Vector2 GetFeetPosition()
        {
            if (cachedCollider == null)
            {
                return transform.position;
            }

            return new Vector2(cachedCollider.bounds.center.x, cachedCollider.bounds.min.y);
        }

        private bool RaycastHitsAnything(Vector2 origin, Vector2 direction, float distance, LayerMask mask)
        {
            var hits = Physics2D.RaycastAll(origin, direction, distance, mask);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null) continue;
                if (cachedCollider != null && hit.collider == cachedCollider) continue;
                return true;
            }

            return false;
        }

        private void SetBoolIfValid(string name, bool value)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (primaryAnimator != null)
            {
                primaryAnimator.SetBool(name, value);
            }
            if (secondaryAnimator != null)
            {
                secondaryAnimator.SetBool(name, value);
            }
        }

        private void TriggerIfValid(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (primaryAnimator != null)
            {
                primaryAnimator.SetTrigger(name);
            }
            if (secondaryAnimator != null)
            {
                secondaryAnimator.SetTrigger(name);
            }
        }

        private IEnumerator HideAfterDeathAnimation()
        {
            float primaryDuration = GetDeathAnimationDuration(primaryAnimator);
            float secondaryDuration = GetDeathAnimationDuration(secondaryAnimator);
            float waitSeconds = Mathf.Max(primaryDuration, secondaryDuration);
            if (waitSeconds > 0f)
            {
                yield return new WaitForSeconds(waitSeconds);
            }
            if (hideDelaySeconds > 0f)
            {
                yield return new WaitForSeconds(hideDelaySeconds);
            }

            SetRenderersVisible(false);
            if (disableAnimatorOnHide)
            {
                if (primaryAnimator != null) primaryAnimator.enabled = false;
                if (secondaryAnimator != null) secondaryAnimator.enabled = false;
            }
        }

        private float GetDeathAnimationDuration(Animator animator)
        {
            if (animator == null)
            {
                return 0f;
            }

            var controller = animator.runtimeAnimatorController;
            if (controller != null && controller.animationClips != null)
            {
                float clipLength = 0f;
                for (int i = 0; i < controller.animationClips.Length; i++)
                {
                    AnimationClip clip = controller.animationClips[i];
                    if (clip == null) continue;
                    if (string.IsNullOrWhiteSpace(deathStateName)) continue;
                    if (clip.name == deathStateName || clip.name.Contains(deathStateName))
                    {
                        clipLength = Mathf.Max(clipLength, clip.length);
                    }
                }
                if (clipLength > 0f)
                {
                    return clipLength;
                }
            }

            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            return state.length > 0f ? state.length : 0f;
        }

        private void SetRenderersVisible(bool visible)
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = visible;
            }
        }
    }
}
