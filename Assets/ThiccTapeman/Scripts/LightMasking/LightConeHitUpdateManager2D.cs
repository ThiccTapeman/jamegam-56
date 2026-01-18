using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    public class LightConeHitUpdateManager2D : MonoBehaviour
    {
        public int updatesWhenFewLights = 2;
        public int updatesWhenManyLights = 4;
        public int manyLightsThreshold = 4;
        public float refreshInterval = 1f;

        private readonly List<LightConeHitToggle2D> activeLights = new List<LightConeHitToggle2D>();
        private float nextRefreshTime;
        private int roundRobinIndex;

        private void OnEnable()
        {
            RefreshLights();
            nextRefreshTime = 0f;
        }

        private void Update()
        {
            if (Time.time >= nextRefreshTime)
            {
                nextRefreshTime = Time.time + Mathf.Max(0.1f, refreshInterval);
                RefreshLights();
            }

            if (activeLights.Count == 0)
            {
                return;
            }

            int updatesThisFrame = activeLights.Count >= manyLightsThreshold
                ? updatesWhenManyLights
                : updatesWhenFewLights;

            updatesThisFrame = Mathf.Clamp(updatesThisFrame, 1, activeLights.Count);
            for (int i = 0; i < updatesThisFrame; i++)
            {
                if (roundRobinIndex >= activeLights.Count)
                {
                    roundRobinIndex = 0;
                }

                LightConeHitToggle2D light = activeLights[roundRobinIndex];
                roundRobinIndex++;
                if (light == null)
                {
                    continue;
                }

                light.ManualUpdate();
            }
        }

        public void RefreshLights()
        {
            activeLights.Clear();
            LightConeHitToggle2D[] lights = FindObjectsByType<LightConeHitToggle2D>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                LightConeHitToggle2D light = lights[i];
                if (light != null && light.isActiveAndEnabled)
                {
                    activeLights.Add(light);
                }
            }

            Debug.Log(activeLights.Count);
        }
    }
}
