using ThiccTapeman.Mask;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    public class PlayerParticleManager : MonoBehaviour
    {
        [System.Serializable]
        private class FootstepSurface
        {
            public bool requireInLight;
            public bool requireInWater;
            public Color footstepColorFrom = Color.white;
            public Color footstepColorTo = Color.white;
            public string footstepSfxGroup;
            public string jumpSfxGroup;
            public string landSfxGroup;
            public string wallSlideLoopSfxGroup;
            public string footstepParticlesNameOverride;
        }

        [Header("Lookup Root")]
        [SerializeField] private Transform lookupRoot;

        [Header("Feet")]
        [SerializeField] private string feetTransformName = "Feet";
        [SerializeField] private Vector2 feetOffset;

        [Header("Particle Names")]
        [SerializeField] private string jumpParticlesName = "JumpVFX";
        [SerializeField] private string landParticlesName = "LandSFX";
        [SerializeField] private string wallSlideParticlesName = "WallSlideVFX";
        [SerializeField] private string footstepParticlesName = "FootstepVFX";
        [SerializeField] private string waterSplashParticlesName = "WaterSplashVFX";
        [SerializeField] private string swimBubblesParticlesName = "SwimBubblesVFX";

        [Header("Footstep Surface Map")]
        [SerializeField] private FootstepSurface[] footstepSurfaces;
        [SerializeField] private IsInLight globalLightSensor;
        [SerializeField] private string defaultFootstepSfxGroup;
        [SerializeField] private Color defaultFootstepColorFrom = Color.white;
        [SerializeField] private Color defaultFootstepColorTo = Color.white;
        [SerializeField] private float footstepSfxVolume = 1f;

        [Header("Jump/Land Colors")]
        [SerializeField] private Color jumpColorFrom = Color.white;
        [SerializeField] private Color jumpColorTo = Color.white;
        [SerializeField] private Color landColorFrom = Color.white;
        [SerializeField] private Color landColorTo = Color.white;
        [SerializeField] private float maxJumpLandSpeedForColor = 12f;

        [Header("Footstep Particles")]
        [SerializeField] private float minFootstepSpeed = 0.2f;
        [SerializeField] private float maxFootstepSpeed = 6f;
        [SerializeField] private int minFootstepParticles = 1;
        [SerializeField] private int maxFootstepParticles = 4;
        [SerializeField] private int footstepBurstMultiplier = 1;
        [SerializeField] private Vector2 footstepVelocityMinLow = new Vector2(0.5f, 0.2f);
        [SerializeField] private Vector2 footstepVelocityMaxLow = new Vector2(1.2f, 0.6f);
        [SerializeField] private Vector2 footstepVelocityMinHigh = new Vector2(1.2f, 0.4f);
        [SerializeField] private Vector2 footstepVelocityMaxHigh = new Vector2(2.5f, 1.2f);

        [Header("Landing Particles")]
        [SerializeField] private float minLandingSpeed = 10f;
        [SerializeField] private float maxLandingSpeed = 60f;
        [SerializeField] private int minLandingParticles = 4;
        [SerializeField] private int maxLandingParticles = 18;
        [SerializeField] private float landSprayOffset = 0.1f;
        [SerializeField] private float landSprayAngleMin = 20f;
        [SerializeField] private float landSprayAngleMax = 70f;
        [SerializeField] private Vector2 landSprayVelocityMinLow = new Vector2(1.5f, 0.2f);
        [SerializeField] private Vector2 landSprayVelocityMaxLow = new Vector2(3f, 0.8f);
        [SerializeField] private Vector2 landSprayVelocityMinHigh = new Vector2(3f, 0.4f);
        [SerializeField] private Vector2 landSprayVelocityMaxHigh = new Vector2(6f, 1.2f);

        [Header("Water Splash Particles")]
        [SerializeField] private Color waterSplashColorFrom = new Color(0.4f, 0.8f, 1f, 0.8f);
        [SerializeField] private Color waterSplashColorTo = new Color(0.8f, 0.95f, 1f, 1f);
        [SerializeField] private float minWaterSplashSpeed = 6f;
        [SerializeField] private float maxWaterSplashSpeed = 30f;
        [SerializeField] private int minWaterSplashParticles = 4;
        [SerializeField] private int maxWaterSplashParticles = 20;
        [SerializeField] private float waterSplashOffset = 0.05f;
        [SerializeField] private float waterSplashAngleMin = 40f;
        [SerializeField] private float waterSplashAngleMax = 100f;
        [SerializeField] private Vector2 waterSplashVelocityMinLow = new Vector2(0.6f, 1.2f);
        [SerializeField] private Vector2 waterSplashVelocityMaxLow = new Vector2(1.5f, 2.2f);
        [SerializeField] private Vector2 waterSplashVelocityMinHigh = new Vector2(1.2f, 2.4f);
        [SerializeField] private Vector2 waterSplashVelocityMaxHigh = new Vector2(3.2f, 4.2f);

        [Header("Swim Bubbles")]
        [SerializeField] private float minBubbleSpeed = 0.3f;
        [SerializeField] private float maxBubbleSpeed = 6f;
        [SerializeField] private float minBubbleRate = 1f;
        [SerializeField] private float maxBubbleRate = 12f;

        private Transform feetTransform;
        private ParticleSystem jumpParticles;
        private ParticleSystem landParticles;
        private ParticleSystem wallSlideParticles;
        private ParticleSystem footstepParticles;
        private ParticleSystem waterSplashParticles;
        private ParticleSystem swimBubblesParticles;
        private bool isInWater;

        private void Awake()
        {
            CacheReferences();
        }

        private void OnValidate()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (lookupRoot == null)
            {
                lookupRoot = transform;
            }

            feetTransform = FindChildByName(feetTransformName);
            jumpParticles = FindParticlesByName(jumpParticlesName);
            landParticles = FindParticlesByName(landParticlesName);
            wallSlideParticles = FindParticlesByName(wallSlideParticlesName);
            footstepParticles = FindParticlesByName(footstepParticlesName);
            waterSplashParticles = FindParticlesByName(waterSplashParticlesName);
            swimBubblesParticles = FindParticlesByName(swimBubblesParticlesName);
        }

        private Transform FindChildByName(string name)
        {
            if (lookupRoot == null || string.IsNullOrWhiteSpace(name)) return null;
            var all = lookupRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name)
                {
                    return all[i];
                }
            }
            return null;
        }

        private ParticleSystem FindParticlesByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var t = FindChildByName(name);
            if (t == null) return null;
            return t.GetComponent<ParticleSystem>();
        }

        public Vector3 GetFeetPosition()
        {
            if (feetTransform == null)
            {
                feetTransform = FindChildByName(feetTransformName);
            }

            Vector3 origin = feetTransform != null ? feetTransform.position : transform.position;
            return origin + (Vector3)feetOffset;
        }

        public void PlayJump(float jumpSpeed, Vector3 position)
        {
            float t = Mathf.InverseLerp(0f, Mathf.Max(0.01f, maxJumpLandSpeedForColor), Mathf.Abs(jumpSpeed));
            Color color = GetSurfaceColor(t);
            EmitParticles(jumpParticles, position, 1, color, 0f);
        }

        public void PlayLand(float impactSpeed, Vector3 position, Vector2 facingDir)
        {
            if (landParticles == null) return;
            float t = Mathf.InverseLerp(minLandingSpeed, maxLandingSpeed, impactSpeed);
            int count = Mathf.RoundToInt(Mathf.Lerp(minLandingParticles, maxLandingParticles, t));
            float colorT = Mathf.InverseLerp(0f, Mathf.Max(0.01f, maxJumpLandSpeedForColor), impactSpeed);
            Color color = GetSurfaceColor(colorT);
            EmitLandSpray(position, facingDir, Mathf.Max(0, count), color, t);
        }

        public void PlayWaterSplash(float impactSpeed, Vector3 position)
        {
            if (waterSplashParticles == null) return;
            float t = Mathf.InverseLerp(minWaterSplashSpeed, maxWaterSplashSpeed, impactSpeed);
            if (t <= 0f) return;

            int count = Mathf.RoundToInt(Mathf.Lerp(minWaterSplashParticles, maxWaterSplashParticles, t));
            Color color = Color.Lerp(waterSplashColorFrom, waterSplashColorTo, t);
            EmitWaterSplash(position, Mathf.Max(0, count), color, t);
        }

        public void UpdateSwimBubbles(float swimSpeed, Vector3 position)
        {
            if (swimBubblesParticles == null) return;

            float t = Mathf.InverseLerp(minBubbleSpeed, maxBubbleSpeed, Mathf.Abs(swimSpeed));
            float rate = Mathf.Lerp(minBubbleRate, maxBubbleRate, t);
            var emission = swimBubblesParticles.emission;
            emission.rateOverTime = rate;

            swimBubblesParticles.transform.position = position;
            if (!swimBubblesParticles.isPlaying)
            {
                swimBubblesParticles.Play();
            }
        }

        public void StopSwimBubbles()
        {
            if (swimBubblesParticles == null) return;
            if (swimBubblesParticles.isPlaying)
            {
                swimBubblesParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void StartWallSlide(Vector3 position)
        {
            if (wallSlideParticles == null) return;
            wallSlideParticles.transform.position = position;
            if (!wallSlideParticles.isPlaying)
            {
                wallSlideParticles.Play();
            }
        }

        public void StopWallSlide()
        {
            if (wallSlideParticles == null) return;
            if (wallSlideParticles.isPlaying)
            {
                wallSlideParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void PlayFootstep(float moveSpeed, Vector3 position, Vector2 direction, float countScale, bool playSfx)
        {
            var surface = GetSurface();
            string sfx = surface != null && !string.IsNullOrWhiteSpace(surface.footstepSfxGroup)
                ? surface.footstepSfxGroup
                : defaultFootstepSfxGroup;

            ParticleSystem ps = footstepParticles;
            if (surface != null && !string.IsNullOrWhiteSpace(surface.footstepParticlesNameOverride))
            {
                ps = FindParticlesByName(surface.footstepParticlesNameOverride) ?? ps;
            }

            float t = Mathf.InverseLerp(minFootstepSpeed, maxFootstepSpeed, Mathf.Abs(moveSpeed));
            Color color = GetFootstepColor(surface, t);
            int count = Mathf.RoundToInt(Mathf.Lerp(minFootstepParticles, maxFootstepParticles, t));
            count = Mathf.Max(0, Mathf.RoundToInt(count * Mathf.Max(1, footstepBurstMultiplier) * Mathf.Max(0.01f, countScale)));
            EmitFootstepSpray(ps, position, direction, count, color, t);

            if (playSfx && !string.IsNullOrWhiteSpace(sfx) && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySfx(sfx, position, null, footstepSfxVolume);
            }
        }

        private FootstepSurface GetSurface()
        {
            if (footstepSurfaces == null) return null;
            bool inLight = globalLightSensor != null && globalLightSensor.IsLit;
            for (int i = 0; i < footstepSurfaces.Length; i++)
            {
                var surface = footstepSurfaces[i];
                if (surface != null && surface.requireInLight == inLight && surface.requireInWater == isInWater)
                {
                    return surface;
                }
            }
            return null;
        }

        public void SetInWater(bool inWater)
        {
            isInWater = inWater;
        }

        public string GetJumpSfx(string fallback)
        {
            var surface = GetSurface();
            if (surface != null && !string.IsNullOrWhiteSpace(surface.jumpSfxGroup))
            {
                return surface.jumpSfxGroup;
            }
            return fallback;
        }

        public string GetLandSfx(string fallback)
        {
            var surface = GetSurface();
            if (surface != null && !string.IsNullOrWhiteSpace(surface.landSfxGroup))
            {
                return surface.landSfxGroup;
            }
            return fallback;
        }

        public string GetWallSlideLoopSfx(string fallback)
        {
            var surface = GetSurface();
            if (surface != null && !string.IsNullOrWhiteSpace(surface.wallSlideLoopSfxGroup))
            {
                return surface.wallSlideLoopSfxGroup;
            }
            return fallback;
        }

        private Color GetFootstepColor(FootstepSurface surface, float t)
        {
            if (surface == null)
            {
                return Color.Lerp(defaultFootstepColorFrom, defaultFootstepColorTo, t);
            }

            return Color.Lerp(surface.footstepColorFrom, surface.footstepColorTo, t);
        }

        private Color GetSurfaceColor(float t)
        {
            FootstepSurface surface = GetSurface();
            return GetFootstepColor(surface, t);
        }

        private void EmitParticles(ParticleSystem ps, Vector3 position, int count, Color color, float speed, Vector2 direction = default, bool includeChildren = false)
        {
            if (ps == null || count <= 0) return;

            var emitParams = new ParticleSystem.EmitParams
            {
                position = position,
                startColor = color
            };

            if (speed > 0f && direction.sqrMagnitude > 0.0001f)
            {
                emitParams.velocity = direction.normalized * speed;
            }

            if (!includeChildren)
            {
                ps.Emit(emitParams, count);
                return;
            }

            var systems = ps.GetComponentsInChildren<ParticleSystem>(true);
            if (systems == null || systems.Length == 0)
            {
                ps.Emit(emitParams, count);
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Emit(emitParams, count);
            }
        }

        private void EmitLandSpray(Vector3 position, Vector2 facingDir, int count, Color color, float t)
        {
            if (landParticles == null || count <= 0) return;

            Vector2 rightDir = Vector2.right;
            Vector2 leftDir = Vector2.left;
            float arc = Mathf.Lerp(landSprayAngleMin, landSprayAngleMax, t);

            int leftCount = Mathf.Max(1, count / 2);
            int rightCount = Mathf.Max(1, count - leftCount);
            EmitSpray(landParticles, position, leftDir, arc, leftCount, color, t);
            EmitSpray(landParticles, position, rightDir, arc, rightCount, color, t);
        }

        private void EmitWaterSplash(Vector3 position, int count, Color color, float t)
        {
            if (waterSplashParticles == null || count <= 0) return;

            float arc = Mathf.Lerp(waterSplashAngleMin, waterSplashAngleMax, t);
            Vector3 spawnPos = position + new Vector3(0f, waterSplashOffset, 0f);

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(-arc * 0.5f, arc * 0.5f);
                Vector2 dir = Rotate(Vector2.up, angle);
                Vector2 localVelocity = GetWeightedVelocity(t, waterSplashVelocityMinLow, waterSplashVelocityMaxLow, waterSplashVelocityMinHigh, waterSplashVelocityMaxHigh);
                Vector2 velocity = ToBasis(dir, localVelocity);
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = spawnPos,
                    startColor = color,
                    velocity = velocity
                };
                waterSplashParticles.Emit(emitParams, 1);
            }
        }

        private void EmitSpray(ParticleSystem ps, Vector3 position, Vector2 baseDir, float arcDegrees, int count, Color color, float t)
        {
            if (ps == null || count <= 0) return;

            float halfArc = Mathf.Max(0f, arcDegrees * 0.5f);
            Vector3 spawnPos = position + (Vector3)(baseDir.normalized * landSprayOffset);

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(-halfArc, halfArc);
                Vector2 dir = Rotate(baseDir.normalized, angle);
                Vector2 localVelocity = GetWeightedVelocity(t, landSprayVelocityMinLow, landSprayVelocityMaxLow, landSprayVelocityMinHigh, landSprayVelocityMaxHigh);
                Vector2 velocity = ToBasis(dir, localVelocity);
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = spawnPos,
                    startColor = color,
                    velocity = velocity
                };
                ps.Emit(emitParams, 1);
            }
        }

        private void EmitFootstepSpray(ParticleSystem ps, Vector3 position, Vector2 moveDir, int count, Color color, float t)
        {
            if (ps == null || count <= 0) return;

            Vector2 dir = moveDir.sqrMagnitude > 0.0001f ? moveDir.normalized : Vector2.right;
            float posJitter = Mathf.Max(0.0001f, landSprayOffset);
            for (int i = 0; i < count; i++)
            {
                Vector2 localVelocity = GetWeightedVelocity(t, footstepVelocityMinLow, footstepVelocityMaxLow, footstepVelocityMinHigh, footstepVelocityMaxHigh);
                Vector2 velocity = ToBasis(dir, localVelocity);
                Vector2 jitter = Random.insideUnitCircle * posJitter;
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = position + (Vector3)jitter,
                    startColor = color,
                    velocity = velocity
                };
                ps.Emit(emitParams, 1);
            }
        }

        private static Vector2 GetWeightedVelocity(float t, Vector2 lowMin, Vector2 lowMax, Vector2 highMin, Vector2 highMax)
        {
            Vector2 min = Vector2.Lerp(lowMin, highMin, t);
            Vector2 max = Vector2.Lerp(lowMax, highMax, t);
            float x = Random.Range(Mathf.Min(min.x, max.x), Mathf.Max(min.x, max.x));
            float y = Random.Range(Mathf.Min(min.y, max.y), Mathf.Max(min.y, max.y));
            return new Vector2(x, y);
        }

        private static Vector2 ToBasis(Vector2 forward, Vector2 local)
        {
            Vector2 right = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector2.right;
            Vector2 up = Vector2.up;
            return right * local.x + up * local.y;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
