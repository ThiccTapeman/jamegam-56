using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";
        [Header("Audio")]
        [SerializeField] private string checkpointSfxName;
        [SerializeField, Min(0f)] private float checkpointSfxVolume = 1f;
        [SerializeField] private bool followPlayer = false;
        [SerializeField] private bool playOnlyOnFirstSet = true;

        private bool wasTriggered;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag))
            {
                return;
            }

            LevelManager manager = LevelManager.GetInstance();
            if (manager == null)
            {
                return;
            }

            bool isNew = manager.CurrentCheckpoint != this;
            manager.SetCheckpoint(this);
            TryPlaySfx(other.transform, isNew);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag(playerTag))
            {
                return;
            }

            LevelManager manager = LevelManager.GetInstance();
            if (manager == null)
            {
                return;
            }

            bool isNew = manager.CurrentCheckpoint != this;
            manager.SetCheckpoint(this);
            TryPlaySfx(other.transform, isNew);
        }

        private void TryPlaySfx(Transform playerTransform, bool isNew)
        {
            if (playOnlyOnFirstSet && wasTriggered) return;
            if (playOnlyOnFirstSet && !isNew) return;
            if (string.IsNullOrWhiteSpace(checkpointSfxName)) return;
            if (SoundManager.Instance == null) return;

            Transform follow = followPlayer ? playerTransform : null;
            Vector3 pos = followPlayer && playerTransform != null ? playerTransform.position : transform.position;
            SoundManager.Instance.PlaySfx(checkpointSfxName, pos, follow, Mathf.Max(0f, checkpointSfxVolume));
            wasTriggered = true;
        }
    }
}
