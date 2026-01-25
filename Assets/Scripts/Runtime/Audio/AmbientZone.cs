using UnityEngine;

public class AmbientZone : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private string ambientSfxName;
    [SerializeField] private bool loop = true;
    [SerializeField] private bool followPlayer = false;
    [Range(0f, 2f)][SerializeField] private float volumeMultiplier = 1f;
    [SerializeField] private float stopFadeSeconds = 0.1f;

    private AudioSource activeSource;
    private Transform currentPlayer;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        currentPlayer = other.transform;
        StartAmbient();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        currentPlayer = null;
        StopAmbient();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        currentPlayer = other.transform;
        StartAmbient();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        currentPlayer = null;
        StopAmbient();
    }

    private void OnDisable()
    {
        currentPlayer = null;
        StopAmbient();
    }

    private void StartAmbient()
    {
        if (activeSource != null) return;
        if (string.IsNullOrWhiteSpace(ambientSfxName)) return;
        if (SoundManager.Instance == null)
        {
            Debug.LogWarning("AmbientZone: No SoundManager instance in scene.");
            return;
        }

        Transform follow = followPlayer ? currentPlayer : transform;
        activeSource = SoundManager.Instance.PlaySfx(
            ambientSfxName,
            follow != null ? follow.position : transform.position,
            follow,
            volumeMultiplier,
            loop
        );
    }

    private void StopAmbient()
    {
        if (SoundManager.Instance == null || activeSource == null) return;
        SoundManager.Instance.StopSfx(activeSource, stopFadeSeconds);
        activeSource = null;
    }
}
