using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Mask
{
    [ExecuteAlways]
    public class LightMaskMeshUpdateManager2D : MonoBehaviour
    {
        public static LightMaskMeshUpdateManager2D Instance { get; private set; }

        public static LightMaskMeshUpdateManager2D GetInstance()
        {
            if (Instance != null) return Instance;

            Instance = FindFirstObjectByType<LightMaskMeshUpdateManager2D>();
            if (Instance != null) return Instance;

            GameObject obj = new GameObject("LightMaskMeshUpdateManager2D");
            Instance = obj.AddComponent<LightMaskMeshUpdateManager2D>();
            return Instance;
        }

        public int updatesWhenFewEmitters = 2;
        public int updatesWhenManyEmitters = 4;
        public int manyEmittersThreshold = 4;
        public float refreshInterval = 2.5f;
        public bool scanSceneOnEnable = true;

        private readonly List<LightMaskMeshEmitter2D> emitters = new List<LightMaskMeshEmitter2D>();
        private float nextRefreshTime;
        private int roundRobinIndex;
        private bool isRefreshing;

        private void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }

            Instance = this;
            nextRefreshTime = 0f;
            RefreshEmitters();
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
                isRefreshing = true;
                RefreshEmitters();
                isRefreshing = false;
            }

            int count = emitters.Count;
            if (isRefreshing || count == 0)
            {
                return;
            }

            int updatesThisFrame = count >= manyEmittersThreshold
                ? updatesWhenManyEmitters
                : updatesWhenFewEmitters;

            updatesThisFrame = Mathf.Clamp(updatesThisFrame, 1, count);
            for (int i = 0; i < updatesThisFrame; i++)
            {
                if (roundRobinIndex >= count)
                {
                    roundRobinIndex = 0;
                }

                LightMaskMeshEmitter2D emitter = emitters[roundRobinIndex];
                roundRobinIndex++;
                if (emitter == null)
                {
                    continue;
                }

                emitter.ManagedUpdate();
            }
        }

        public void Register(LightMaskMeshEmitter2D emitter)
        {
            if (emitter == null) return;
            if (!emitters.Contains(emitter))
            {
                emitters.Add(emitter);
            }
            emitter.SetManagedUpdate(true);
        }

        public void Unregister(LightMaskMeshEmitter2D emitter)
        {
            if (emitter == null) return;
            emitters.Remove(emitter);
            emitter.SetManagedUpdate(false);
        }

        public void RefreshEmitters()
        {
            if (scanSceneOnEnable && emitters.Count == 0)
            {
                emitters.Clear();
                LightMaskMeshEmitter2D[] found = FindObjectsByType<LightMaskMeshEmitter2D>(FindObjectsSortMode.None);
                for (int i = 0; i < found.Length; i++)
                {
                    LightMaskMeshEmitter2D emitter = found[i];
                    if (emitter != null && emitter.isActiveAndEnabled)
                    {
                        Register(emitter);
                    }
                }
            }

            for (int i = emitters.Count - 1; i >= 0; i--)
            {
                LightMaskMeshEmitter2D emitter = emitters[i];
                if (emitter == null || !emitter.isActiveAndEnabled)
                {
                    emitters.RemoveAt(i);
                }
            }
        }
    }
}
