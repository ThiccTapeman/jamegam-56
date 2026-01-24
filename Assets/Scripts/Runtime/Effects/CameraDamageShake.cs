using UnityEngine;
using ThiccTapeman.Player;

public class CameraDamageShake : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform target;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private bool useLocalPosition = true;

    [Header("Shake")]
    [SerializeField, Min(0f)] private float shakeDuration = 0.15f;
    [SerializeField, Min(0f)] private float shakeMagnitude = 0.12f;
    [SerializeField, Min(0f)] private float shakeFrequency = 25f;

    [Header("Low Health Shake")]
    [SerializeField, Min(0f)] private float lowHealthThreshold = 1f;
    [SerializeField, Min(0f)] private float lowHealthMagnitude = 0.04f;
    [SerializeField, Min(0f)] private float lowHealthFrequency = 2f;

    private Vector3 baseLocalPosition;
    private Vector3 baseWorldPosition;
    private Coroutine shakeRoutine;
    private Vector2 damageOffset;
    private Vector2 lowOffset;

    private void Awake()
    {
        if (target == null && Camera.main != null)
        {
            target = Camera.main.transform;
        }

        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        CacheBasePosition();
    }

    private void OnEnable()
    {
        if (playerHealth != null && playerHealth.OnDamaged != null)
        {
            playerHealth.OnDamaged.AddListener(HandleDamaged);
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null && playerHealth.OnDamaged != null)
        {
            playerHealth.OnDamaged.RemoveListener(HandleDamaged);
        }
        StopShake();
    }

    private void HandleDamaged(int current, int max)
    {
        StartShake();
    }

    private void StartShake()
    {
        if (target == null) return;
        CacheBasePosition();

        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
        }
        shakeRoutine = StartCoroutine(ShakeRoutine());
    }

    private void StopShake()
    {
        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
            shakeRoutine = null;
        }
        RestoreBasePosition();
    }

    private System.Collections.IEnumerator ShakeRoutine()
    {
        float elapsed = 0f;
        float timer = 0f;

        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            timer += Time.deltaTime;
            if (timer >= 1f / Mathf.Max(1f, shakeFrequency))
            {
                timer = 0f;
                damageOffset = Random.insideUnitCircle * shakeMagnitude;
            }

            ApplyOffset(damageOffset + lowOffset);
            yield return null;
        }

        damageOffset = Vector2.zero;
        RestoreBasePosition();
        shakeRoutine = null;
    }

    private void LateUpdate()
    {
        UpdateLowHealthShake();
    }

    private void CacheBasePosition()
    {
        if (target == null) return;
        if (useLocalPosition)
        {
            baseLocalPosition = target.localPosition;
        }
        else
        {
            baseWorldPosition = target.position;
        }
    }

    private void RestoreBasePosition()
    {
        if (target == null) return;
        if (useLocalPosition)
        {
            target.localPosition = baseLocalPosition + (Vector3)(damageOffset + lowOffset);
        }
        else
        {
            target.position = baseWorldPosition + (Vector3)(damageOffset + lowOffset);
        }
    }

    private void ApplyOffset(Vector2 offset)
    {
        if (target == null) return;
        if (useLocalPosition)
        {
            target.localPosition = baseLocalPosition + (Vector3)offset;
        }
        else
        {
            target.position = baseWorldPosition + (Vector3)offset;
        }
    }

    private void UpdateLowHealthShake()
    {
        if (playerHealth == null)
        {
            lowOffset = Vector2.zero;
            return;
        }

        if (playerHealth.CurrentHealth > lowHealthThreshold || lowHealthMagnitude <= 0f)
        {
            lowOffset = Vector2.zero;
            RestoreBasePosition();
            return;
        }

        float t = Time.time * Mathf.Max(0.01f, lowHealthFrequency);
        float x = Mathf.PerlinNoise(t, 0.17f) * 2f - 1f;
        float y = Mathf.PerlinNoise(0.33f, t) * 2f - 1f;
        lowOffset = new Vector2(x, y) * lowHealthMagnitude;

        ApplyOffset(damageOffset + lowOffset);
    }
}
