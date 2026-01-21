using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class NarratorManager : MonoBehaviour
    {
        [Serializable]
        public class DeathNarrationGroup
        {
            public string reason;
            public string level1Group;
            public string level2Group;
            public string level3Group;
            public string level4Group;
        }

        [Header("Death Narration")]
        [SerializeField] private List<DeathNarrationGroup> deathNarrations = new List<DeathNarrationGroup>();
        [SerializeField] private string defaultLevel1Group;
        [SerializeField] private string defaultLevel2Group;
        [SerializeField] private string defaultLevel3Group;
        [SerializeField] private string defaultLevel4Group;

        [Header("Playback")]
        [SerializeField] private Transform narrationOrigin;
        [SerializeField] private bool followOrigin = true;
        [Range(0f, 2f)][SerializeField] private float volumeMultiplier = 1f;

        private LevelManager levelManager;

        private void OnEnable()
        {
            levelManager = LevelManager.GetInstance();
            if (levelManager == null)
            {
                Debug.LogWarning("NarratorManager: No LevelManager instance in scene.");
                return;
            }

            levelManager.OnDied += HandleDied;
        }

        private void OnDisable()
        {
            if (levelManager != null)
            {
                levelManager.OnDied -= HandleDied;
            }
        }

        private void HandleDied(string reason, int count)
        {
            if (SoundManager.Instance == null)
            {
                Debug.LogWarning("NarratorManager: No SoundManager instance in scene.");
                return;
            }

            string groupName = ResolveGroupName(reason, count);
            if (string.IsNullOrWhiteSpace(groupName))
            {
                return;
            }

            Transform origin = narrationOrigin != null ? narrationOrigin : transform;
            SoundManager.Instance.PlayNarration(
                groupName,
                origin.position,
                followOrigin ? origin : null,
                volumeMultiplier
            );
        }

        private string ResolveGroupName(string reason, int count)
        {
            if (count <= 0)
            {
                return null;
            }

            int level = Mathf.Clamp(count, 1, 4);
            DeathNarrationGroup match = null;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                for (int i = 0; i < deathNarrations.Count; i++)
                {
                    var candidate = deathNarrations[i];
                    if (candidate == null || string.IsNullOrWhiteSpace(candidate.reason))
                    {
                        continue;
                    }

                    if (string.Equals(candidate.reason, reason, StringComparison.OrdinalIgnoreCase))
                    {
                        match = candidate;
                        break;
                    }
                }
            }

            string groupName = match != null ? GetGroupForLevel(match, level) : null;
            if (string.IsNullOrWhiteSpace(groupName))
            {
                groupName = GetDefaultGroup(level);
            }

            return string.IsNullOrWhiteSpace(groupName) ? null : groupName;
        }

        private static string GetGroupForLevel(DeathNarrationGroup group, int level)
        {
            if (group == null) return null;

            switch (level)
            {
                case 1:
                    return group.level1Group;
                case 2:
                    return group.level2Group;
                case 3:
                    return group.level3Group;
                default:
                    return group.level4Group;
            }
        }

        private string GetDefaultGroup(int level)
        {
            switch (level)
            {
                case 1:
                    return defaultLevel1Group;
                case 2:
                    return defaultLevel2Group;
                case 3:
                    return defaultLevel3Group;
                default:
                    return defaultLevel4Group;
            }
        }
    }
}
