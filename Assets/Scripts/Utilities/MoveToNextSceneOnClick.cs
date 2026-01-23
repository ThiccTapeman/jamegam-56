using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;

[RequireComponent(typeof(PlayerInput))]
public class MoveToNextSceneOnClick : MonoBehaviour
{
    [Header("Delay Settings")]
    [SerializeField] private float delayBeforeClickable = 3f; // Delay before click becomes available
    [SerializeField] private float fadeDuration = 1f;
    
    [Header("UI")]
    [SerializeField] private GameObject clickPromptUI; // Your existing UI component
    [SerializeField] private UnityEngine.UI.Image fadeImage;
    
    private PlayerInput playerInput;
    private bool canClick = false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // Get or add PlayerInput component
        playerInput = GetComponent<PlayerInput>();
        if (playerInput == null)
        {
            playerInput = gameObject.AddComponent<PlayerInput>();
        }
        
        // Hide UI initially
        if (clickPromptUI != null)
        {
            clickPromptUI.SetActive(false);
        }
        
        // Start delay
        StartCoroutine(DelayBeforeClickable());
    }

    // Update is called once per frame
    void Update()
    {
        if (canClick && (
            Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame ||
            Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame))
        {
            StartCoroutine(MoveToCoreGameScene());
        }
    }

    private IEnumerator MoveToCoreGameScene()
    {
        // Get current scene index
        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        StartCoroutine(FadeIn());   
        yield return new WaitForSeconds(fadeDuration);
        // Load next scene
        SceneManager.LoadScene(currentSceneIndex + 1);
    }
    
    // Coroutine to handle the delay before click becomes available
    private IEnumerator DelayBeforeClickable()
    {
        yield return new WaitForSeconds(delayBeforeClickable);
        
        canClick = true;
        
        // Show UI when click becomes available
        if (clickPromptUI != null)
        {
            clickPromptUI.SetActive(true);
        }
    }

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
}
