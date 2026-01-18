using UnityEngine;
using UnityEngine.UI;

namespace ThiccTapeman.Rendering
{
    public class LightMaskCompositeDisplay : MonoBehaviour
    {
        [Header("Inputs")]
        public RenderTexture foregroundTexture;
        public RenderTexture backgroundTexture;
        public RenderTexture maskTexture;
        public bool invertMask = false;
        [Range(0.1f, 4f)] public float maskGamma = 1f;
        [Range(0f, 1f)] public float maskThreshold = 0f;
        [Range(0f, 1f)] public float maskSoftness = 0f;

        [Header("UI Output")]
        public RawImage targetRawImage;
        public Material compositeMaterial;

        private void OnEnable()
        {
            EnsureSetup();
        }

        private void OnDisable()
        {
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                EnsureSetup();
            }
        }

        public void EnsureSetup()
        {
            if (targetRawImage == null)
            {
                targetRawImage = GetComponent<RawImage>();
            }

            if (targetRawImage == null || compositeMaterial == null)
            {
                return;
            }

            targetRawImage.texture = foregroundTexture != null ? foregroundTexture : Texture2D.blackTexture;
            targetRawImage.material = compositeMaterial;

            compositeMaterial.SetTexture("_ForegroundTex", foregroundTexture);
            compositeMaterial.SetTexture("_BackgroundTex", backgroundTexture);
            compositeMaterial.SetTexture("_MaskTex", maskTexture);
            compositeMaterial.SetFloat("_InvertMask", invertMask ? 1f : 0f);
            compositeMaterial.SetFloat("_MaskGamma", Mathf.Max(0.001f, maskGamma));
            compositeMaterial.SetFloat("_MaskThreshold", Mathf.Clamp01(maskThreshold));
            compositeMaterial.SetFloat("_MaskSoftness", Mathf.Clamp01(maskSoftness));
        }
    }
}
