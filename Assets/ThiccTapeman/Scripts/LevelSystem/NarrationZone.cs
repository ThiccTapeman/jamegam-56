using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class NarrationZone : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private List<string> narrationNames = new List<string>();
        [SerializeField] private bool allowMultipleEntries = false;
        [SerializeField] private bool followPlayer = true;
        [Range(0f, 2f)][SerializeField] private float volumeMultiplier = 1f;
        [SerializeField] private UnityEvent onCompleted;

        private int nextIndex;
        private bool consumed;
        private Transform lastPlayerTransform;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag))
            {
                return;
            }

            lastPlayerTransform = other.transform;
            TryPlay();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag(playerTag))
            {
                return;
            }

            lastPlayerTransform = other.transform;
            TryPlay();
        }

        private void TryPlay()
        {
            if (SoundManager.Instance == null)
            {
                Debug.LogWarning("NarrationZone: No SoundManager instance in scene.");
                return;
            }

            if (narrationNames == null || narrationNames.Count == 0)
            {
                return;
            }

            if (!allowMultipleEntries)
            {
                if (consumed)
                {
                    return;
                }

                consumed = true;
                PlayNarration(narrationNames[0]);
                onCompleted?.Invoke();
                return;
            }

            if (nextIndex >= narrationNames.Count)
            {
                return;
            }

            PlayNarration(narrationNames[nextIndex]);
            nextIndex++;
            if (nextIndex >= narrationNames.Count)
            {
                onCompleted?.Invoke();
            }
        }

        private void PlayNarration(string narrationName)
        {
            if (string.IsNullOrWhiteSpace(narrationName))
            {
                return;
            }

            Transform origin = followPlayer && lastPlayerTransform != null ? lastPlayerTransform : transform;
            SoundManager.Instance.PlayNarration(
                narrationName,
                origin.position,
                followPlayer ? origin : null,
                volumeMultiplier
            );
        }
    }
}
