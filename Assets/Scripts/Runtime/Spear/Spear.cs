using UnityEngine;
using ThiccTapeman.Enemies;

public class Spear : MonoBehaviour
{
    public int damage = 1;
    public LayerMask stickLayers;
    [SerializeField] private bool enableDebug = true;
    [SerializeField] private float rotationOffset = -90f;

    private Rigidbody2D rb;
    private bool hasHit;
    private bool isThrown = false;

    public bool IsStuck => hasHit;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (hasHit || !isThrown) return;

        // Rotate to match velocity direction
        if (rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg + rotationOffset;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    public void Throw(Vector2 velocity)
    {
        isThrown = true;
        
        // Set initial rotation based on throw direction
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg + rotationOffset;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        rb.linearVelocity = velocity;
        
        if (enableDebug) Debug.Log($"Spear thrown with velocity: {velocity}, initial angle: {angle}");
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || !isThrown) return;

        if (enableDebug) 
        {
            Debug.Log($"Spear hit: {other.gameObject.name}, Layer: {other.gameObject.layer}");
            Debug.Log($"StickLayers mask: {stickLayers.value}");
        }

        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
        }

        if (((1 << other.gameObject.layer) & stickLayers) != 0)
        {
            if (enableDebug) Debug.Log("Sticking to object!");
            Stick(other);
        }
        else
        {
            if (enableDebug) Debug.Log("Object not in stick layers - bouncing off");
        }
    }

    void Stick(Collider2D other)
    {
        hasHit = true;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        
        rb.isKinematic = true;

        Rigidbody2D attachedBody = other != null ? other.attachedRigidbody : null;

        if (attachedBody != null)
        {
            transform.SetParent(attachedBody.transform, true);
        }
    }
}
