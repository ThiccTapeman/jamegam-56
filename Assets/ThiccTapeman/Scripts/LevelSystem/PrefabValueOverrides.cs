using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    /// <summary>
    /// Marks prefab instance values to store as overrides in a level section.
    /// </summary>
    public class PrefabValueOverrides : MonoBehaviour
    {
        [Serializable]
        public class ValueOverride
        {
            public string valueName;
            public Component target;
        }

        public List<ValueOverride> overrides = new List<ValueOverride>();
    }
}
