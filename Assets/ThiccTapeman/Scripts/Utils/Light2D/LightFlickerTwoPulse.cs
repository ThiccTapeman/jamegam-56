using System;
using System.Collections;
using UnityEngine;

namespace ThiccTapeman.Utils.Light2D
{
    public class LightFlickerTwoPulse : MonoBehaviour
    {
        public Component targetLight;
        public Vector2 pulseDurationRange = new Vector2(0.05f, 0.12f);
        public Vector2 pulseGapRange = new Vector2(0.05f, 0.12f);
        public Vector2 waitBetweenBurstsRange = new Vector2(1.0f, 2.0f);
        [Range(0f, 2f)] public float minIntensityMultiplier = 0.1f;
        [Range(0f, 2f)] public float maxIntensityMultiplier = 0.35f;

        private Type light2DType;
        private Coroutine routine;
        private float baseIntensity = 1f;

        private void OnEnable()
        {
            EnsureTarget();
            CacheBaseIntensity();
            routine = StartCoroutine(FlickerRoutine());
        }

        private void OnDisable()
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
            RestoreIntensity();
        }

        private void EnsureTarget()
        {
            if (targetLight != null)
            {
                return;
            }

            targetLight = GetComponent<Light>();
            if (targetLight == null)
            {
                targetLight = GetComponentByTypeName(GetLight2DType());
            }
        }

        private IEnumerator FlickerRoutine()
        {
            while (true)
            {
                float pulseDuration = RandomRange(pulseDurationRange);
                float pulseGap = RandomRange(pulseGapRange);
                float waitBetweenBursts = RandomRange(waitBetweenBurstsRange);
                float intensityMultiplier = RandomRange(minIntensityMultiplier, maxIntensityMultiplier);

                SetIntensity(baseIntensity * intensityMultiplier);
                yield return new WaitForSeconds(pulseDuration);
                SetIntensity(baseIntensity);
                yield return new WaitForSeconds(pulseGap);
                SetIntensity(baseIntensity * intensityMultiplier);
                yield return new WaitForSeconds(pulseDuration);
                SetIntensity(baseIntensity);
                yield return new WaitForSeconds(waitBetweenBursts);
            }
        }

        private void CacheBaseIntensity()
        {
            if (targetLight == null)
            {
                return;
            }

            var prop = targetLight.GetType().GetProperty("intensity");
            if (prop != null)
            {
                baseIntensity = (float)prop.GetValue(targetLight);
            }
        }

        private void RestoreIntensity()
        {
            if (targetLight == null)
            {
                return;
            }

            SetIntensity(baseIntensity);
        }

        private void SetIntensity(float value)
        {
            if (targetLight == null)
            {
                return;
            }

            var prop = targetLight.GetType().GetProperty("intensity");
            if (prop != null)
            {
                prop.SetValue(targetLight, value);
            }
        }

        private static float RandomRange(Vector2 range)
        {
            return RandomRange(range.x, range.y);
        }

        private static float RandomRange(float min, float max)
        {
            if (max < min)
            {
                (min, max) = (max, min);
            }
            return UnityEngine.Random.Range(min, max);
        }

        private Type GetLight2DType()
        {
            if (light2DType != null)
            {
                return light2DType;
            }

            light2DType = ResolveType(
                "UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime",
                "UnityEngine.Experimental.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime");
            return light2DType;
        }

        private static Type ResolveType(string typeA, string typeB)
        {
            var type = Type.GetType(typeA);
            if (type != null)
            {
                return type;
            }

            return Type.GetType(typeB);
        }

        private Component GetComponentByTypeName(Type type)
        {
            if (type == null)
            {
                return null;
            }

            return GetComponent(type);
        }
    }
}
