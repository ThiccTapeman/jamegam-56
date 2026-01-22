using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class LevelSectionObjectId : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id => id;

#if UNITY_EDITOR
        public void EnsureId()
        {
            if (string.IsNullOrEmpty(id))
            {
                id = System.Guid.NewGuid().ToString();
            }
        }
#endif

        public void SetId(string value)
        {
            id = value;
        }
    }
}
