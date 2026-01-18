using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ThiccTapeman.LevelSystem
{
    /// <summary>
    /// MonoBehaviour wrapper for a level section that can be baked to data.
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelSection : MonoBehaviour
    {
        public LevelSectionSO sectionData;
        public Transform tilemapRoot;
        public Transform prefabRoot;
        public LevelSection needSectionAhead;
        public LevelSection needSectionBehind;

        public bool useSectionBounds = true;
        public bool useDataBounds = true;
        [SerializeField] private Bounds sectionBounds;

        public Bounds GetWorldBounds()
        {
            if (useSectionBounds && sectionBounds.size != Vector3.zero)
            {
                return sectionBounds;
            }

            if (useDataBounds && sectionData != null && sectionData.localBounds.size != Vector3.zero)
            {
                return TransformBounds(transform, sectionData.localBounds);
            }

            return CalculateSceneBounds();
        }

        public void BakeToData()
        {
            if (sectionData == null)
            {
                return;
            }

            if (tilemapRoot == null)
            {
                tilemapRoot = GetOrCreateChild("Tilemaps");
            }

            EnsureGridComponent(tilemapRoot);

            if (prefabRoot == null)
            {
                prefabRoot = GetOrCreateChild("Prefabs");
            }

            sectionData.tilemapLayers.Clear();
            sectionData.prefabPlacements.Clear();

            Tilemap[] tilemaps = GetTilemapsForBake();
            foreach (Tilemap tilemap in tilemaps)
            {
                if (tilemap == null)
                {
                    continue;
                }

                if (tilemapRoot == null && prefabRoot != null && tilemap.transform.IsChildOf(prefabRoot))
                {
                    continue;
                }

                BoundsInt bounds = tilemap.cellBounds;
                TileBase[] tiles = tilemap.GetTilesBlock(bounds);
                TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
                bool hasTilemapCollider = tilemap.GetComponent<TilemapCollider2D>() != null;
                Transform referenceRoot = tilemapRoot != null ? tilemapRoot : transform;

                LevelSectionSO.TilemapLayerData layer = new LevelSectionSO.TilemapLayerData
                {
                    name = tilemap.gameObject.name,
                    origin = bounds.position,
                    size = bounds.size,
                    tiles = tiles,
                    localPosition = referenceRoot.InverseTransformPoint(tilemap.transform.position),
                    localEulerAngles = (Quaternion.Inverse(referenceRoot.rotation) * tilemap.transform.rotation).eulerAngles,
                    localScale = GetRelativeScale(tilemap.transform, referenceRoot),
                    color = tilemap.color,
                    tileAnchor = tilemap.tileAnchor,
                    unityLayer = tilemap.gameObject.layer,
                    sortingLayerId = renderer != null ? renderer.sortingLayerID : 0,
                    sortingOrder = renderer != null ? renderer.sortingOrder : 0,
                    hasTilemapCollider = hasTilemapCollider
                };

                sectionData.tilemapLayers.Add(layer);
            }

            Transform[] prefabChildren = prefabRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < prefabChildren.Length; i++)
            {
                Transform child = prefabChildren[i];
                if (child == prefabRoot || !ShouldBakePrefabTransform(child))
                {
                    continue;
                }

                GameObject prefab = GetSourcePrefab(child.gameObject);
                if (prefab == null)
                {
                    continue;
                }

                Renderer renderer = child.GetComponent<Renderer>();
                LevelSectionSO.PrefabPlacement placement = new LevelSectionSO.PrefabPlacement
                {
                    prefab = prefab,
                    position = child.localPosition,
                    rotation = child.localRotation,
                    scale = child.localScale,
                    unityLayer = child.gameObject.layer,
                    sortingLayerId = renderer != null ? renderer.sortingLayerID : 0,
                    sortingOrder = renderer != null ? renderer.sortingOrder : 0,
                    properties = new List<LevelSectionSO.PrefabProperty>()
                };

                AddOverrideProperties(child, placement.properties);
                sectionData.prefabPlacements.Add(placement);
            }

            sectionBounds = CalculateSceneBounds();
            sectionData.localBounds = ToLocalBounds(sectionBounds);
        }

        public void ApplyFromData(bool clearExisting = true)
        {
            if (sectionData == null)
            {
                return;
            }

            if (tilemapRoot == null)
            {
                tilemapRoot = GetOrCreateChild("Tilemaps");
            }

            EnsureGridComponent(tilemapRoot);

            if (prefabRoot == null)
            {
                prefabRoot = GetOrCreateChild("Prefabs");
            }

            if (clearExisting)
            {
                ClearChildren(tilemapRoot);
                ClearChildren(prefabRoot);
            }

            for (int i = 0; i < sectionData.tilemapLayers.Count; i++)
            {
                LevelSectionSO.TilemapLayerData layer = sectionData.tilemapLayers[i];
                Tilemap tilemap = clearExisting
                    ? CreateTilemap(layer.name)
                    : GetOrCreateTilemap(layer.name);
                tilemap.transform.localPosition = layer.localPosition;
                tilemap.transform.localEulerAngles = layer.localEulerAngles;
                tilemap.transform.localScale = layer.localScale;
                tilemap.gameObject.layer = layer.unityLayer;
                tilemap.color = layer.color;
                tilemap.tileAnchor = layer.tileAnchor;

                TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
                if (renderer != null)
                {
                    renderer.sortingLayerID = layer.sortingLayerId;
                    renderer.sortingOrder = layer.sortingOrder;
                }

                BoundsInt bounds = new BoundsInt(layer.origin, layer.size);
                tilemap.ClearAllTiles();
                tilemap.SetTilesBlock(bounds, layer.tiles);

                if (layer.hasTilemapCollider)
                {
                    EnsureCompositeTilemapCollider(tilemap);
                }
            }

            for (int i = 0; i < sectionData.prefabPlacements.Count; i++)
            {
                LevelSectionSO.PrefabPlacement placement = sectionData.prefabPlacements[i];
                if (placement.prefab == null)
                {
                    continue;
                }

                GameObject instance = InstantiatePrefab(placement.prefab, prefabRoot);
                instance.transform.localPosition = placement.position;
                instance.transform.localRotation = placement.rotation;
                instance.transform.localScale = placement.scale;
                instance.gameObject.layer = placement.unityLayer;
                RestoreChildLayersFromPrefab(instance, placement.prefab);
                ApplySortingLayer(instance, placement.sortingLayerId, placement.sortingOrder);
                ApplyProperties(instance, placement.properties);
            }

            sectionBounds = CalculateSceneBounds();
        }

        public void SetSectionActive(bool active)
        {
            gameObject.SetActive(active);
        }

        public bool IsLoaded()
        {
            bool hasTilemaps = tilemapRoot != null && tilemapRoot.childCount > 0;
            bool hasPrefabs = prefabRoot != null && prefabRoot.childCount > 0;
            return hasTilemaps || hasPrefabs;
        }

        public void UnloadSectionContents()
        {
            ClearChildren(tilemapRoot);
            ClearChildren(prefabRoot);
        }

        private Bounds CalculateSceneBounds()
        {
            bool hasBounds = false;
            Bounds result = new Bounds(transform.position, Vector3.zero);

            Tilemap[] tilemaps = GetTilemapsForBake();
            float largestArea = -1f;
            for (int i = 0; i < tilemaps.Length; i++)
            {
                Tilemap tilemap = tilemaps[i];
                if (tilemap == null)
                {
                    continue;
                }

                if (tilemapRoot == null && prefabRoot != null && tilemap.transform.IsChildOf(prefabRoot))
                {
                    continue;
                }

                Bounds localBounds = tilemap.localBounds;
                Bounds world = TransformBounds(tilemap.transform, localBounds);
                float area = world.size.x * world.size.y;
                if (area > largestArea)
                {
                    largestArea = area;
                    result = world;
                    hasBounds = true;
                }
            }

            if (!hasBounds && prefabRoot != null)
            {
                Renderer[] renderers = prefabRoot.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer renderer in renderers)
                {
                    if (!hasBounds)
                    {
                        result = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        result.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (!hasBounds)
            {
                result = new Bounds(transform.position, Vector3.one);
            }

            return result;
        }

        private Bounds ToLocalBounds(Bounds worldBounds)
        {
            Vector3 localCenter = transform.InverseTransformPoint(worldBounds.center);
            Vector3 localExtents = worldBounds.extents;
            Vector3 axisX = transform.InverseTransformVector(localExtents.x, 0f, 0f);
            Vector3 axisY = transform.InverseTransformVector(0f, localExtents.y, 0f);
            Vector3 axisZ = transform.InverseTransformVector(0f, 0f, localExtents.z);

            localExtents.x = Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x);
            localExtents.y = Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y);
            localExtents.z = Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z);

            return new Bounds(localCenter, localExtents * 2f);
        }

        private Transform GetOrCreateChild(string name)
        {
            Transform child = transform.Find(name);
            if (child != null)
            {
                return child;
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        public Transform GetOrCreatePrefabRoot()
        {
            if (prefabRoot == null)
            {
                prefabRoot = GetOrCreateChild("Prefabs");
            }

            return prefabRoot;
        }

        private Tilemap GetOrCreateTilemap(string name)
        {
            Transform existing = tilemapRoot.Find(name);
            if (existing != null)
            {
                return existing.GetComponent<Tilemap>();
            }

            GameObject layer = new GameObject(name);
            layer.transform.SetParent(tilemapRoot, false);
            Tilemap tilemap = layer.AddComponent<Tilemap>();
            layer.AddComponent<TilemapRenderer>();
            return tilemap;
        }

        private Tilemap CreateTilemap(string name)
        {
            GameObject layer = new GameObject(name);
            layer.transform.SetParent(tilemapRoot, false);
            Tilemap tilemap = layer.AddComponent<Tilemap>();
            layer.AddComponent<TilemapRenderer>();
            return tilemap;
        }

        private void EnsureCompositeTilemapCollider(Tilemap tilemap)
        {
            if (tilemap == null)
            {
                return;
            }

            TilemapCollider2D tilemapCollider = tilemap.GetComponent<TilemapCollider2D>();
            if (tilemapCollider == null)
            {
                tilemapCollider = tilemap.gameObject.AddComponent<TilemapCollider2D>();
            }

            CompositeCollider2D composite = tilemap.GetComponent<CompositeCollider2D>();
            if (composite == null)
            {
                composite = tilemap.gameObject.AddComponent<CompositeCollider2D>();
            }

            Rigidbody2D body = tilemap.GetComponent<Rigidbody2D>();
            if (body == null)
            {
                body = tilemap.gameObject.AddComponent<Rigidbody2D>();
            }

            body.bodyType = RigidbodyType2D.Static;
            body.simulated = true;
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        }

        private Tilemap[] GetTilemapsForBake()
        {
            HashSet<Tilemap> results = new HashSet<Tilemap>();

            if (tilemapRoot != null)
            {
                Tilemap[] rooted = tilemapRoot.GetComponentsInChildren<Tilemap>(true);
                for (int i = 0; i < rooted.Length; i++)
                {
                    results.Add(rooted[i]);
                }
            }

            Tilemap[] all = GetComponentsInChildren<Tilemap>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Tilemap tilemap = all[i];
                if (tilemap == null)
                {
                    continue;
                }

                if (prefabRoot != null && tilemap.transform.IsChildOf(prefabRoot))
                {
                    continue;
                }

                results.Add(tilemap);
            }

            Tilemap[] array = new Tilemap[results.Count];
            results.CopyTo(array);
            return array;
        }

        private Vector3 GetRelativeScale(Transform target, Transform referenceRoot)
        {
            if (referenceRoot == null)
            {
                return target.localScale;
            }

            Vector3 rootScale = referenceRoot.lossyScale;
            Vector3 worldScale = target.lossyScale;
            return new Vector3(
                SafeDiv(worldScale.x, rootScale.x),
                SafeDiv(worldScale.y, rootScale.y),
                SafeDiv(worldScale.z, rootScale.z));
        }

        private float SafeDiv(float numerator, float denominator)
        {
            return Mathf.Abs(denominator) < 0.0001f ? 0f : numerator / denominator;
        }

        private bool ShouldBakePrefabTransform(Transform transform)
        {
            if (transform == null)
            {
                return false;
            }

#if UNITY_EDITOR
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(transform.gameObject))
            {
                GameObject root = UnityEditor.PrefabUtility.GetNearestPrefabInstanceRoot(transform.gameObject);
                if (root != transform.gameObject)
                {
                    return false;
                }
            }
#endif

            return true;
        }

        private void EnsureGridComponent(Transform root)
        {
            if (root == null)
            {
                return;
            }

            if (root.GetComponent<UnityEngine.Grid>() == null)
            {
                root.gameObject.AddComponent<UnityEngine.Grid>();
            }
        }

        private Bounds TransformBounds(Transform target, Bounds localBounds)
        {
            Vector3 center = target.TransformPoint(localBounds.center);
            Vector3 extents = localBounds.extents;
            Vector3 axisX = target.TransformVector(extents.x, 0f, 0f);
            Vector3 axisY = target.TransformVector(0f, extents.y, 0f);
            Vector3 axisZ = target.TransformVector(0f, 0f, extents.z);

            extents.x = Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x);
            extents.y = Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y);
            extents.z = Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z);

            return new Bounds(center, extents * 2f);
        }

        private void ClearChildren(Transform root)
        {
            if (root == null)
            {
                return;
            }

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                DestroyUnityObject(root.GetChild(i).gameObject);
            }
        }

        private void DestroyUnityObject(Object obj)
        {
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private GameObject InstantiatePrefab(GameObject prefab, Transform parent)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                return (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
            }
#endif
            return Instantiate(prefab, parent);
        }

        private void ApplySortingLayer(GameObject instance, int sortingLayerId, int sortingOrder)
        {
            Renderer renderer = instance.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
        }

        private void RestoreChildLayersFromPrefab(GameObject instance, GameObject prefab)
        {
#if UNITY_EDITOR
            if (instance == null || prefab == null)
            {
                return;
            }

            Transform[] instanceChildren = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < instanceChildren.Length; i++)
            {
                Transform child = instanceChildren[i];
                if (child == null || child == instance.transform)
                {
                    continue;
                }

                GameObject source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
                if (source != null)
                {
                    child.gameObject.layer = source.layer;
                }
            }
