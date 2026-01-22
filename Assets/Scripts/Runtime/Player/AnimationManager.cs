using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ThiccTapeman.Movement
{
    [DisallowMultipleComponent]
    public class AnimationManager : MonoBehaviour
    {
        [SerializeField] private Animator mainAnimator;
        [SerializeField] private Animator secondaryAnimator;
        [SerializeField] private Animator tertiaryAnimator;
        [SerializeField] private bool flipSpritesWithFacing = true;
        [SerializeField] private Transform flipRoot;
        [SerializeField] private bool useFlippedLocalX = false;
        [SerializeField] private float flippedLocalX = 0f;
        [Header("Spear Visuals")]
        [SerializeField] private GameObject spearSprite;
        [SerializeField] private Light2D spearLight;
        [SerializeField] private Transform armRoot;
        [SerializeField] private float aimingSpearLocalX = -1.1f;
        [SerializeField] private float minAimRotation = -60f;
        [SerializeField] private float maxAimRotation = 60f;
        [SerializeField] private float aimRotationOffset = 180f;
        [SerializeField] private float aimRotateSpeed = 360f;
        [SerializeField] private Vector2 aimPullbackAxis = Vector2.left;
        [SerializeField] private float maxAimPullback = 0.15f;
        [SerializeField] private float aimPullbackSpeed = 2f;
        [SerializeField] private bool autoCollectSpriteRenderers = true;
        [SerializeField] private List<SpriteRenderer> spriteRenderers = new List<SpriteRenderer>();

        private readonly List<Animator> animators = new List<Animator>(3);
        private Vector3 flipRootBaseLocalPosition;
        private float flipCenterLocalX;
        private bool hasFlipCenter;
        private Vector3 armBaseLocalPosition;
        private Quaternion armBaseLocalRotation;
        private Vector3 spearBaseLocalPosition;
        private Vector3 spearBaseLocalScale;
        private float facingSign = 1f;
        private bool isAimingSpear;
        private bool wasAimingSpear;
        private float spearChargePercent;
        private Vector2 aimDirection = Vector2.right;

        private void Awake()
        {
            RebuildAnimatorList();
            RebuildSpriteRenderers();
            CacheArmBasePose();
            CacheSpearLight();
        }

        private void OnValidate()
        {
            RebuildAnimatorList();
            RebuildSpriteRenderers();
            CacheArmBasePose();
            CacheSpearLight();
        }

        private void LateUpdate()
        {
            UpdateArmAimPose();
        }

        public void SetBool(string name, bool value)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            for (int i = 0; i < animators.Count; i++)
            {
                var animator = animators[i];
                if (animator == null) continue;
                animator.SetBool(name, value);
            }
        }

        public void SetFloat(string name, float value)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            for (int i = 0; i < animators.Count; i++)
            {
                var animator = animators[i];
                if (animator == null) continue;
                animator.SetFloat(name, value);
            }
        }

        public void SetTrigger(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            for (int i = 0; i < animators.Count; i++)
            {
                var animator = animators[i];
                if (animator == null) continue;
                animator.SetTrigger(name);
            }
        }

        public void SetFacing(float direction)
        {
            if (Mathf.Abs(direction) > 0.01f)
            {
                facingSign = Mathf.Sign(direction);
            }

            if (!flipSpritesWithFacing)
            {
                return;
            }

            bool flipX = direction < 0f;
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
                        if (useFlippedLocalX)
                        {
                            pos.x = flippedLocalX;
                        }
                    }
                    flipRoot.localPosition = pos;
                }
                return;
            }

            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                var renderer = spriteRenderers[i];
                if (renderer == null) continue;
                renderer.flipX = flipX;
            }
        }

        public float FacingSign => facingSign;

        public void SetSpearHeldVisible(bool visible)
        {
            if (spearSprite == null)
            {
                return;
            }

            spearSprite.SetActive(visible);
            if (spearLight != null)
            {
                spearLight.enabled = visible;
            }
        }

        public void SetSpearAim(bool aiming, float chargePercent, Vector2 newAimDirection)
        {
            isAimingSpear = aiming;
            spearChargePercent = Mathf.Clamp01(chargePercent);
            if (newAimDirection.sqrMagnitude > 0.0001f)
            {
                aimDirection = newAimDirection.normalized;
            }
        }

        private void RebuildAnimatorList()
        {
            animators.Clear();
            AddAnimator(mainAnimator);
            AddAnimator(secondaryAnimator);
            AddAnimator(tertiaryAnimator);
        }

        private void RebuildSpriteRenderers()
        {
            if (!autoCollectSpriteRenderers)
            {
                return;
            }

            spriteRenderers.Clear();
            GetComponentsInChildren(true, spriteRenderers);
            CacheFlipRootData();
        }

        private void AddAnimator(Animator animator)
        {
            if (animator == null) return;
            if (!animators.Contains(animator))
            {
                animators.Add(animator);
            }
        }

        private void CacheArmBasePose()
        {
            if (armRoot == null)
            {
                return;
            }

            armBaseLocalPosition = armRoot.localPosition;
            armBaseLocalRotation = armRoot.localRotation;
            CacheSpearBasePose();
        }

        private void CacheSpearBasePose()
        {
            if (spearSprite == null)
            {
                return;
            }

            Transform spearTransform = spearSprite.transform;
            spearBaseLocalPosition = spearTransform.localPosition;
            spearBaseLocalScale = spearTransform.localScale;
        }

        private void CacheSpearLight()
        {
            if (spearLight != null || spearSprite == null)
            {
                return;
            }

            spearLight = spearSprite.GetComponentInChildren<Light2D>(true);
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
            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                var renderer = spriteRenderers[i];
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

        private void UpdateArmAimPose()
        {
            if (armRoot == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 targetPosition = armBaseLocalPosition;
            Transform rotateTarget = armRoot;
            Quaternion baseRotation = armBaseLocalRotation;
            Quaternion targetRotation = baseRotation;
            float aimAngle = 0f;
            float aimBaseAngle = 0f;

            if (isAimingSpear)
            {
                Vector2 localAim = aimDirection;
                if (rotateTarget.parent != null)
                {
                    localAim = rotateTarget.parent.InverseTransformDirection(aimDirection);
                }
                if (facingSign < 0f)
                {
                    localAim.x = -localAim.x;
                }

                float rawAngle = Mathf.Atan2(localAim.y, localAim.x) * Mathf.Rad2Deg;
                aimBaseAngle = Mathf.Clamp(rawAngle, minAimRotation, maxAimRotation);
                aimAngle = aimBaseAngle + aimRotationOffset;
                targetRotation = Quaternion.Euler(0f, 0f, aimAngle);

                Vector2 pullAxis = aimPullbackAxis.sqrMagnitude > 0.0001f
                    ? aimPullbackAxis.normalized
                    : Vector2.left;
                Vector2 pullback = pullAxis * (maxAimPullback * spearChargePercent);
                targetPosition = armBaseLocalPosition + (Vector3)pullback;
            }

            rotateTarget.localRotation = targetRotation;
            armRoot.localPosition = targetPosition;

            UpdateSpearAimPose();
        }

        private void UpdateSpearAimPose()
        {
            if (spearSprite == null)
            {
                return;
            }

            Transform spearTransform = spearSprite.transform;
            if (isAimingSpear)
            {
                Vector3 pos = spearTransform.localPosition;
                if (!wasAimingSpear)
                {
                    pos.x = aimingSpearLocalX;
                }
                else
                {
                    pos.x = Mathf.MoveTowards(pos.x, aimingSpearLocalX, aimPullbackSpeed * Time.deltaTime);
                }
                spearTransform.localPosition = pos;

                Vector3 scale = spearTransform.localScale;
                scale.x = -Mathf.Abs(scale.x);
                spearTransform.localScale = scale;
            }
            else
            {
                Vector3 pos = spearTransform.localPosition;
                pos.x = Mathf.MoveTowards(pos.x, spearBaseLocalPosition.x, aimPullbackSpeed * Time.deltaTime);
                pos.y = Mathf.MoveTowards(pos.y, spearBaseLocalPosition.y, aimPullbackSpeed * Time.deltaTime);
                pos.z = Mathf.MoveTowards(pos.z, spearBaseLocalPosition.z, aimPullbackSpeed * Time.deltaTime);
                spearTransform.localPosition = pos;
                spearTransform.localScale = spearBaseLocalScale;
            }

            wasAimingSpear = isAimingSpear;
        }
    }
}
