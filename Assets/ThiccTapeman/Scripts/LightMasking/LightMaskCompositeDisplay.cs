using UnityEngine;
using UnityEngine.UI;

namespace ThiccTapeman.Rendering
{
    [ExecuteAlways]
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

        private int lastScreenWidth;
        private int lastScreenHeight;
        private bool isSubscribed;

        private void Awake()
        {
            EnsureSetup();
        }

        private void OnEnable()
        {
            EnsureSetup();
            SubscribeCanvas();
        }

        private void OnDisable()
        {
            UnsubscribeCanvas();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                EnsureSetup();
            }
        }

        private void Update()
        {
            EnsureRenderTextureSizes();
        }

        public void EnsureSetup()
        {
            EnsureRenderTextureSizes();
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

        private void OnRectTransformDimensionsChange()
        {
            EnsureRenderTextureSizes();
        }

        private void HandleWillRenderCanvases()
        {
            EnsureRenderTextureSizes();
        }

        private void SubscribeCanvas()
        {
            if (isSubscribed) return;
            Canvas.willRenderCanvases += HandleWillRenderCanvases;
            isSubscribed = true;
        }

        private void UnsubscribeCanvas()
        {
            if (!isSubscribed) return;
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            isSubscribed = false;
        }

        private void EnsureRenderTextureSizes()
        {
            Vector2Int resolution = GetTargetResolution();
            int width = resolution.x;
            int height = resolution.y;
            if (width == lastScreenWidth && height == lastScreenHeight && TexturesMatch(width, height))
            {
                return;
            }

            lastScreenWidth = width;
            lastScreenHeight = height;

            ResizeIfNeeded(foregroundTexture, width, height);
            ResizeIfNeeded(backgroundTexture, width, height);
            ResizeIfNeeded(maskTexture, width, height);
        }

        private Vector2Int GetTargetResolution()
        {
            int width = 0;
            int height = 0;
#if UNITY_EDITOR
            Vector2 size = UnityEditor.Handles.GetMainGameViewSize();
            width = Mathf.RoundToInt(size.x);
            height = Mathf.RoundToInt(size.y);
#endif
            if (width <= 0 || height <= 0)
            {
                width = Screen.width;
                height = Screen.height;
            }

            if ((width <= 0 || height <= 0) && targetRawImage != null)
            {
                RectTransform rectTransform = targetRawImage.rectTransform;
                Canvas canvas = targetRawImage.canvas;
                float scale = canvas != null ? canvas.scaleFactor : 1f;
                width = Mathf.RoundToInt(rectTransform.rect.width * scale);
                height = Mathf.RoundToInt(rectTransform.rect.height * scale);
            }
            return new Vector2Int(Mathf.Max(1, width), Mathf.Max(1, height));
        }

        private bool TexturesMatch(int width, int height)
        {
            return MatchesSize(foregroundTexture, width, height)
                && MatchesSize(backgroundTexture, width, height)
                && MatchesSize(maskTexture, width, height);
        }

        private static bool MatchesSize(RenderTexture texture, int width, int height)
        {
            if (texture == null) return true;
            return texture.width == width && texture.height == height;
        }

        private static void ResizeIfNeeded(RenderTexture texture, int width, int height)
        {
            if (texture == null) return;
            if (texture.width == width && texture.height == height) return;

            texture.Release();
            texture.width = width;
            texture.height = height;
            texture.Create();
        }
    }
}
