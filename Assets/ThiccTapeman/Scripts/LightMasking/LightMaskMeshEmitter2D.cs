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
        public bool forceSoftFalloff = true;
        public bool useLightIntensity = true;
        public bool hideInSceneView = true;
        [Range(0f, 8f)] public float overrideIntensity = 1f;
        [Range(0f, 8f)] public float intensityScale = 1f;
        [Range(0.1f, 8f)] public float falloffExponent = 1f;
        [Range(0f, 8f)] public float falloffBoost = 1f;
        [Header("Freeform Edge Fade")]
        public bool overrideFreeformFalloff = false;
        [Range(0f, 5f)] public float freeformFalloffSize = 0.25f;
        public bool useMaterialFalloffOnly = false;
        public bool clampFalloffToMaterial = false;
        [Range(1f, 6f)] public float miterLimit = 2f;
        [Header("Pixelated Outline")]
        public bool pixelateWorldGrid = false;
        [Range(0.01f, 2f)] public float worldPixelSize = 0.1f;
        public bool rebuildEveryFrame = true;
        public bool rebuildOnLightChange = true;
        public bool useUpdateManager = true;
        public bool drawDebugGizmos = true;
        public bool autoEnableRenderer = true;

        private const float AngleEpsilon = 0.0001f;
        private readonly List<Segment> segments = new List<Segment>();
        private readonly List<RayHit> rayHits = new List<RayHit>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector3> worldVertices = new List<Vector3>();

        private Mesh mesh;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Type light2DType;
        private Type shadowCaster2DType;
        private bool needsRebuild = true;
        private LightState lastLightState;
        private bool managedByManager;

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

        private struct LightState
        {
            public int lightId;
            public bool renderMask;
            public Vector3 position;
            public Quaternion rotation;
            public float outerRadius;
            public float outerAngle;
            public float intensity;
            public float falloff;
            public int shapeHash;
        }

        private void Awake()
        {
            EnsureSetup();
            needsRebuild = true;
        }

        private void OnEnable()
        {
            EnsureSetup();
            ApplySceneVisibility();
            needsRebuild = true;
            if (useUpdateManager)
            {
                LightMaskMeshUpdateManager2D.GetInstance().Register(this);
            }
            else
            {
                RebuildIfNeeded();
            }
        }

        private void OnDisable()
        {
            if (managedByManager && LightMaskMeshUpdateManager2D.Instance != null)
            {
                LightMaskMeshUpdateManager2D.Instance.Unregister(this);
            }
            managedByManager = false;
        }

        private void LateUpdate()
        {
            if (managedByManager)
            {
                return;
            }
            SyncRendererState();
            if (!rebuildEveryFrame)
            {
                RebuildIfNeeded();
                return;
            }

            Rebuild();
        }

        private void Update()
        {
            if (managedByManager)
            {
                return;
            }
            SyncRendererState();
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                EnsureSetup();
                ApplySceneVisibility();
                needsRebuild = true;
                RebuildIfNeeded();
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

        private void ApplySceneVisibility()
        {
#if UNITY_EDITOR
            if (Application.isPlaying)
            {
                return;
            }

            if (hideInSceneView)
            {
                UnityEditor.SceneVisibilityManager.instance.Hide(gameObject, true);
                UnityEditor.SceneVisibilityManager.instance.DisablePicking(gameObject, true);
            }
            else
            {
                UnityEditor.SceneVisibilityManager.instance.Show(gameObject, true);
                UnityEditor.SceneVisibilityManager.instance.DisablePicking(gameObject, false);
            }
#endif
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

            CollectSegments();
            BuildVisibilityMesh();
            ApplyMaterialProperties();
        }

        public void ManagedUpdate()
        {
            SyncRendererState();
            RebuildIfNeeded();
        }

        public bool NeedsManagedUpdate()
        {
            if (!isActiveAndEnabled)
            {
                return false;
            }

            if (rebuildEveryFrame)
            {
                return true;
            }

            if (needsRebuild)
            {
                return true;
            }

            if (!rebuildOnLightChange)
            {
                return false;
            }

            if (sourceLight == null)
            {
                return lastLightState.lightId != 0 || lastLightState.renderMask;
            }

            if (sourceLight.transform.position != lastLightState.position)
            {
                return true;
            }

            if (sourceLight.transform.rotation != lastLightState.rotation)
            {
                return true;
            }

            float outerRadius = GetLightOuterRadius(sourceLight);
            if (!Mathf.Approximately(outerRadius, lastLightState.outerRadius))
            {
                return true;
            }

            float outerAngle = GetLightOuterAngle(sourceLight);
            if (!Mathf.Approximately(outerAngle, lastLightState.outerAngle))
            {
                return true;
            }

            float intensity = GetEffectiveIntensity(sourceLight);
            if (!Mathf.Approximately(intensity, lastLightState.intensity))
            {
                return true;
            }

            float falloff = GetFreeformFalloffSize(sourceLight);
            if (!Mathf.Approximately(falloff, lastLightState.falloff))
            {
                return true;
            }

            int shapeHash = GetLightShapeHash(sourceLight);
            if (shapeHash != lastLightState.shapeHash)
            {
                return true;
            }

            return false;
        }

        public void SetManagedUpdate(bool managed)
        {
            managedByManager = managed;
        }

        public void MarkDirty()
        {
            needsRebuild = true;
        }

        private void RebuildIfNeeded()
        {
            if (!rebuildOnLightChange && !needsRebuild)
            {
                return;
            }

            if (rebuildOnLightChange && LightStateChanged())
            {
                needsRebuild = true;
            }

            if (!needsRebuild)
            {
                return;
            }

            needsRebuild = false;
            Rebuild();
        }

        private bool LightStateChanged()
        {
            if (sourceLight == null)
            {
                bool wasRendering = lastLightState.lightId != 0 || lastLightState.renderMask;
                lastLightState = default;
                return wasRendering;
            }

            LightState current = new LightState
            {
                lightId = sourceLight.GetInstanceID(),
                renderMask = ShouldRenderMask(sourceLight),
                position = sourceLight.transform.position,
                rotation = sourceLight.transform.rotation,
                outerRadius = GetLightOuterRadius(sourceLight),
                outerAngle = GetLightOuterAngle(sourceLight),
                intensity = GetEffectiveIntensity(sourceLight),
                falloff = GetFreeformFalloffSize(sourceLight),
                shapeHash = GetLightShapeHash(sourceLight)
            };

            bool changed =
                current.lightId != lastLightState.lightId ||
                current.renderMask != lastLightState.renderMask ||
                current.position != lastLightState.position ||
                current.rotation != lastLightState.rotation ||
                !Mathf.Approximately(current.outerRadius, lastLightState.outerRadius) ||
                !Mathf.Approximately(current.outerAngle, lastLightState.outerAngle) ||
                !Mathf.Approximately(current.intensity, lastLightState.intensity) ||
                !Mathf.Approximately(current.falloff, lastLightState.falloff) ||
                current.shapeHash != lastLightState.shapeHash;

            lastLightState = current;
            return changed;
        }

        private void CollectSegments()
        {
            segments.Clear();
            CollectLightBoundarySegments();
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

        private void CollectLightBoundarySegments()
        {
            if (sourceLight == null)
            {
                return;
            }

            if (IsFreeformLight(sourceLight))
            {
                Vector3[] path = GetLightShapePath(sourceLight);
                if (path == null || path.Length < 2)
                {
                    return;
                }

                AddBoundarySegmentsFromPath(path, sourceLight.transform);
                return;
            }

            if (!IsSpriteLight(sourceLight))
            {
                return;
            }

            Sprite sprite = GetLightSprite(sourceLight);
            if (sprite == null)
            {
                return;
            }

            int shapeCount = sprite.GetPhysicsShapeCount();
            if (shapeCount > 0)
            {
                List<Vector2> shape = new List<Vector2>();
                for (int i = 0; i < shapeCount; i++)
                {
                    shape.Clear();
                    sprite.GetPhysicsShape(i, shape);
                    AddBoundarySegmentsFromPath(shape, sourceLight.transform);
                }
                return;
            }

            Bounds bounds = sprite.bounds;
            Vector2 min = bounds.min;
            Vector2 max = bounds.max;
            Vector2[] rect =
            {
                new Vector2(min.x, min.y),
                new Vector2(max.x, min.y),
                new Vector2(max.x, max.y),
                new Vector2(min.x, max.y)
            };
            AddBoundarySegmentsFromPath(rect, sourceLight.transform);
        }

        private void AddBoundarySegmentsFromPath(Vector3[] path, Transform root)
        {
            if (path == null || path.Length < 2)
            {
                return;
            }

            for (int i = 0; i < path.Length; i++)
            {
                Vector2 localA = new Vector2(path[i].x, path[i].y);
                Vector2 localB = new Vector2(path[(i + 1) % path.Length].x, path[(i + 1) % path.Length].y);
                Vector2 worldA = root.TransformPoint(localA);
                Vector2 worldB = root.TransformPoint(localB);
                segments.Add(new Segment { a = worldA, b = worldB });
            }
        }

        private void AddBoundarySegmentsFromPath(IList<Vector2> path, Transform root)
        {
            if (path == null || path.Count < 2)
            {
                return;
            }

            for (int i = 0; i < path.Count; i++)
            {
                Vector2 localA = path[i];
                Vector2 localB = path[(i + 1) % path.Count];
                Vector2 worldA = root.TransformPoint(localA);
                Vector2 worldB = root.TransformPoint(localB);
                segments.Add(new Segment { a = worldA, b = worldB });
            }
        }

        private void BuildVisibilityMesh()
        {
            rayHits.Clear();
            vertices.Clear();
            triangles.Clear();
            worldVertices.Clear();
            colors.Clear();

            Vector2 origin = sourceLight.transform.position;
            float outerRadius = Mathf.Max(0.01f, GetLightOuterRadius(sourceLight));
            float outerAngle = Mathf.Max(0.0f, GetLightOuterAngle(sourceLight));
            float lightRotation = GetLightRotationAngle(sourceLight);
            bool useCone = IsPointLight(sourceLight) && outerAngle < 359.9f;

            if (IsFreeformLight(sourceLight) && TryGetFreeformWorldPath(out Vector2[] freeformPath))
            {
                float falloffSize = Mathf.Max(0f, GetFreeformFalloffSize(sourceLight));
                float materialFalloff = GetMaterialEdgeFadeSize();
                if (useMaterialFalloffOnly && materialFalloff > 0f)
                {
                    falloffSize = materialFalloff;
                }
                else if (clampFalloffToMaterial && materialFalloff > 0f)
                {
                    falloffSize = Mathf.Min(falloffSize, materialFalloff);
                }
                else
                {
                    falloffSize = Mathf.Max(falloffSize, materialFalloff);
                }
                if (overrideFreeformFalloff && freeformFalloffSize > 0f)
                {
                    falloffSize = Mathf.Max(falloffSize, freeformFalloffSize);
                }
                BuildFreeformMesh(freeformPath, falloffSize);
                return;
            }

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

            SetSolidColors(vertices.Count, 1f);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
        }

        private void BuildCircle(Vector2 origin, float radius, int segmentsCount, bool useCone, float outerAngle, float lightRotation)
        {
            worldVertices.Clear();
            vertices.Clear();
            triangles.Clear();
            colors.Clear();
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

            SetSolidColors(vertices.Count, 1f);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
        }

        private void BuildFreeformMesh(Vector2[] worldPath, float falloffSize)
        {
            if (worldPath == null || worldPath.Length < 3)
            {
                return;
            }

            worldVertices.Clear();
            vertices.Clear();
            triangles.Clear();
            colors.Clear();

            Vector2 centroid = GetCentroid(worldPath);
            worldVertices.Add(centroid);
            colors.Add(new Color(1f, 1f, 1f, 1f));

            for (int i = 0; i < worldPath.Length; i++)
            {
                worldVertices.Add(worldPath[i]);
                colors.Add(new Color(1f, 1f, 1f, 1f));
            }

            for (int i = 0; i < worldPath.Length; i++)
            {
                int a = 1 + i;
                int b = 1 + ((i + 1) % worldPath.Length);
                triangles.Add(0);
                triangles.Add(a);
                triangles.Add(b);
            }

            if (falloffSize > 0.0001f)
            {
                int outerStart = worldVertices.Count;
                Vector2[] normals = ComputePerVertexNormals(worldPath, miterLimit);
                for (int i = 0; i < worldPath.Length; i++)
                {
                    Vector2 offset = normals[i] * falloffSize;
                    Vector2 toPoint = worldPath[i] - centroid;
                    if (Vector2.Dot(offset, toPoint) < 0f)
                    {
                        offset = -offset;
                    }
                    worldVertices.Add(worldPath[i] + offset);
                    colors.Add(new Color(1f, 1f, 1f, 0f));
                }

                for (int i = 0; i < worldPath.Length; i++)
                {
                    int innerA = 1 + i;
                    int innerB = 1 + ((i + 1) % worldPath.Length);
                    int outerA = outerStart + i;
                    int outerB = outerStart + ((i + 1) % worldPath.Length);
                    triangles.Add(innerA);
                    triangles.Add(outerA);
                    triangles.Add(outerB);
                    triangles.Add(innerA);
                    triangles.Add(outerB);
                    triangles.Add(innerB);
                }
            }

            ConvertWorldToLocalVertices();

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetColors(colors);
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

            float innerRadius = Mathf.Max(0f, GetLightInnerRadius(sourceLight));
            float outerRadius = Mathf.Max(innerRadius + 0.01f, GetLightOuterRadius(sourceLight));
            float innerAngle = Mathf.Max(0f, GetLightInnerAngle(sourceLight));
            float outerAngle = Mathf.Max(innerAngle + 0.01f, GetLightOuterAngle(sourceLight));
            Vector2 lightDir = GetLightDirection(sourceLight);

            propertyBlock.SetVector("_LightPos", sourceLight.transform.position);
            propertyBlock.SetFloat("_InnerRadius", innerRadius);
            propertyBlock.SetFloat("_OuterRadius", outerRadius);
            propertyBlock.SetVector("_LightDir", lightDir);
            propertyBlock.SetFloat("_InnerAngle", innerAngle);
            propertyBlock.SetFloat("_OuterAngle", outerAngle);
            propertyBlock.SetFloat("_UseAngle", outerAngle < 359.9f ? 1f : 0f);
            bool isFreeform = IsFreeformLight(sourceLight);
            bool useHardMask = isFreeform || (hardMask && !forceSoftFalloff);
            propertyBlock.SetFloat("_HardMask", useHardMask ? 1f : 0f);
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
                Vector3 world = worldVertices[i];
                if (pixelateWorldGrid)
                {
                    float size = Mathf.Max(0.0001f, worldPixelSize);
                    world.x = Mathf.Round(world.x / size) * size;
                    world.y = Mathf.Round(world.y / size) * size;
                }
                vertices.Add(inverse.MultiplyPoint3x4(world));
            }
        }

        private void SetSolidColors(int count, float alpha)
        {
            colors.Clear();
            for (int i = 0; i < count; i++)
            {
                colors.Add(new Color(1f, 1f, 1f, alpha));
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

        private static Vector3[] GetLightShapePath(Component light)
        {
            if (light == null)
            {
                return null;
            }

            var prop = light.GetType().GetProperty("shapePath");
            return prop != null ? prop.GetValue(light) as Vector3[] : null;
        }

        private static Sprite GetLightSprite(Component light)
        {
            if (light == null)
            {
                return null;
            }

            var type = light.GetType();
            var prop = type.GetProperty("lightCookieSprite")
                       ?? type.GetProperty("lightSprite")
                       ?? type.GetProperty("sprite");
            return prop != null ? prop.GetValue(light) as Sprite : null;
        }

        private int GetLightShapeHash(Component light)
        {
            if (light == null)
            {
                return 0;
            }

            if (IsFreeformLight(light))
            {
                Vector3[] path = GetLightShapePath(light);
                if (path == null || path.Length == 0)
                {
                    return 0;
                }

                int hash = 17;
                for (int i = 0; i < path.Length; i++)
                {
                    hash = hash * 31 + path[i].GetHashCode();
                }
                return hash;
            }

            if (IsSpriteLight(light))
            {
                Sprite sprite = GetLightSprite(light);
                return sprite != null ? sprite.GetInstanceID() : 0;
            }

            return 0;
        }

        private bool TryGetLightBoundaryRadius(Component light, out float radius)
        {
            radius = 0f;
            if (light == null)
            {
                return false;
            }

            Vector2 origin = light.transform.position;
            bool found = false;

            if (IsFreeformLight(light))
            {
                Vector3[] path = GetLightShapePath(light);
                if (path != null && path.Length > 0)
                {
                    for (int i = 0; i < path.Length; i++)
                    {
                        Vector2 world = light.transform.TransformPoint(path[i]);
                        radius = Mathf.Max(radius, (world - origin).magnitude);
                    }

                    found = radius > 0f;
                }
            }
            else if (IsSpriteLight(light))
            {
                Sprite sprite = GetLightSprite(light);
                if (sprite != null)
                {
                    int shapeCount = sprite.GetPhysicsShapeCount();
                    if (shapeCount > 0)
                    {
                        List<Vector2> shape = new List<Vector2>();
                        for (int i = 0; i < shapeCount; i++)
                        {
                            shape.Clear();
                            sprite.GetPhysicsShape(i, shape);
                            for (int p = 0; p < shape.Count; p++)
                            {
                                Vector2 world = light.transform.TransformPoint(shape[p]);
                                radius = Mathf.Max(radius, (world - origin).magnitude);
                            }
                        }

                        found = radius > 0f;
                    }
                    else
                    {
                        Bounds bounds = sprite.bounds;
                        Vector2[] rect =
                        {
                            new Vector2(bounds.min.x, bounds.min.y),
                            new Vector2(bounds.max.x, bounds.min.y),
                            new Vector2(bounds.max.x, bounds.max.y),
                            new Vector2(bounds.min.x, bounds.max.y)
                        };
                        for (int i = 0; i < rect.Length; i++)
                        {
                            Vector2 world = light.transform.TransformPoint(rect[i]);
                            radius = Mathf.Max(radius, (world - origin).magnitude);
                        }

                        found = radius > 0f;
                    }
                }
            }

            return found;
        }

        private float GetFreeformFalloffSize(Component light)
        {
            if (light == null)
            {
                return 0f;
            }

            var type = light.GetType();
            var prop = type.GetProperty("shapeLightFalloffSize")
                       ?? type.GetProperty("shapeLightFalloffRadius")
                       ?? type.GetProperty("falloffSize");
            if (prop == null)
            {
                return 0f;
            }

            return (float)prop.GetValue(light);
        }

        private float GetMaterialEdgeFadeSize()
        {
            if (maskMaterial == null)
            {
                return 0f;
            }

            if (!maskMaterial.HasProperty("_EdgeFade") || !maskMaterial.HasProperty("_EdgeFadeWidth"))
            {
                return 0f;
            }

            float edgeFade = Mathf.Max(0f, maskMaterial.GetFloat("_EdgeFade"));
            if (edgeFade <= 0f)
            {
                return 0f;
            }

            return Mathf.Max(0f, maskMaterial.GetFloat("_EdgeFadeWidth") * edgeFade);
        }

        private Vector2 GetCentroid(Vector2[] points)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
            {
                sum += points[i];
            }

            return sum / Mathf.Max(1, points.Length);
        }

        private Vector2[] ComputePerVertexNormals(Vector2[] points, float miterClamp)
        {
            int count = points.Length;
            Vector2[] normals = new Vector2[count];
            if (count < 3)
            {
                for (int i = 0; i < count; i++)
                {
                    normals[i] = Vector2.up;
                }
                return normals;
            }

            float area = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % count];
                area += (a.x * b.y - b.x * a.y);
            }
            bool clockwise = area < 0f;

            miterClamp = Mathf.Max(1f, miterClamp);
            for (int i = 0; i < count; i++)
            {
                Vector2 prev = points[(i - 1 + count) % count];
                Vector2 curr = points[i];
                Vector2 next = points[(i + 1) % count];

                Vector2 edgeA = (curr - prev).normalized;
                Vector2 edgeB = (next - curr).normalized;

                Vector2 normalA = clockwise ? new Vector2(edgeA.y, -edgeA.x) : new Vector2(-edgeA.y, edgeA.x);
                Vector2 normalB = clockwise ? new Vector2(edgeB.y, -edgeB.x) : new Vector2(-edgeB.y, edgeB.x);

                Vector2 avg = (normalA + normalB);
                if (avg.sqrMagnitude < 0.0001f)
                {
                    avg = normalB;
                }
                Vector2 miter = avg.normalized;
                float denom = Mathf.Max(0.1f, Vector2.Dot(miter, normalA));
                float miterLength = Mathf.Min(1f / denom, miterClamp);
                normals[i] = miter * miterLength;
            }

            return normals;
        }

        private string GetLightTypeName(Component light)
        {
            var prop = light.GetType().GetProperty("lightType");
            if (prop == null)
            {
                return null;
            }

            var value = prop.GetValue(light);
            return value != null ? value.ToString() : null;
        }

        private bool IsPointLight(Component light)
        {
            return GetLightTypeName(light) == "Point";
        }

        private bool IsFreeformLight(Component light)
        {
            return GetLightTypeName(light) == "Freeform";
        }

        private bool IsSpriteLight(Component light)
        {
            return GetLightTypeName(light) == "Sprite";
        }

        private bool IsSupportedLight(Component light)
        {
            return IsPointLight(light) || IsFreeformLight(light) || IsSpriteLight(light);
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
            if (!IsSupportedLight(light) || !IsLightEnabled(light))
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

        private float GetLightOuterRadius(Component light)
        {
            if (IsPointLight(light))
            {
                return GetPointLightOuterRadius(light);
            }

            if (TryGetLightBoundaryRadius(light, out float boundaryRadius))
            {
                return boundaryRadius;
            }

            float fallback = GetPointLightOuterRadius(light);
            return fallback > 0f ? fallback : 0f;
        }

        private float GetLightInnerRadius(Component light)
        {
            if (IsPointLight(light))
            {
                return GetPointLightInnerRadius(light);
            }

            return 0f;
        }

        private float GetLightOuterAngle(Component light)
        {
            if (IsPointLight(light))
            {
                return GetPointLightOuterAngle(light);
            }

            return 360f;
        }

        private float GetLightInnerAngle(Component light)
        {
            if (IsPointLight(light))
            {
                return GetPointLightInnerAngle(light);
            }

            return 0f;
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
            outerRadius = Mathf.Max(0.01f, GetLightOuterRadius(sourceLight));
            outerAngle = Mathf.Max(0.0f, GetLightOuterAngle(sourceLight));
            direction = GetLightDirection(sourceLight);
            return true;
        }

        public bool TryGetFreeformWorldPath(out Vector2[] worldPath)
        {
            worldPath = null;
            if (sourceLight == null || !ShouldRenderMask(sourceLight) || !IsFreeformLight(sourceLight))
            {
                return false;
            }

            Vector3[] localPath = GetLightShapePath(sourceLight);
            if (localPath == null || localPath.Length < 3)
            {
                return false;
            }

            worldPath = new Vector2[localPath.Length];
            for (int i = 0; i < localPath.Length; i++)
            {
                worldPath[i] = sourceLight.transform.TransformPoint(localPath[i]);
            }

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

            float innerRadius = Mathf.Max(0f, GetLightInnerRadius(sourceLight));
            float outerRadius = Mathf.Max(innerRadius + 0.01f, GetLightOuterRadius(sourceLight));
            float outerAngle = Mathf.Max(0.0f, GetLightOuterAngle(sourceLight));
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
