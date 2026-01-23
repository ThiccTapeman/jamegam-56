using UnityEngine;
using System.Collections;

public class FadeTransition : MonoBehaviour
{
    [Header("Fade Settings")]
    [SerializeField] private UnityEngine.UI.Image fadeImage; // Image that covers the screen
    [SerializeField] private float fadeDuration = 1f; // How long the fade takes
    
    [Header("Auto Fade")]
    [SerializeField] private bool fadeOutOnStart = true; // Whether to fade out when scene starts
    
    private void Awake()
    {
        // Set up fade image early to prevent flicker
        if (fadeImage == null)
        {
            // Try to find a fade image in children
            fadeImage = GetComponentInChildren<UnityEngine.UI.Image>();
        }
        
        // Ensure fade image is visible and fully opaque from the very start
        if (fadeImage != null)
        {
            fadeImage.gameObject.SetActive(true);
            SetFadeAlpha(1f);
        }
        fadeImage.rectTransform.sizeDelta = new Vector2(Screen.width * 2, Screen.height * 2);
    }
    
    private void Start()
    {
        // Wait 1 second, then start fade out if enabled
        if (fadeOutOnStart && fadeImage != null)
        {
            StartCoroutine(DelayedFadeOut());
        }
    }
    
    // Coroutine to wait 1 second before starting fade out
    private IEnumerator DelayedFadeOut()
    {
        yield return new WaitForSeconds(1f);
        StartCoroutine(FadeOut());
    }
    
    // Coroutine for fading out (100% to 0% opacity) - disappears after 1 second
    private IEnumerator FadeOut()
    {
        float elapsedTime = 0f;
        
        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeDuration);
            
            SetFadeAlpha(alpha);
            
            yield return null;
        }
        
        // Ensure final alpha is set and hide the object
        SetFadeAlpha(0f);
        fadeImage.gameObject.SetActive(false);
    }
    
    // Coroutine for fading in (0% to 100% opacity) - appears on end
    private IEnumerator FadeIn()
    {
        // Show the fade image
        fadeImage.gameObject.SetActive(true);
        
        float elapsedTime = 0f;
        
        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, 1f, elapsedTime / fadeDuration);
            
            SetFadeAlpha(alpha);
            
            yield return null;
        }
        
        // Ensure final alpha is set
        SetFadeAlpha(1f);
    }
    
    // Helper method to set alpha for Image component
    private void SetFadeAlpha(float alpha)
    {
        if (fadeImage != null)
        {
            Color color = fadeImage.color;
            color.a = alpha;
            fadeImage.color = color;
        }
    }
    
    // Public method to manually trigger fade out
    public void StartFadeOut()
    {
        if (fadeImage != null)
        {
            StartCoroutine(FadeOut());
        }
    }
    
    // Public method to manually trigger fade in
    public void StartFadeIn()
    {
        if (fadeImage != null)
        {
            StartCoroutine(FadeIn());
        }
    }
    
    // Public method to set fade duration
    public void SetFadeDuration(float newDuration)
    {
        fadeDuration = newDuration;
    }
} 