using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    public class LightConeHitToggle2D : MonoBehaviour
    {
        public Transform lightSource;
        public float radius = 8f;
        [Range(0f, 360f)] public float outerAngle = 360f;
        public Vector2 direction = Vector2.up;
        public LightMaskMeshEmitter2D lightEmitter;
        public LayerMask targetLayer;
        public bool enableWhenHit = true;
        public bool updateEveryFrame = true;
        public float updateInterval = 0.1f;
        public float refreshTargetsInterval = 1f;
        public bool drawDebugGizmos = true;
        public bool logHits = false;

        private float nextUpdateTime;
        private float nextRefreshTime;
        private readonly HashSet<LightMaskColliderGate2D> lastLit = new HashSet<LightMaskColliderGate2D>();
        private readonly HashSet<LightMaskColliderGate2D> lastHit = new HashSet<LightMaskColliderGate2D>();
        private int lightId;
        private LightMaskColliderGate2D[] cachedTargets = System.Array.Empty<LightMaskColliderGate2D>();

        private void OnEnable()
        {
            if (lightSource == null)
            {
                lightSource = transform;
            }
            if (lightEmitter == null)
            {
                lightEmitter = GetComponent<LightMaskMeshEmitter2D>();
            }
            lightId = GetInstanceID();
            nextUpdateTime = 0f;
            nextRefreshTime = 0f;
            RefreshTargets();
        }

        private void Update()
        {
            if (!updateEveryFrame)
            {
                return;
            }

            ManualUpdate();
        }

        private void FixedUpdate()
        {
            if (updateEveryFrame)
            {
                return;
            }

            if (Time.time >= nextUpdateTime)
            {
                nextUpdateTime = Time.time + Mathf.Max(0.01f, updateInterval);
                ManualUpdate();
            }
        }

        public void RefreshTargets()
        {
            cachedTargets = Object.FindObjectsByType<LightMaskColliderGate2D>(FindObjectsSortMode.None);
        }

        public void ManualUpdate()
        {
            if (lightSource == null)
            {
                ClearLit();
                return;
            }

            Vector2 origin = lightSource.position;
            float useRadius = Mathf.Max(0.01f, radius);
            float useAngle = Mathf.Clamp(outerAngle, 0f, 360f);
            Vector2 useDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;

            if (lightEmitter != null && lightEmitter.TryGetLightCone(out Vector2 emitterOrigin, out float emitterRadius, out float emitterAngle, out Vector2 emitterDir))
            {
                origin = emitterOrigin;
                useRadius = emitterRadius;
                useAngle = emitterAngle;
                useDirection = emitterDir.sqrMagnitude > 0.0001f ? emitterDir.normalized : Vector2.up;
            }
            else if (lightEmitter != null)
            {
                ClearLit();
                return;
            }

            if (!lightSource.gameObject.activeInHierarchy)
            {
                ClearLit();
                return;
            }

            if (Time.time >= nextRefreshTime)
            {
                nextRefreshTime = Time.time + Mathf.Max(0.1f, refreshTargetsInterval);
                RefreshTargets();
            }

            HashSet<LightMaskColliderGate2D> currentLit = new HashSet<LightMaskColliderGate2D>();
            HashSet<LightMaskColliderGate2D> currentHit = new HashSet<LightMaskColliderGate2D>();

            for (int i = 0; i < cachedTargets.Length; i++)
            {
                LightMaskColliderGate2D toggle = cachedTargets[i];
                if (toggle == null || !toggle.isActiveAndEnabled)
                {
                    continue;
                }

                if (((1 << toggle.gameObject.layer) & targetLayer.value) == 0)
                {
                    continue;
                }

                Vector2 destination = toggle.transform.position;
                Vector2 delta = destination - origin;
                float distance = delta.magnitude;
                if (distance > useRadius || distance <= 0.0001f)
                {
                    toggle.SetLightState(lightId, false);
                    continue;
                }

                Vector2 dirNorm = delta / distance;
                bool hitTarget = IsInsideCone(dirNorm, useDirection, useAngle);
                bool litState = enableWhenHit ? hitTarget : !hitTarget;

                toggle.SetLightState(lightId, litState);
                currentLit.Add(toggle);
                if (hitTarget)
                {
                    currentHit.Add(toggle);
                }
            }

            foreach (LightMaskColliderGate2D toggle in lastLit)
            {
                if (toggle != null && !currentLit.Contains(toggle))
                {
                    toggle.SetLightState(lightId, false);
                }
            }
            lastLit.Clear();
            foreach (LightMaskColliderGate2D toggle in currentLit)
            {
                lastLit.Add(toggle);
            }

            lastHit.Clear();
            foreach (LightMaskColliderGate2D toggle in currentHit)
            {
                lastHit.Add(toggle);
            }
        }

        private bool IsInsideCone(Vector2 dir, Vector2 forward, float angleDegrees)
        {
            if (angleDegrees >= 359.9f)
            {
                return true;
            }

            float half = angleDegrees * 0.5f;
            float dot = Vector2.Dot(dir.normalized, forward.normalized);
            float angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;
            return angle <= half;
        }

        private void ClearLit()
        {
            foreach (LightMaskColliderGate2D toggle in lastLit)
            {
                if (toggle != null)
                {
                    toggle.SetLightState(lightId, false);
                }
            }
            lastLit.Clear();
            lastHit.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawDebugGizmos)
            {
                return;
            }

            Vector2 origin = lightSource != null ? (Vector2)lightSource.position : (Vector2)transform.position;
            float useRadius = Mathf.Max(0.01f, radius);
            float useAngle = Mathf.Clamp(outerAngle, 0f, 360f);
            Vector2 useDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;

            if (lightEmitter != null && lightEmitter.TryGetLightCone(out Vector2 emitterOrigin, out float emitterRadius, out float emitterAngle, out Vector2 emitterDir))
            {
                origin = emitterOrigin;
                useRadius = emitterRadius;
                useAngle = emitterAngle;
                useDirection = emitterDir.sqrMagnitude > 0.0001f ? emitterDir.normalized : Vector2.up;
            }

            Gizmos.color = new Color(0.2f, 0.9f, 0.9f, 0.7f);
            Gizmos.DrawWireSphere(origin, useRadius);

            if (useAngle < 359.9f)
            {
                float half = useAngle * 0.5f * Mathf.Deg2Rad;
                float baseAngle = Mathf.Atan2(useDirection.y, useDirection.x);
                Vector2 left = origin + new Vector2(Mathf.Cos(baseAngle - half), Mathf.Sin(baseAngle - half)) * useRadius;
                Vector2 right = origin + new Vector2(Mathf.Cos(baseAngle + half), Mathf.Sin(baseAngle + half)) * useRadius;
                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.7f);
                Gizmos.DrawLine(origin, left);
                Gizmos.DrawLine(origin, right);
            }
        }
    }
}
