using UnityEngine;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class LevelDoor : MonoBehaviour
    {
        [Header("Animators")]
        [SerializeField] private Animator primaryAnimator;
        [SerializeField] private Animator secondaryAnimator;
        [SerializeField] private Collider2D collider;
        [SerializeField] private string openedBool = "Opened";

        public void OnOpen()
        {
            SetOpened(true);
            collider.enabled = false;
        }

        public void OnClose()
        {
            SetOpened(false);
            collider.enabled = true;
        }

        private void SetOpened(bool value)
        {
            if (string.IsNullOrWhiteSpace(openedBool))
            {
                return;
            }

            if (primaryAnimator != null)
            {
                primaryAnimator.SetBool(openedBool, value);
            }

            if (secondaryAnimator != null)
            {
                secondaryAnimator.SetBool(openedBool, value);
            }
        }
    }
}
