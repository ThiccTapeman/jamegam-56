using System.Collections.Generic;
using UnityEngine;
using ThiccTapeman.LevelSystem;

namespace ThiccTapeman.Mask
{
    public class LightMaskColliderGate2D : MonoBehaviour, ILightMaskTarget
    {
        public Collider2D targetCollider;
        public bool enableWhenInsideLight = true;
        private readonly HashSet<int> activeLights = new HashSet<int>();
        private bool initialEnabledState;
        private LevelManager levelManager;

        private void OnEnable()
        {
            if (targetCollider == null)
            {
                targetCollider = GetComponent<Collider2D>();
            }

            if (targetCollider != null)
            {
                initialEnabledState = targetCollider.enabled;
            }

            levelManager = LevelManager.GetInstance();
            if (levelManager != null)
            {
                levelManager.OnReset += HandleLevelReset;
            }
        }

        private void OnDisable()
        {
            if (levelManager != null)
            {
                levelManager.OnReset -= HandleLevelReset;
            }
        }

        public void SetLitState(bool inLight)
        {
            SetLightState(0, inLight);
        }

        public void SetLightState(int lightId, bool inLight)
        {
            if (targetCollider == null)
            {
                return;
            }

            if (inLight)
            {
                activeLights.Add(lightId);
            }
            else
            {
                activeLights.Remove(lightId);
            }

            bool lit = activeLights.Count > 0;
            bool shouldEnable = enableWhenInsideLight ? lit : !lit;
            if (targetCollider.enabled != shouldEnable)
            {
                targetCollider.enabled = shouldEnable;
            }
        }

        private void HandleLevelReset()
        {
            activeLights.Clear();
            if (targetCollider != null)
            {
                targetCollider.enabled = initialEnabledState;
            }
        }
    }
}
