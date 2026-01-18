using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [ExecuteAlways]
    public class LightMaskMeshEmitter2D : MonoBehaviour
    {
        public Component sourceLight;
        public LayerMask shadowCasterLayerMask = ~0;
        public Material maskMaterial;
        public bool hardMask = true;
        public bool useLightIntensity = true;
        [Range(0f, 8f)] public float overrideIntensity = 1f;
        [Range(0f, 8f)] public float intensityScale = 1f;
        [Range(0.1f, 8f)] public float falloffExponent = 1f;
        [Range(0f, 8f)] public float falloffBoost = 1f;
        public bool rebuildEveryFrame = true;
        public bool drawDebugGizmos = true;
        public bool autoEnableRenderer = true;

        private const float AngleEpsilon = 0.0001f;
        private readonly List<Segment> segments = new List<Segment>();
        private readonly List<RayHit> rayHits = new List<RayHit>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Vector3> worldVertices = new List<Vector3>();

        private Mesh mesh;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Type light2DType;
        private Type shadowCaster2DType;

        private struct Segment
        {
            public Vector2 a;
            public Vector2 b;
        }

        private struct RayHit
        {
            public float angle;
            public Vector2 point;
        }

        private void Awake()
        {
            EnsureSetup();
        }

        private void OnEnable()
        {
            EnsureSetup();
        }

        private void LateUpdate()
        {
            SyncRendererState();
            if (!rebuildEveryFrame)
            {
                return;
            }

            Rebuild();
        }

        private void Update()
        {
            SyncRendererState();
        }

        private void OnValidate()
        {
            if (!rebuildEveryFrame)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                EnsureSetup();
                Rebuild();
            }
        }

        private void EnsureSetup()
        {
            if (meshFilter == null)
            {
                meshFilter = GetComponent<MeshFilter>();
            }
            if (meshRenderer == null)
            {
                meshRenderer = GetComponent<MeshRenderer>();
            }
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = $"{name}_LightMaskMesh";
                mesh.MarkDynamic();
            }
            if (meshFilter != null)
            {
                meshFilter.sharedMesh = mesh;
            }
            if (meshRenderer != null && maskMaterial != null)
            {
                meshRenderer.sharedMaterial = maskMaterial;
            }
            if (sourceLight == null)
            {
                sourceLight = GetComponentByTypeName(GetLight2DType());
            }
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }
        }

        public void Rebuild()
        {
            if (sourceLight == null || !ShouldRenderMask(sourceLight))
            {
                DisableRendererAndClearMesh();
                return;
            }

            if (meshRenderer != null && !meshRenderer.enabled)
            {
                if (autoEnableRenderer && ShouldRenderMask(sourceLight))
                {
                    meshRenderer.enabled = true;
                }
            }

            CollectShadowCasterSegments();
            BuildVisibilityMesh();
            ApplyMaterialProperties();
        }

        private void CollectShadowCasterSegments()
        {
            segments.Clear();
            var casterType = GetShadowCaster2DType();
            if (casterType == null)
            {
                return;
            }

            var casters = FindObjectsByType(casterType);
            for (int i = 0; i < casters.Length; i++)
            {
                var caster = casters[i] as Component;
                if (caster == null)
                {
                    continue;
                }

                if (((1 << caster.gameObject.layer) & shadowCasterLayerMask.value) == 0)
                {
                    continue;
                }

                var path = GetShapePath(caster);
                if (path == null || path.Length < 2)
                {
                    continue;
                }

                for (int p = 0; p < path.Length; p++)
                {
                    var localA = path[p];
                    var localB = path[(p + 1) % path.Length];
                    var worldA = (Vector2)caster.transform.TransformPoint(localA);
                    var worldB = (Vector2)caster.transform.TransformPoint(localB);
                    segments.Add(new Segment { a = worldA, b = worldB });
                }
            }
        }

        private void BuildVisibilityMesh()
        {
            rayHits.Clear();
            vertices.Clear();
            triangles.Clear();
            worldVertices.Clear();

            Vector2 origin = sourceLight.transform.position;
            float outerRadius = Mathf.Max(0.01f, GetPointLightOuterRadius(sourceLight));
            float outerAngle = Mathf.Max(0.0f, GetPointLightOuterAngle(sourceLight));
            float lightRotation = GetLightRotationAngle(sourceLight);
            bool useCone = outerAngle < 359.9f;

            if (segments.Count == 0)
            {
                BuildCircle(origin, outerRadius, 64, useCone, outerAngle, lightRotation);
                return;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                AddRayAngles(segments[i].a, origin, useCone, outerAngle, lightRotation);
                AddRayAngles(segments[i].b, origin, useCone, outerAngle, lightRotation);
            }

            if (useCone)
            {
                AddConeBoundaryAngles(outerAngle, lightRotation);
            }

            for (int i = 0; i < rayHits.Count; i++)
            {
                var hit = rayHits[i];
                Vector2 dir = new Vector2(Mathf.Cos(hit.angle), Mathf.Sin(hit.angle));
                Vector2 point = origin + dir * outerRadius;
                float closest = outerRadius;

                for (int s = 0; s < segments.Count; s++)
                {
                    if (RaySegmentIntersection(origin, dir, segments[s].a, segments[s].b, out float distance))
                    {
                        if (distance < closest)
                        {
                            closest = distance;
                            point = origin + dir * distance;
                        }
                    }
                }

                rayHits[i] = new RayHit { angle = hit.angle, point = point };
            }

            rayHits.Sort((a, b) => a.angle.CompareTo(b.angle));

            worldVertices.Add(origin);
            for (int i = 0; i < rayHits.Count; i++)
            {
                worldVertices.Add(rayHits[i].point);
            }

            ConvertWorldToLocalVertices();

            for (int i = 1; i < vertices.Count - 1; i++)
            {
                triangles.Add(0);
                triangles.Add(i);
                triangles.Add(i + 1);
            }
            if (vertices.Count > 2)
            {
                triangles.Add(0);
                triangles.Add(vertices.Count - 1);
                triangles.Add(1);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private void BuildCircle(Vector2 origin, float radius, int segmentsCount, bool useCone, float outerAngle, float lightRotation)
        {
            worldVertices.Clear();
            vertices.Clear();
            triangles.Clear();
            worldVertices.Add(origin);
            if (!useCone)
            {
                for (int i = 0; i <= segmentsCount; i++)
                {
                    float t = i / (float)segmentsCount;
                    float angle = t * Mathf.PI * 2f;
                    Vector2 point = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    worldVertices.Add(point);
                }
            }
            else
            {
                float half = Mathf.Deg2Rad * (outerAngle * 0.5f);
                float start = lightRotation - half;
                float end = lightRotation + half;
                for (int i = 0; i <= segmentsCount; i++)
                {
                    float t = i / (float)segmentsCount;
                    float angle = Mathf.Lerp(start, end, t);
                    Vector2 point = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    worldVertices.Add(point);
                }
            }

            ConvertWorldToLocalVertices();

            for (int i = 1; i < vertices.Count - 1; i++)
            {
                triangles.Add(0);
                triangles.Add(i);
                triangles.Add(i + 1);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private void AddRayAngles(Vector2 point, Vector2 origin, bool useCone, float outerAngle, float lightRotation)
        {
            float angle = Mathf.Atan2(point.y - origin.y, point.x - origin.x);
            if (useCone && !IsAngleInCone(angle, outerAngle, lightRotation))
            {
                return;
            }
            rayHits.Add(new RayHit { angle = angle - AngleEpsilon });
            rayHits.Add(new RayHit { angle = angle });
            rayHits.Add(new RayHit { angle = angle + AngleEpsilon });
        }

        private void AddConeBoundaryAngles(float outerAngle, float lightRotation)
        {
            float half = Mathf.Deg2Rad * (outerAngle * 0.5f);
            rayHits.Add(new RayHit { angle = lightRotation - half });
            rayHits.Add(new RayHit { angle = lightRotation + half });
        }

        private static bool IsAngleInCone(float angle, float outerAngle, float lightRotation)
        {
            float half = Mathf.Deg2Rad * (outerAngle * 0.5f);
            float delta = Mathf.DeltaAngle(lightRotation * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            return Mathf.Abs(delta) <= half + 0.0001f;
        }

        private static bool RaySegmentIntersection(Vector2 rayOrigin, Vector2 rayDir, Vector2 segA, Vector2 segB, out float distance)
        {
            distance = 0f;
            Vector2 r = rayDir;
            Vector2 s = segB - segA;
            float rxs = Cross(r, s);
            if (Mathf.Abs(rxs) < 0.00001f)
            {
                return false;
            }

            Vector2 q_p = segA - rayOrigin;
            float t = Cross(q_p, s) / rxs;
            float u = Cross(q_p, r) / rxs;
            if (t >= 0f && u >= 0f && u <= 1f)
            {
                distance = t;
                return true;
            }

            return false;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private void ApplyMaterialProperties()
        {
            if (meshRenderer == null || meshRenderer.sharedMaterial == null)
            {
                return;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            float innerRadius = Mathf.Max(0f, GetPointLightInnerRadius(sourceLight));
            float outerRadius = Mathf.Max(innerRadius + 0.01f, GetPointLightOuterRadius(sourceLight));
            float innerAngle = Mathf.Max(0f, GetPointLightInnerAngle(sourceLight));
            float outerAngle = Mathf.Max(innerAngle + 0.01f, GetPointLightOuterAngle(sourceLight));
            Vector2 lightDir = GetLightDirection(sourceLight);

            propertyBlock.SetVector("_LightPos", sourceLight.transform.position);
            propertyBlock.SetFloat("_InnerRadius", innerRadius);
            propertyBlock.SetFloat("_OuterRadius", outerRadius);
            propertyBlock.SetVector("_LightDir", lightDir);
            propertyBlock.SetFloat("_InnerAngle", innerAngle);
            propertyBlock.SetFloat("_OuterAngle", outerAngle);
            propertyBlock.SetFloat("_UseAngle", outerAngle < 359.9f ? 1f : 0f);
            propertyBlock.SetFloat("_HardMask", hardMask ? 1f : 0f);
            float baseIntensity = useLightIntensity ? GetLightIntensity(sourceLight) : overrideIntensity;
            if (baseIntensity <= 0f)
            {
                baseIntensity = 1f;
            }
            propertyBlock.SetFloat("_Intensity", Mathf.Max(0f, baseIntensity) * Mathf.Max(0f, intensityScale));
            propertyBlock.SetFloat("_FalloffIntensity", Mathf.Clamp01(GetLightFalloffIntensity(sourceLight)));
            propertyBlock.SetFloat("_FalloffExponent", Mathf.Max(0.01f, falloffExponent));
            propertyBlock.SetFloat("_FalloffBoost", Mathf.Max(0f, falloffBoost));
            meshRenderer.SetPropertyBlock(propertyBlock);
        }

        private void ConvertWorldToLocalVertices()
        {
            vertices.Clear();
            var inverse = transform.worldToLocalMatrix;
            for (int i = 0; i < worldVertices.Count; i++)
            {
                vertices.Add(inverse.MultiplyPoint3x4(worldVertices[i]));
            }
        }

        private Type GetLight2DType()
        {
            if (light2DType != null)
            {
                return light2DType;
            }

            light2DType = ResolveType(
                "UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime",
                "UnityEngine.Experimental.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime");
            if (light2DType == null)
            {
                light2DType = FindTypeByName("Light2D");
            }
            return light2DType;
        }

        private Type GetShadowCaster2DType()
        {
            if (shadowCaster2DType != null)
            {
                return shadowCaster2DType;
            }

            shadowCaster2DType = ResolveType(
                "UnityEngine.Rendering.Universal.ShadowCaster2D, Unity.RenderPipelines.Universal.Runtime",
                "UnityEngine.Experimental.Rendering.Universal.ShadowCaster2D, Unity.RenderPipelines.Universal.Runtime");
            if (shadowCaster2DType == null)
            {
                shadowCaster2DType = FindTypeByName("ShadowCaster2D");
            }
            return shadowCaster2DType;
        }

        private static Type ResolveType(string typeA, string typeB)
        {
            var type = Type.GetType(typeA);
            if (type != null)
            {
                return type;
            }

            return Type.GetType(typeB);
        }

        private static Type FindTypeByName(string typeName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                var found = assemblies[i].GetTypes().FirstOrDefault(t => t.Name == typeName);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private Component GetComponentByTypeName(Type type)
        {
            if (type == null)
            {
                return null;
            }

            return GetComponent(type);
        }

        private static Component[] FindObjectsByType(Type type)
        {
            if (type == null)
            {
                return Array.Empty<Component>();
            }

            var objects = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None);
            var components = new Component[objects.Length];
            for (int i = 0; i < objects.Length; i++)
            {
                components[i] = objects[i] as Component;
            }
            return components;
        }

        private static Vector3[] GetShapePath(Component shadowCaster)
        {
            var prop = shadowCaster.GetType().GetProperty("shapePath");
            return prop != null ? prop.GetValue(shadowCaster) as Vector3[] : null;
        }

        private bool IsPointLight(Component light)
        {
            var prop = light.GetType().GetProperty("lightType");
            if (prop == null)
            {
                return false;
            }

            var value = prop.GetValue(light);
            return value != null && value.ToString() == "Point";
        }

        private bool IsLightEnabled(Component light)
        {
            if (light == null || !light.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (light is Behaviour behaviour)
            {
                return behaviour.enabled;
            }

            return true;
        }

        private void SyncRendererState()
        {
            if (sourceLight == null || !ShouldRenderMask(sourceLight))
            {
                DisableRendererAndClearMesh();
            }
            else if (autoEnableRenderer && meshRenderer != null && !meshRenderer.enabled)
            {
                meshRenderer.enabled = true;
            }
        }

        private bool ShouldRenderMask(Component light)
        {
            if (!IsPointLight(light) || !IsLightEnabled(light))
            {
                return false;
            }

            return GetEffectiveIntensity(light) > 0f;
        }

        private void DisableRendererAndClearMesh()
        {
            if (meshRenderer != null)
            {
                meshRenderer.enabled = false;
            }
            if (mesh != null)
            {
                mesh.Clear();
            }
        }

        private float GetPointLightOuterRadius(Component light)
        {
            var prop = light.GetType().GetProperty("pointLightOuterRadius");
            if (prop == null)
            {
                return 0f;
            }

            return (float)prop.GetValue(light);
        }

        private float GetPointLightInnerRadius(Component light)
        {
            var prop = light.GetType().GetProperty("pointLightInnerRadius");
            if (prop == null)
            {
                return 0f;
            }

            return (float)prop.GetValue(light);
        }

        private float GetPointLightOuterAngle(Component light)
        {
            var prop = light.GetType().GetProperty("pointLightOuterAngle");
            if (prop == null)
            {
                return 360f;
            }

            return (float)prop.GetValue(light);
        }

        private float GetPointLightInnerAngle(Component light)
        {
            var prop = light.GetType().GetProperty("pointLightInnerAngle");
            if (prop == null)
            {
                return 360f;
            }

            return (float)prop.GetValue(light);
        }

        private Vector2 GetLightDirection(Component light)
        {
            var forward = light.transform.up.normalized;
            return new Vector2(forward.x, forward.y);
        }

        private float GetLightRotationAngle(Component light)
        {
            var dir = GetLightDirection(light);
            return Mathf.Atan2(dir.y, dir.x);
        }

        private float GetLightFalloffIntensity(Component light)
        {
            var prop = light.GetType().GetProperty("falloffIntensity");
            if (prop == null)
            {
                return 0.5f;
            }

            return (float)prop.GetValue(light);
        }

        private float GetLightIntensity(Component light)
        {
            var prop = light.GetType().GetProperty("intensity");
            if (prop == null)
            {
                return 0f;
            }

            return (float)prop.GetValue(light);
        }

        public bool TryGetLightCone(out Vector2 origin, out float outerRadius, out float outerAngle, out Vector2 direction)
        {
            origin = Vector2.zero;
            outerRadius = 0f;
            outerAngle = 360f;
            direction = Vector2.up;

            if (sourceLight == null || !ShouldRenderMask(sourceLight))
            {
                return false;
            }

            origin = sourceLight.transform.position;
            outerRadius = Mathf.Max(0.01f, GetPointLightOuterRadius(sourceLight));
            outerAngle = Mathf.Max(0.0f, GetPointLightOuterAngle(sourceLight));
            direction = GetLightDirection(sourceLight);
            return true;
        }


        private float GetEffectiveIntensity(Component light)
        {
            return useLightIntensity ? GetLightIntensity(light) : overrideIntensity;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawDebugGizmos || sourceLight == null)
            {
                return;
            }

            float innerRadius = Mathf.Max(0f, GetPointLightInnerRadius(sourceLight));
            float outerRadius = Mathf.Max(innerRadius + 0.01f, GetPointLightOuterRadius(sourceLight));
            float outerAngle = Mathf.Max(0.0f, GetPointLightOuterAngle(sourceLight));
            float lightRotation = GetLightRotationAngle(sourceLight);
            Vector3 pos = sourceLight.transform.position;

            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.7f);
            Gizmos.DrawWireSphere(pos, outerRadius);
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
            Gizmos.DrawWireSphere(pos, innerRadius);

            if (outerAngle < 359.9f)
            {
                float half = Mathf.Deg2Rad * (outerAngle * 0.5f);
                Vector3 left = pos + new Vector3(Mathf.Cos(lightRotation - half), Mathf.Sin(lightRotation - half), 0f) * outerRadius;
                Vector3 right = pos + new Vector3(Mathf.Cos(lightRotation + half), Mathf.Sin(lightRotation + half), 0f) * outerRadius;
                Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.7f);
                Gizmos.DrawLine(pos, left);
                Gizmos.DrawLine(pos, right);
            }

            if (worldVertices.Count > 2)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.7f);
                for (int i = 1; i < worldVertices.Count; i++)
                {
                    Gizmos.DrawLine(pos, worldVertices[i]);
                }
                for (int i = 1; i < worldVertices.Count - 1; i++)
                {
                    Gizmos.DrawLine(worldVertices[i], worldVertices[i + 1]);
                }
                Gizmos.DrawLine(worldVertices[worldVertices.Count - 1], worldVertices[1]);
            }
        }
    }
}
