using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ThiccTapeman.LevelSystem
{
    /// <summary>
    /// Stores baked tilemaps and prefab placements for a level section.
    /// </summary>
    [CreateAssetMenu(menuName = "ThiccTapeman/Level/Level Section", fileName = "LevelSection")]
    public class LevelSectionSO : ScriptableObject
    {
        public string sectionId;
        public Bounds localBounds;

        public List<TilemapLayerData> tilemapLayers = new List<TilemapLayerData>();
        public List<PrefabPlacement> prefabPlacements = new List<PrefabPlacement>();

        [Serializable]
        public class TilemapLayerData
        {
            public string name;
            public Vector3Int origin;
            public Vector3Int size;
            public TileBase[] tiles;
            public Vector3 localPosition;
            public Vector3 localEulerAngles;
            public Vector3 localScale = Vector3.one;
            public Color color = Color.white;
            public Vector3 tileAnchor;
            public int unityLayer;
            public int sortingLayerId;
            public int sortingOrder;
            public bool hasTilemapCollider;
        }

        [Serializable]
        public class PrefabPlacement
        {
            public GameObject prefab;
            public Vector3 position;
            public Quaternion rotation = Quaternion.identity;
            public Vector3 scale = Vector3.one;
            public int unityLayer;
            public int sortingLayerId;
            public int sortingOrder;
            public List<PrefabProperty> properties = new List<PrefabProperty>();
        }

        public enum PrefabPropertyType
        {
            Int,
            Float,
            Bool,
            String,
            Object,
            Vector2,
            Vector3,
            Color,
            Enum
        }

        [Serializable]
        public class PrefabProperty
        {
            public string name;
            public string componentTypeName;
            public string componentPath;
            public PrefabPropertyType type = PrefabPropertyType.Int;
            public int intValue;
            public float floatValue;
            public bool boolValue;
            public string stringValue;
            public UnityEngine.Object objectValue;
            public Vector2 vector2Value;
            public Vector3 vector3Value;
            public Color colorValue = Color.white;
            public string enumTypeName;
            public int enumIntValue;
        }
    }
}
