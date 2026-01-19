using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    public class LightMaskColliderGate2D : MonoBehaviour, ILightMaskTarget
    {
        public Collider2D targetCollider;
        public bool enableWhenInsideLight = true;
        private readonly HashSet<int> activeLights = new HashSet<int>();

        private void OnEnable()
        {
            if (targetCollider == null)
            {
                targetCollider = GetComponent<Collider2D>();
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
    }
}
