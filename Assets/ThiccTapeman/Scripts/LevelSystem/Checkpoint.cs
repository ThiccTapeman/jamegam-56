using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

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

            manager.SetCheckpoint(this);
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

            manager.SetCheckpoint(this);
        }
    }
}
