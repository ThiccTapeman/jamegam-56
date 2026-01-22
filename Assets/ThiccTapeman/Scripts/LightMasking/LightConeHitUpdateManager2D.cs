using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    public class LightConeHitUpdateManager2D : MonoBehaviour
    {
        public static LightConeHitUpdateManager2D Instance { get; private set; }

        public int updatesWhenFewLights = 2;
        public int updatesWhenManyLights = 4;
        public int manyLightsThreshold = 4;
        public float refreshInterval = 1f;
        public bool scanSceneOnEnable = true;

        private readonly List<LightConeHitToggle2D> activeLights = new List<LightConeHitToggle2D>();
        private float nextRefreshTime;
        private int roundRobinIndex;

        private void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }
            Instance = this;
            RefreshLights();
            nextRefreshTime = 0f;
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }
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

        public void Register(LightConeHitToggle2D light)
        {
            if (light == null) return;
            if (!activeLights.Contains(light))
            {
                activeLights.Add(light);
            }
            light.SetManagedUpdate(true);
        }

        public void Unregister(LightConeHitToggle2D light)
        {
            if (light == null) return;
            activeLights.Remove(light);
            light.SetManagedUpdate(false);
        }

        public void RefreshLights()
        {
            if (scanSceneOnEnable && activeLights.Count == 0)
            {
                activeLights.Clear();
                LightConeHitToggle2D[] lights = FindObjectsByType<LightConeHitToggle2D>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    LightConeHitToggle2D light = lights[i];
                    if (light != null && light.isActiveAndEnabled)
                    {
                        Register(light);
                    }
                }
            }

            for (int i = activeLights.Count - 1; i >= 0; i--)
            {
                LightConeHitToggle2D light = activeLights[i];
                if (light == null || !light.isActiveAndEnabled)
                {
                    activeLights.RemoveAt(i);
                }
            }
        }
    }
}
