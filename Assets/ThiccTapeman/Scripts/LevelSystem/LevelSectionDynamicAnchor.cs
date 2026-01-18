using UnityEngine;
using UnityEngine.Serialization;

namespace ThiccTapeman.LevelSystem
{
    /// <summary>
    /// Reparents a moving object to the level section it is currently inside.
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelSectionDynamicAnchor : MonoBehaviour
    {
        [FormerlySerializedAs("levelSystem")]
        public LevelManager levelManager;
        public bool searchOnEnable = true;
        public bool keepWorldPosition = true;

        private LevelSection currentSection;

        private void OnEnable()
        {
            if (levelManager == null && searchOnEnable)
            {
                levelManager = FindFirstObjectByType<LevelManager>();
            }
        }

        private void LateUpdate()
        {
            if (levelManager == null)
            {
                if (searchOnEnable)
                {
                    levelManager = FindFirstObjectByType<LevelManager>();
                }

                if (levelManager == null)
                {
                    return;
                }
            }

            LevelSection targetSection = levelManager.GetSectionAtPosition(transform.position);
            if (targetSection == null || targetSection == currentSection)
            {
                return;
            }

            Transform targetRoot = targetSection.GetOrCreatePrefabRoot();
            transform.SetParent(targetRoot, keepWorldPosition);
            currentSection = targetSection;
        }
    }
}