#endif
        }

        private void ApplyProperties(GameObject instance, List<LevelSectionSO.PrefabProperty> properties)
        {
            if (properties == null || properties.Count == 0)
            {
                return;
            }

            for (int i = 0; i < properties.Count; i++)
            {
                LevelSectionSO.PrefabProperty property = properties[i];
                if (property == null || string.IsNullOrEmpty(property.name))
                {
                    continue;
                }

                object value = GetPropertyValue(property);
                Component target = FindTargetComponent(instance, property);
                if (target != null)
                {
                    TrySetMember(target, property.name, value);
                }
            }
        }

        private object GetPropertyValue(LevelSectionSO.PrefabProperty property)
        {
            switch (property.type)
            {
                case LevelSectionSO.PrefabPropertyType.Float:
                    return property.floatValue;
                case LevelSectionSO.PrefabPropertyType.Bool:
                    return property.boolValue;
                case LevelSectionSO.PrefabPropertyType.String:
                    return property.stringValue;
                case LevelSectionSO.PrefabPropertyType.Object:
                    return property.objectValue;
                case LevelSectionSO.PrefabPropertyType.Vector2:
                    return property.vector2Value;
                case LevelSectionSO.PrefabPropertyType.Vector3:
                    return property.vector3Value;
                case LevelSectionSO.PrefabPropertyType.Color:
                    return property.colorValue;
                case LevelSectionSO.PrefabPropertyType.Enum:
                    return ResolveEnumValue(property);
                default:
                    return property.intValue;
            }
        }

        private bool TrySetMember(Component component, string memberName, object value)
        {
            var flags = System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic;

            var type = component.GetType();
            var field = type.GetField(memberName, flags);
            if (field != null && CanAssignValue(field.FieldType, value))
            {
                field.SetValue(component, value);
                return true;
            }

            var property = type.GetProperty(memberName, flags);
            if (property != null && property.CanWrite && CanAssignValue(property.PropertyType, value))
            {
                property.SetValue(component, value, null);
                return true;
            }

            return false;
        }

        private bool CanAssignValue(System.Type targetType, object value)
        {
            if (value == null)
            {
                return !targetType.IsValueType;
            }

            if (targetType.IsEnum && value is int)
            {
                return true;
            }

            return targetType.IsAssignableFrom(value.GetType());
        }

        private object ResolveEnumValue(LevelSectionSO.PrefabProperty property)
        {
            if (string.IsNullOrEmpty(property.enumTypeName))
            {
                return property.enumIntValue;
            }

            System.Type enumType = System.Type.GetType(property.enumTypeName);
            if (enumType == null || !enumType.IsEnum)
            {
                return property.enumIntValue;
            }

            return System.Enum.ToObject(enumType, property.enumIntValue);
        }

        private Component FindTargetComponent(GameObject instance, LevelSectionSO.PrefabProperty property)
        {
            System.Type targetType = null;
            if (!string.IsNullOrEmpty(property.componentTypeName))
            {
                targetType = System.Type.GetType(property.componentTypeName);
            }

            if (!string.IsNullOrEmpty(property.componentPath))
            {
                Transform targetTransform = instance.transform.Find(property.componentPath);
                if (targetTransform == null)
                {
                    return null;
                }

                if (targetType != null)
                {
                    return targetTransform.GetComponent(targetType);
                }

                Component[] comps = targetTransform.GetComponents<Component>();
                return FindComponentByName(comps, property.componentTypeName);
            }

            Component[] components = instance.GetComponentsInChildren<Component>(true);
            if (targetType != null)
            {
                for (int i = 0; i < components.Length; i++)
                {
                    if (components[i] != null && targetType.IsInstanceOfType(components[i]))
                    {
                        return components[i];
                    }
                }
            }

            return FindComponentByName(components, property.componentTypeName);
        }

        private Component FindComponentByName(Component[] components, string typeName)
        {
            if (components == null || string.IsNullOrEmpty(typeName))
            {
                return null;
            }

            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null)
                {
                    continue;
                }

                var type = component.GetType();
                if (type.FullName == typeName || type.Name == typeName)
                {
                    return component;
                }
            }

            return null;
        }

        public void RecalculateBounds()
        {
            sectionBounds = CalculateSceneBounds();
        }

        public Bounds GetLocalBounds()
        {
            if (sectionData != null && sectionData.localBounds.size != Vector3.zero)
            {
                return sectionData.localBounds;
            }

            return ToLocalBounds(CalculateSceneBounds());
        }

        private GameObject GetSourcePrefab(GameObject instance)
        {
#if UNITY_EDITOR
            return UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(instance);
#else
            return instance;
#endif
        }

        private void AddOverrideProperties(Transform instanceRoot, List<LevelSectionSO.PrefabProperty> properties)
        {
            PrefabValueOverrides[] overrideSources = instanceRoot.GetComponentsInChildren<PrefabValueOverrides>(true);
            if (overrideSources == null || overrideSources.Length == 0)
            {
                return;
            }

            for (int s = 0; s < overrideSources.Length; s++)
            {
                PrefabValueOverrides overrides = overrideSources[s];
                if (overrides == null || overrides.overrides == null || overrides.overrides.Count == 0)
                {
                    continue;
                }

                for (int i = 0; i < overrides.overrides.Count; i++)
                {
                    PrefabValueOverrides.ValueOverride entry = overrides.overrides[i];
                    if (entry == null || string.IsNullOrEmpty(entry.valueName) || entry.target == null)
                    {
                        continue;
                    }

                    if (!TryGetMemberValue(entry.target, entry.valueName, out object instanceValue))
                    {
                        continue;
                    }

                    object prefabValue = null;
                    bool hasPrefabValue = false;
#if UNITY_EDITOR
                    Component sourceComponent = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(entry.target);
                    if (sourceComponent != null && TryGetMemberValue(sourceComponent, entry.valueName, out prefabValue))
                    {
                        hasPrefabValue = true;
                    }
#endif
                    if (hasPrefabValue && ValuesEqual(instanceValue, prefabValue))
                    {
                        continue;
                    }

                    if (!TryCreateProperty(entry, instanceValue, instanceRoot, out LevelSectionSO.PrefabProperty property))
                    {
                        continue;
                    }

                    properties.Add(property);
                }
            }
        }

        private bool TryGetMemberValue(Component component, string memberName, out object value)
        {
            value = null;
            if (component == null)
            {
                return false;
            }

            var flags = System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic;

            var type = component.GetType();
            var field = type.GetField(memberName, flags);
            if (field != null)
            {
                value = field.GetValue(component);
                return true;
            }

            var property = type.GetProperty(memberName, flags);
            if (property != null && property.CanRead)
            {
                value = property.GetValue(component, null);
                return true;
            }

            return false;
        }

        private bool TryCreateProperty(PrefabValueOverrides.ValueOverride entry, object value, Transform root, out LevelSectionSO.PrefabProperty property)
        {
            property = null;
            if (value == null)
            {
                return false;
            }

            property = new LevelSectionSO.PrefabProperty
            {
                name = entry.valueName,
                componentTypeName = entry.target.GetType().AssemblyQualifiedName,
                componentPath = GetTransformPath(root, entry.target.transform)
            };

            if (value is int intValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Int;
                property.intValue = intValue;
                return true;
            }

            if (value is float floatValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Float;
                property.floatValue = floatValue;
                return true;
            }

            if (value is bool boolValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Bool;
                property.boolValue = boolValue;
                return true;
            }

            if (value is string stringValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.String;
                property.stringValue = stringValue;
                return true;
            }

            if (value is UnityEngine.Object objectValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Object;
                property.objectValue = objectValue;
                return true;
            }

            if (value is Vector2 vector2Value)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Vector2;
                property.vector2Value = vector2Value;
                return true;
            }

            if (value is Vector3 vector3Value)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Vector3;
                property.vector3Value = vector3Value;
                return true;
            }

            if (value is Color colorValue)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Color;
                property.colorValue = colorValue;
                return true;
            }

            System.Type valueType = value.GetType();
            if (valueType.IsEnum)
            {
                property.type = LevelSectionSO.PrefabPropertyType.Enum;
                property.enumTypeName = valueType.AssemblyQualifiedName;
                property.enumIntValue = (int)value;
                return true;
            }

            return false;
        }

        private bool ValuesEqual(object a, object b)
        {
            if (a is UnityEngine.Object unityA && b is UnityEngine.Object unityB)
            {
                return unityA == unityB;
            }

            return Equals(a, b);
        }

        private string GetTransformPath(Transform root, Transform target)
        {
            if (root == target)
            {
                return string.Empty;
            }

            List<string> parts = new List<string>();
            Transform current = target;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
