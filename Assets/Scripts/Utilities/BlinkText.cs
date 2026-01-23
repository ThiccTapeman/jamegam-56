using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class BlinkingText : MonoBehaviour
{
    [SerializeField] float blinkSpeed = 0.2f;
    
    private TextMeshProUGUI text;
    private float timer;
    
    void Start()
    {
        text = GetComponent<TextMeshProUGUI>();
        
    }
    
    void Update()
    {
        if (text == null) return;
        
        timer += Time.deltaTime;
        float alpha = Mathf.Cos(timer * blinkSpeed * 2f) * 0.5f + 0.5f;
        
        Color color = text.color;
        color.a = alpha;
        text.color = color;
    }
}
