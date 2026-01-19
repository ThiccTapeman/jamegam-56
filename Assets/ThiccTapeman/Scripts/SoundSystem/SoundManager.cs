using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Library")]
    [SerializeField] private SoundLibrary library;

    [Header("SFX")]
    [SerializeField] private int sfxPoolSize = 24;
    [SerializeField] private Transform sfxRoot;

    [Header("Music")]
    [SerializeField] private Transform musicRoot;
    [SerializeField, Min(1)] private int musicLayerCount = 3;

    [Header("Lifecycle")]
    [SerializeField] private bool persistAcrossScenes = true;

    private readonly List<AudioSource> sfxPool = new();
    private readonly Dictionary<AudioSource, int> sfxTokens = new();
    private int sfxNextIndex;
    private AudioSource[] musicSources;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (persistAcrossScenes)
        {
            DontDestroyOnLoad(gameObject);
        }

        if (library != null)
        {
            library.BuildLookup();
        }

        EnsureRoots();
        BuildSfxPool();
        EnsureMusicSources();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public AudioSource PlaySfx(string sfxName, Vector3 position, Transform follow = null, float volumeMultiplier = 1f, bool? loopOverride = null)
    {
        if (library == null)
        {
            Debug.LogWarning("SoundManager: No sound library assigned.");
            return null;
        }

        var sfx = library.GetSfx(sfxName);
        SfxVariantGroup variantGroup = null;
        if (sfx == null)
        {
            variantGroup = library.GetSfxVariantGroup(sfxName);
        }

        if (sfx == null && variantGroup == null)
        {
            Debug.LogWarning($"SoundManager: Missing SFX '{sfxName}'.");
            return null;
        }

        var source = GetSfxSource();
        if (source == null)
        {
            Debug.LogWarning("SoundManager: No SFX sources available.");
            return null;
        }

        CancelPendingFade(source);

        source.transform.position = position;
        var followComp = source.GetComponent<SoundFollow>();
        if (followComp != null)
        {
            if (follow != null) followComp.SetTarget(follow);
            else followComp.Clear();
        }

        AudioClip clip;
        float baseVolume;
        Vector2 pitchRange;
        bool loop;
        float spatialBlend;
        float minDistance;
        float maxDistance;
        AudioMixerGroup mixerGroup;
        float variantVolume = 1f;

        if (sfx != null)
        {
            clip = sfx.clip;
            baseVolume = sfx.volume;
            pitchRange = sfx.pitchRange;
            loop = sfx.loop;
            spatialBlend = sfx.spatialBlend;
            minDistance = sfx.minDistance;
            maxDistance = sfx.maxDistance;
            mixerGroup = sfx.mixerGroup;
        }
        else
        {
            var chosenVariant = PickVariant(variantGroup);
            clip = chosenVariant != null ? chosenVariant.clip : null;
            baseVolume = variantGroup.volume;
            pitchRange = chosenVariant != null ? chosenVariant.pitchRange : variantGroup.pitchRange;
            loop = variantGroup.loop;
            spatialBlend = variantGroup.spatialBlend;
            minDistance = variantGroup.minDistance;
            maxDistance = variantGroup.maxDistance;
            mixerGroup = variantGroup.mixerGroup;
            if (chosenVariant != null)
            {
                variantVolume = chosenVariant.volume;
            }
        }

        if (clip == null)
        {
            Debug.LogWarning($"SoundManager: Missing clip for SFX '{sfxName}'.");
            return null;
        }

        source.clip = clip;
        source.volume = Mathf.Clamp01(baseVolume * variantVolume * volumeMultiplier);
        source.pitch = Random.Range(pitchRange.x, pitchRange.y);
        source.loop = loopOverride ?? loop;
        source.spatialBlend = spatialBlend;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.outputAudioMixerGroup = mixerGroup;
        source.Play();
        return source;
    }

    public void StopSfx(AudioSource source, float fadeSeconds = 0f)
    {
        if (source == null) return;

        if (fadeSeconds <= 0f)
        {
            source.Stop();
            ClearFollow(source);
            return;
        }

        int token = BumpToken(source);
        StartCoroutine(FadeOutSfx(source, token, fadeSeconds));
    }

    public AudioSource PlayMusic(string musicName, float volumeMultiplier = 1f, bool? loopOverride = null)
    {
        return PlayMusicLayer(0, musicName, volumeMultiplier, loopOverride);
    }

    public void StopMusic(float fadeSeconds = 0f)
    {
        if (musicSources == null) return;
        for (int i = 0; i < musicSources.Length; i++)
        {
            StopMusicLayer(i, fadeSeconds);
        }
    }

    public AudioSource PlayMusicLayer(int layerIndex, string musicName, float volumeMultiplier = 1f, bool? loopOverride = null)
    {
        if (library == null)
        {
            Debug.LogWarning("SoundManager: No sound library assigned.");
            return null;
        }

        var music = library.GetMusic(musicName);
        if (music == null || music.clip == null)
        {
            Debug.LogWarning($"SoundManager: Missing music '{musicName}'.");
            return null;
        }

        EnsureMusicSources();
        if (!TryGetMusicSource(layerIndex, out var source))
        {
            Debug.LogWarning($"SoundManager: Invalid music layer {layerIndex}.");
            return null;
        }

        CancelPendingFade(source);
        int token = BumpToken(source);
        source.clip = music.clip;
        source.volume = Mathf.Clamp01(music.volume * volumeMultiplier);
        source.pitch = Random.Range(music.pitchRange.x, music.pitchRange.y);
        source.loop = loopOverride ?? music.loop;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = music.mixerGroup;
        if (music.introClip != null && music.loopClip != null)
        {
            source.loop = false;
            source.clip = music.introClip;
            source.Play();
            StartCoroutine(PlayMusicIntroThenLoop(source, token, music.loopClip, source.pitch, source.volume, source.outputAudioMixerGroup, loopOverride ?? true));
        }
        else
        {
            source.Play();
        }
        return source;
    }

    public void StopMusicLayer(int layerIndex, float fadeSeconds = 0f)
    {
        if (musicSources == null) return;
        if (!TryGetMusicSource(layerIndex, out var source)) return;
        StopSfx(source, fadeSeconds);
    }

    public void FadeMusicLayerVolume(int layerIndex, float targetVolume, float fadeSeconds)
    {
        if (musicSources == null) return;
        if (!TryGetMusicSource(layerIndex, out var source)) return;
        targetVolume = Mathf.Clamp01(targetVolume);

        int token = BumpToken(source);
        if (fadeSeconds <= 0f)
        {
            source.volume = targetVolume;
            return;
        }

        StartCoroutine(FadeMusicVolume(source, token, targetVolume, fadeSeconds));
    }

    private void EnsureRoots()
    {
        if (sfxRoot == null)
        {
            var sfxRootObj = new GameObject("SFX");
            sfxRootObj.transform.SetParent(transform);
            sfxRoot = sfxRootObj.transform;
        }

        if (musicRoot == null)
        {
            var musicRootObj = new GameObject("Music");
            musicRootObj.transform.SetParent(transform);
            musicRoot = musicRootObj.transform;
        }
    }

    private void BuildSfxPool()
    {
        if (sfxPool.Count > 0) return;

        int count = Mathf.Max(1, sfxPoolSize);
        for (int i = 0; i < count; i++)
        {
            var obj = new GameObject($"SFX Source {i + 1:00}");
            obj.transform.SetParent(sfxRoot);
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            obj.AddComponent<SoundFollow>().enabled = false;
            sfxPool.Add(source);
            sfxTokens[source] = 0;
        }
    }

    private void EnsureMusicSources()
    {
        if (musicSources != null && musicSources.Length > 0) return;

        int count = Mathf.Max(1, musicLayerCount);
        musicSources = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            var obj = new GameObject($"Music Layer {i + 1:00}");
            obj.transform.SetParent(musicRoot);
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            musicSources[i] = source;
            sfxTokens[source] = 0;
        }
    }

    private bool TryGetMusicSource(int layerIndex, out AudioSource source)
    {
        source = null;
        if (musicSources == null) return false;
        if (layerIndex < 0 || layerIndex >= musicSources.Length) return false;
        source = musicSources[layerIndex];
        return source != null;
    }

    private AudioSource GetSfxSource()
    {
        for (int i = 0; i < sfxPool.Count; i++)
        {
            if (!sfxPool[i].isPlaying)
            {
                return sfxPool[i];
            }
        }

        if (sfxPool.Count == 0) return null;
        var source = sfxPool[sfxNextIndex % sfxPool.Count];
        sfxNextIndex++;
        source.Stop();
        ClearFollow(source);
        return source;
    }

    private void ClearFollow(AudioSource source)
    {
        var followComp = source.GetComponent<SoundFollow>();
        if (followComp != null)
        {
            followComp.Clear();
        }
    }

    private void CancelPendingFade(AudioSource source)
    {
        if (source == null) return;
        BumpToken(source);
    }

    private int BumpToken(AudioSource source)
    {
        if (source == null) return 0;
        if (!sfxTokens.TryGetValue(source, out var token))
        {
            token = 0;
        }
        token++;
        sfxTokens[source] = token;
        return token;
    }

    private IEnumerator FadeOutSfx(AudioSource source, int token, float duration)
    {
        if (source == null) yield break;
        float start = source.volume;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!IsTokenValid(source, token)) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.Lerp(start, 0f, t);
            yield return null;
        }

        if (!IsTokenValid(source, token)) yield break;
        source.Stop();
        ClearFollow(source);
    }

    private IEnumerator FadeMusicVolume(AudioSource source, int token, float targetVolume, float duration)
    {
        if (source == null) yield break;
        float start = source.volume;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!IsTokenValid(source, token)) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.Lerp(start, targetVolume, t);
            yield return null;
        }

        if (!IsTokenValid(source, token)) yield break;
        source.volume = targetVolume;
    }

    private IEnumerator PlayMusicIntroThenLoop(AudioSource source, int token, AudioClip loopClip, float pitch, float volume, AudioMixerGroup mixerGroup, bool loop)
    {
        if (source == null || loopClip == null) yield break;
        float duration = source.clip != null ? source.clip.length / Mathf.Max(0.01f, Mathf.Abs(pitch)) : 0f;
        if (duration > 0f)
        {
            yield return new WaitForSeconds(duration);
        }

        if (!IsTokenValid(source, token)) yield break;
        source.clip = loopClip;
        source.pitch = pitch;
        source.volume = volume;
        source.outputAudioMixerGroup = mixerGroup;
        source.loop = loop;
        source.Play();
    }

    private bool IsTokenValid(AudioSource source, int token)
    {
        return source != null && sfxTokens.TryGetValue(source, out var current) && current == token;
    }

    private static SfxVariant PickVariant(SfxVariantGroup group)
    {
        if (group == null || group.variants == null || group.variants.Count == 0) return null;

        float total = 0f;
        for (int i = 0; i < group.variants.Count; i++)
        {
            var variant = group.variants[i];
            if (variant == null || variant.clip == null) continue;
            if (variant.probability <= 0f) continue;
            total += variant.probability;
        }

        if (total <= 0f) return null;

        float pick = Random.value * total;
        float running = 0f;
        for (int i = 0; i < group.variants.Count; i++)
        {
            var variant = group.variants[i];
            if (variant == null || variant.clip == null) continue;
            if (variant.probability <= 0f) continue;
            running += variant.probability;
            if (pick <= running) return variant;
        }

        return null;
    }
}

internal class SoundFollow : MonoBehaviour
{
    private Transform target;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        enabled = target != null;
    }

    public void Clear()
    {
        target = null;
        enabled = false;
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            enabled = false;
            return;
        }

        transform.position = target.position;
    }
}
