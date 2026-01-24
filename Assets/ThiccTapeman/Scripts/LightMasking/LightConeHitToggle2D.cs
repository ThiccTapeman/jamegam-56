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
        private readonly HashSet<ILightMaskTarget> lastLit = new HashSet<ILightMaskTarget>();
        private readonly HashSet<ILightMaskTarget> lastHit = new HashSet<ILightMaskTarget>();
        private readonly HashSet<ILightMaskTarget> currentLit = new HashSet<ILightMaskTarget>();
        private readonly HashSet<ILightMaskTarget> currentHit = new HashSet<ILightMaskTarget>();
        private int lightId;
        private LightTarget[] cachedTargets = System.Array.Empty<LightTarget>();
        private bool managedByManager;

        private struct LightTarget
        {
            public Component component;
            public ILightMaskTarget target;
        }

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

            if (LightConeHitUpdateManager2D.Instance != null)
            {
                LightConeHitUpdateManager2D.Instance.Register(this);
            }
        }

        private void OnDisable()
        {
            ClearLit();
            if (LightConeHitUpdateManager2D.Instance != null)
            {
                LightConeHitUpdateManager2D.Instance.Unregister(this);
            }
        }

        private void Update()
        {
            if (managedByManager)
            {
                return;
            }

            if (!updateEveryFrame)
            {
                return;
            }

            ManualUpdate();
        }

        private void FixedUpdate()
        {
            if (managedByManager)
            {
                return;
            }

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
            var gates = Object.FindObjectsByType<LightMaskColliderGate2D>(FindObjectsSortMode.None);
            var sensors = IsInLight.GetActiveSensors();
            int total = gates.Length + sensors.Count;
            cachedTargets = new LightTarget[total];

            int index = 0;
            for (int i = 0; i < gates.Length; i++)
            {
                cachedTargets[index++] = new LightTarget { component = gates[i], target = gates[i] };
            }
            for (int i = 0; i < sensors.Count; i++)
            {
                IsInLight sensor = sensors[i];
                if (sensor == null)
                {
                    continue;
                }
                cachedTargets[index++] = new LightTarget { component = sensor, target = sensor };
            }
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
            bool useFreeform = false;
            Vector2[] freeformPath = null;

            if (lightEmitter != null && lightEmitter.TryGetFreeformWorldPath(out Vector2[] emitterPath))
            {
                useFreeform = true;
                freeformPath = emitterPath;
            }
            else if (lightEmitter != null && lightEmitter.TryGetLightCone(out Vector2 emitterOrigin, out float emitterRadius, out float emitterAngle, out Vector2 emitterDir))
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

            currentLit.Clear();
            currentHit.Clear();

            for (int i = 0; i < cachedTargets.Length; i++)
            {
                LightTarget entry = cachedTargets[i];
                if (entry.component == null || entry.target == null || !entry.component.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (((1 << entry.component.gameObject.layer) & targetLayer.value) == 0)
                {
                    continue;
                }

                Vector2 destination = GetTargetPosition(entry.component);
                bool hitTarget;
                if (useFreeform)
                {
                    hitTarget = freeformPath != null && PointInPolygon(destination, freeformPath);
                }
                else
                {
                    Vector2 delta = destination - origin;
                    float distance = delta.magnitude;
                    if (distance > useRadius || distance <= 0.0001f)
                    {
                        entry.target.SetLightState(lightId, false);
                        continue;
                    }

                    Vector2 dirNorm = delta / distance;
                    hitTarget = IsInsideCone(dirNorm, useDirection, useAngle);
                }
                bool litState = enableWhenHit ? hitTarget : !hitTarget;

                entry.target.SetLightState(lightId, litState);
                currentLit.Add(entry.target);
                if (hitTarget)
                {
                    currentHit.Add(entry.target);
                }
            }

            foreach (ILightMaskTarget toggle in lastLit)
            {
                if (toggle != null && !currentLit.Contains(toggle))
                {
                    toggle.SetLightState(lightId, false);
                }
            }
            lastLit.Clear();
            foreach (ILightMaskTarget toggle in currentLit)
            {
                lastLit.Add(toggle);
            }

            lastHit.Clear();
            foreach (ILightMaskTarget toggle in currentHit)
            {
                lastHit.Add(toggle);
            }
        }

        public void SetManagedUpdate(bool managed)
        {
            managedByManager = managed;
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

        private bool PointInPolygon(Vector2 point, Vector2[] polygon)
        {
            if (polygon == null || polygon.Length < 3)
            {
                return false;
            }

            bool inside = false;
            int j = polygon.Length - 1;
            for (int i = 0; i < polygon.Length; j = i++)
            {
                Vector2 pi = polygon[i];
                Vector2 pj = polygon[j];
                bool intersect = ((pi.y > point.y) != (pj.y > point.y)) &&
                                 (point.x < (pj.x - pi.x) * (point.y - pi.y) / (pj.y - pi.y + 0.000001f) + pi.x);
                if (intersect)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private Vector2 GetTargetPosition(Component component)
        {
            if (component == null) return Vector2.zero;
            var col = component.GetComponent<Collider2D>();
            if (col != null)
            {
                return col.bounds.center;
            }
            return component.transform.position;
        }

        private void ClearLit()
        {
            foreach (ILightMaskTarget toggle in lastLit)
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
            Vector2[] freeformPath = null;

            if (lightEmitter != null && lightEmitter.TryGetFreeformWorldPath(out Vector2[] emitterPath))
            {
                freeformPath = emitterPath;
            }
            else if (lightEmitter != null && lightEmitter.TryGetLightCone(out Vector2 emitterOrigin, out float emitterRadius, out float emitterAngle, out Vector2 emitterDir))
            {
                origin = emitterOrigin;
                useRadius = emitterRadius;
                useAngle = emitterAngle;
                useDirection = emitterDir.sqrMagnitude > 0.0001f ? emitterDir.normalized : Vector2.up;
            }

            if (freeformPath != null && freeformPath.Length > 1)
            {
                Gizmos.color = new Color(0.2f, 0.9f, 0.9f, 0.7f);
                for (int i = 0; i < freeformPath.Length; i++)
                {
                    Vector2 a = freeformPath[i];
                    Vector2 b = freeformPath[(i + 1) % freeformPath.Length];
                    Gizmos.DrawLine(a, b);
                }
            }
            else
            {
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
}
