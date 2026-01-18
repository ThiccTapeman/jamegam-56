using UnityEngine;
using UnityEngine.UI;

namespace ThiccTapeman.Rendering
{
    public class MaskedCameraOutput : MonoBehaviour
    {
        [Header("Source")]
        public Camera sourceCamera;
        public RenderTexture outputTexture;
        public bool createRenderTexture = true;
        public int overrideWidth = 0;
        public int overrideHeight = 0;

        [Header("Mask")]
        public Texture2D maskTexture;
        public Material maskMaterial;

        [Header("UI")]
        public RawImage targetRawImage;

        private RenderTexture createdTexture;

        private void OnEnable()
        {
            EnsureSetup();
        }

        private void OnDisable()
        {
            if (sourceCamera != null && sourceCamera.targetTexture == createdTexture)
            {
                sourceCamera.targetTexture = null;
            }

            if (createdTexture != null)
            {
                createdTexture.Release();
                Destroy(createdTexture);
                createdTexture = null;
            }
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

            if (sourceCamera == null || targetRawImage == null || maskMaterial == null)
            {
                return;
            }

            RenderTexture target = outputTexture;
            if (target == null && createRenderTexture)
            {
                int width = overrideWidth > 0 ? overrideWidth : Mathf.Max(1, sourceCamera.pixelWidth);
                int height = overrideHeight > 0 ? overrideHeight : Mathf.Max(1, sourceCamera.pixelHeight);
                if (width == 0 || height == 0)
                {
                    width = Screen.width;
                    height = Screen.height;
                }

                if (createdTexture == null || createdTexture.width != width || createdTexture.height != height)
                {
                    if (createdTexture != null)
                    {
                        createdTexture.Release();
                        Destroy(createdTexture);
                    }

                    createdTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                    createdTexture.name = $"{name}_MaskedCameraRT";
                    createdTexture.Create();
                }

                target = createdTexture;
            }

            if (target == null)
            {
                return;
            }

            sourceCamera.targetTexture = target;
            targetRawImage.texture = target;
            targetRawImage.material = maskMaterial;

            maskMaterial.SetTexture("_MainTex", target);
            if (maskTexture != null)
            {
                maskMaterial.SetTexture("_MaskTex", maskTexture);
            }
        }
    }
}
