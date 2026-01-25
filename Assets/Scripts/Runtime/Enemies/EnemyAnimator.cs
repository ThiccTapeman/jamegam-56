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

        [Header("Damage Flash")]
        [SerializeField] private SpriteRenderer[] flashRenderers;
        [SerializeField] private Color flashColor = new Color(1f, 0f, 0f, 1f);
        [SerializeField, Min(0f)] private float flashFadeSeconds = 0.2f;

        [Header("Facing")]
        [SerializeField] private bool flipSpritesWithFacing = true;
        [SerializeField] private Transform flipRoot;

        private Enemy enemy;
        private EnemyHealth health;
        private Rigidbody2D rb;
        private Collider2D cachedCollider;
        private Coroutine hideRoutine;
        private Coroutine flashRoutine;
        private Color[] originalFlashColors;
        private Vector3 flipRootBaseLocalPosition;
        private float flipCenterLocalX;
        private bool hasFlipCenter;

        private void Awake()
        {
            enemy = GetComponent<Enemy>();
            rb = GetComponent<Rigidbody2D>();
            cachedCollider = GetComponent<Collider2D>();
            health = GetComponentInChildren<EnemyHealth>();
            CacheFlashRenderers();
            CacheFlipRootData();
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

            SetBoolIfValid(walkingBool, moving);
            
            // Always face the player
            if (flipSpritesWithFacing && enemy != null)
            {
                Transform target = enemy.Target;
                
                // If no target, try to find player
                if (target == null)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null)
                    {
                        target = player.transform;
                    }
                }
                
                if (target != null)
                {
                    float dx = target.position.x - transform.position.x;
                    float facing = Mathf.Sign(dx);
                    if (Mathf.Abs(facing) > 0.01f)
                    {
                        UpdateFacing(facing);
                    }
                }
            }
        }

        private void HandleDamaged(int current, int max)
        {
            TriggerIfValid(takingDamageTrigger);
            StartDamageFlash();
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

        private void CacheFlashRenderers()
        {
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                flashRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            }

            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                originalFlashColors = null;
                return;
            }

            originalFlashColors = new Color[flashRenderers.Length];
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                originalFlashColors[i] = flashRenderers[i] != null ? flashRenderers[i].color : Color.white;
            }
        }

        private void StartDamageFlash()
        {
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                CacheFlashRenderers();
            }
            if (flashRenderers == null || flashRenderers.Length == 0) return;

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            if (originalFlashColors == null || originalFlashColors.Length != flashRenderers.Length)
            {
                CacheFlashRenderers();
            }

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] != null)
                {
                    flashRenderers[i].color = flashColor;
                }
            }

            if (flashFadeSeconds <= 0f)
            {
                RestoreFlashColors();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < flashFadeSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flashFadeSeconds);
                for (int i = 0; i < flashRenderers.Length; i++)
                {
                    var renderer = flashRenderers[i];
                    if (renderer == null) continue;
                    Color start = flashColor;
                    Color end = originalFlashColors != null && i < originalFlashColors.Length ? originalFlashColors[i] : Color.white;
                    renderer.color = Color.Lerp(start, end, t);
                }
                yield return null;
            }

            RestoreFlashColors();
        }

        private void RestoreFlashColors()
        {
            if (flashRenderers == null || flashRenderers.Length == 0) return;
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] == null) continue;
                Color target = originalFlashColors != null && i < originalFlashColors.Length ? originalFlashColors[i] : Color.white;
                flashRenderers[i].color = target;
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

        private void UpdateFacing(float direction)
        {
            if (!flipSpritesWithFacing) return;

            bool flipX = direction > 0f; // Inverted: flip when player is to the right
            
            if (flipRoot != null)
            {
                Vector3 scale = flipRoot.localScale;
                float absX = Mathf.Abs(scale.x);
                scale.x = flipX ? -absX : absX;
                flipRoot.localScale = scale;
                
                if (hasFlipCenter)
                {
                    Vector3 pos = flipRootBaseLocalPosition;
                    if (flipX)
                    {
                        pos.x += 2f * flipCenterLocalX;
                    }
                    flipRoot.localPosition = pos;
                }
                return;
            }

            // Fallback: flip sprite renderers directly
            var renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].flipX = flipX;
                }
            }
        }

        private void CacheFlipRootData()
        {
            hasFlipCenter = false;
            if (flipRoot == null)
            {
                return;
            }

            flipRootBaseLocalPosition = flipRoot.localPosition;

            bool hasBounds = false;
            Bounds bounds = new Bounds();
            var renderers = GetComponentsInChildren<SpriteRenderer>(true);
            
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null) continue;
                if (!renderer.transform.IsChildOf(flipRoot)) continue;
                
                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                    continue;
                }
                bounds.Encapsulate(renderer.bounds);
            }

            if (!hasBounds)
            {
                return;
            }

            Vector3 centerLocal = flipRoot.InverseTransformPoint(bounds.center);
            flipCenterLocalX = centerLocal.x;
            hasFlipCenter = true;
        }
    }
}
