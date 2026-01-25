using System.Collections;
using UnityEngine;
using ThiccTapeman.Mask;

public class DynamicMusic : MonoBehaviour
{
    private static DynamicMusic instance;

    public static DynamicMusic GetInstance()
    {
        if (instance != null) return instance;

        instance = FindFirstObjectByType<DynamicMusic>();
        if (instance != null) return instance;

        GameObject obj = new GameObject("DynamicMusic");
        instance = obj.AddComponent<DynamicMusic>();
        return instance;
    }

    [Header("Target")]
    [SerializeField] private Transform trackedTarget;
    [SerializeField] private IsInLight lightSensor;
    [SerializeField] private bool autoFindLightSensor = true;

    [Header("Tracks")]
    [SerializeField] private string introMusicName;
    [SerializeField] private string lightIntroMusicName;
    [SerializeField] private string darkIntroMusicName;
    [SerializeField] private string darkMusicName;
    [SerializeField] private string lightMusicName;
    [SerializeField] private int darkLayerIndex = 0;
    [SerializeField] private int lightLayerIndex = 1;
    [SerializeField] private int introLayerIndex = 2;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;
    [SerializeField, Min(0f)] private float fadeSeconds = 1f;

    [Header("Debug")]
    [SerializeField] private bool isInLight;
    [SerializeField] private bool isStarted;

    private AudioSource darkSource;
    private AudioSource lightSource;
    private float darkBaseVolume;
    private float lightBaseVolume;
    private Coroutine introRoutine;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        if (!isStarted) return;
        UpdateLightState(false);
    }

    public void StartMusic()
    {
        if (isStarted) return;
        isStarted = true;
        ResolveLightSensor();

        if (SoundManager.Instance == null)
        {
            Debug.LogWarning("DynamicMusic: SoundManager instance not found.");
            return;
        }

        string introName = ResolveIntroName();
        if (!string.IsNullOrWhiteSpace(introName))
        {
            introRoutine = StartCoroutine(PlayIntroThenStartLoops(introName));
            return;
        }

        StartLoops();
    }

    private IEnumerator PlayIntroThenStartLoops(string introName)
    {
        AudioSource introSource = SoundManager.Instance.PlayMusicLayer(introLayerIndex, introName, musicVolume, false);
        float waitTime = 0f;
        if (introSource != null && introSource.clip != null)
        {
            float pitch = Mathf.Max(0.01f, Mathf.Abs(introSource.pitch));
            waitTime = introSource.clip.length / pitch;
        }

        if (waitTime > 0f)
        {
            yield return new WaitForSeconds(waitTime);
        }

        StartLoops();
    }

    private string ResolveIntroName()
    {
        if (!string.IsNullOrWhiteSpace(introMusicName))
        {
            return introMusicName;
        }

        bool lit = lightSensor != null && lightSensor.IsLit;
        if (lit && !string.IsNullOrWhiteSpace(lightIntroMusicName))
        {
            return lightIntroMusicName;
        }

        if (!lit && !string.IsNullOrWhiteSpace(darkIntroMusicName))
        {
            return darkIntroMusicName;
        }

        return !string.IsNullOrWhiteSpace(lightIntroMusicName)
            ? lightIntroMusicName
            : darkIntroMusicName;
    }

    private void StartLoops()
    {
        if (SoundManager.Instance == null) return;

        darkSource = !string.IsNullOrWhiteSpace(darkMusicName)
            ? SoundManager.Instance.PlayMusicLayer(darkLayerIndex, darkMusicName, musicVolume, true)
            : null;
        lightSource = !string.IsNullOrWhiteSpace(lightMusicName)
            ? SoundManager.Instance.PlayMusicLayer(lightLayerIndex, lightMusicName, musicVolume, true)
            : null;

        darkBaseVolume = darkSource != null ? darkSource.volume : 0f;
        lightBaseVolume = lightSource != null ? lightSource.volume : 0f;

        UpdateLightState(true);
    }

    private void UpdateLightState(bool force)
    {
        bool newInLight = lightSensor != null && lightSensor.IsLit;
        if (!force && newInLight == isInLight) return;

        isInLight = newInLight;

        if (darkSource != null)
        {
            float target = isInLight ? 0f : darkBaseVolume;
            SoundManager.Instance.FadeMusicLayerVolume(darkLayerIndex, target, fadeSeconds);
        }

        if (lightSource != null)
        {
            float target = isInLight ? lightBaseVolume : 0f;
            SoundManager.Instance.FadeMusicLayerVolume(lightLayerIndex, target, fadeSeconds);
        }
    }

    private void ResolveLightSensor()
    {
        if (lightSensor != null) return;
        if (trackedTarget != null)
        {
            lightSensor = trackedTarget.GetComponentInChildren<IsInLight>();
        }

        if (lightSensor == null && autoFindLightSensor)
        {
            lightSensor = FindFirstObjectByType<IsInLight>();
        }
    }

    public void StopMusic()
    {
        if (!isStarted) return;
        isStarted = false;

        if (introRoutine != null)
        {
            StopCoroutine(introRoutine);
            introRoutine = null;
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StopMusicLayer(introLayerIndex, fadeSeconds);
            SoundManager.Instance.StopMusicLayer(darkLayerIndex, fadeSeconds);
            SoundManager.Instance.StopMusicLayer(lightLayerIndex, fadeSeconds);
        }

        darkSource = null;
        lightSource = null;
        darkBaseVolume = 0f;
        lightBaseVolume = 0f;
    }
}
