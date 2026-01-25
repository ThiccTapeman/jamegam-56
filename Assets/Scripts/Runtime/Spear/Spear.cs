using UnityEngine;
using UnityEngine.Rendering.Universal;
using ThiccTapeman.Enemies;
using ThiccTapeman.Combat;

public class Spear : MonoBehaviour
{
    public int damage = 1;
    public LayerMask stickLayers;
    [SerializeField] private bool enableDebug = true;
    [SerializeField] private float rotationOffset = -90f;
    [Header("Recall")]
    [SerializeField] private float recallSpeed = 18f;
    [SerializeField] private float recallReachDistance = 0.2f;
    [Header("Light")]
    [SerializeField] private float landedLightFadeTime = 0.25f;
    [Header("Audio")]
    [SerializeField] private string landSfxName;
    [SerializeField, Min(0f)] private float landSfxVolume = 1f;

    private Rigidbody2D rb;
    private Collider2D[] colliders;
    private bool hasHit;
    private bool isThrown = false;
    private bool isReturning = false;
    private Transform returnTarget;
    private Light2D spearLight;
    private float baseLightIntensity;
    private float baseLightOuterRadius;
    private Coroutine lightRoutine;

    public System.Action<Spear> OnReturned;

    public bool IsStuck => hasHit;
    public bool IsReturning => isReturning;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        colliders = GetComponentsInChildren<Collider2D>(true);
        spearLight = GetComponentInChildren<Light2D>(true);
        if (spearLight != null)
        {
            baseLightIntensity = spearLight.intensity;
            baseLightOuterRadius = spearLight.pointLightOuterRadius;
        }
    }

    void Update()
    {
        if (isReturning)
        {
            UpdateRecall();
            return;
        }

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
        DisableLightForFlight();
        
        if (enableDebug) Debug.Log($"Spear thrown with velocity: {velocity}, initial angle: {angle}");
    }

    public void BeginRecall(Transform target)
    {
        if (target == null) return;

        isReturning = true;
        returnTarget = target;
        hasHit = false;
        isThrown = true;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.isKinematic = true;
            rb.simulated = false;
        }

        if (colliders != null)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].isTrigger = true;
                }
            }
        }

        if (transform.parent != null)
        {
            transform.SetParent(null, true);
        }

        DisableLightForFlight();

        if (enableDebug) Debug.Log("Spear recall started");
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || !isThrown || isReturning) return;

        if (enableDebug) 
        {
            Debug.Log($"Spear hit: {other.gameObject.name}, Layer: {other.gameObject.layer}");
            Debug.Log($"StickLayers mask: {stickLayers.value}");
        }

        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            if (!enemy.IsAlive)
            {
                RequestRecallFromManager();
            }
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

        PlaySfx(landSfxName, landSfxVolume);
        EnableLightOnLand();
    }

    private void RequestRecallFromManager()
    {
        SpearManager manager = FindFirstObjectByType<SpearManager>();
        if (manager != null)
        {
            manager.RecallIfCurrent(this);
        }
    }

    private void UpdateRecall()
    {
        if (returnTarget == null)
        {
            if (enableDebug) Debug.LogWarning("Spear recall target missing, cancelling");
            isReturning = false;
            return;
        }

        Vector3 targetPos = returnTarget.position;
        Vector3 toTarget = targetPos - transform.position;
        float dist = toTarget.magnitude;

        if (dist <= recallReachDistance)
        {
            isReturning = false;
            OnReturned?.Invoke(this);
            return;
        }

        Vector3 step = toTarget.normalized * recallSpeed * Time.deltaTime;
        if (step.sqrMagnitude > toTarget.sqrMagnitude)
        {
            transform.position = targetPos;
        }
        else
        {
            transform.position += step;
        }

        if (toTarget.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg + rotationOffset;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void DisableLightForFlight()
    {
        if (spearLight == null) return;

        if (lightRoutine != null)
        {
            StopCoroutine(lightRoutine);
            lightRoutine = null;
        }

        spearLight.enabled = false;
        spearLight.intensity = baseLightIntensity;
        spearLight.pointLightOuterRadius = 0f;
    }

    private void EnableLightOnLand()
    {
        if (spearLight == null) return;

        if (lightRoutine != null)
        {
            StopCoroutine(lightRoutine);
        }

        spearLight.enabled = true;
        spearLight.intensity = baseLightIntensity;
        lightRoutine = StartCoroutine(FadeLightOuterRadius());
    }

    private void PlaySfx(string sfxName, float volume)
    {
        if (string.IsNullOrWhiteSpace(sfxName)) return;
        if (SoundManager.Instance == null) return;
        SoundManager.Instance.PlaySfx(sfxName, transform.position, null, Mathf.Max(0f, volume));
    }

    private System.Collections.IEnumerator FadeLightOuterRadius()
    {
        float duration = Mathf.Max(0.01f, landedLightFadeTime);
        float startRadius = 0f;
        float endRadius = baseLightOuterRadius;
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float normalized = Mathf.Clamp01(t / duration);
            float eased = Mathf.SmoothStep(0f, 1f, normalized);
            spearLight.pointLightOuterRadius = Mathf.Lerp(startRadius, endRadius, eased);
            yield return null;
        }

        spearLight.pointLightOuterRadius = endRadius;
        lightRoutine = null;
    }
}
