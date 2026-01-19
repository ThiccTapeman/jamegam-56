using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "Audio/Sound Library", fileName = "SoundLibrary")]
public class SoundLibrary : ScriptableObject
{
    [SerializeReference] public List<SoundLibraryEntry> entries = new();

    [NonSerialized] private Dictionary<string, SoundLibraryEntry> entryLookup;

    public void BuildLookup()
    {
        entryLookup = new Dictionary<string, SoundLibraryEntry>(StringComparer.Ordinal);
        if (entries == null) return;

        for (int i = 0; i < entries.Count; i++)
        {
            AddEntryRecursive(entries[i]);
        }
    }

    private void AddEntryRecursive(SoundLibraryEntry entry)
    {
        if (entry == null) return;

        entry.EnsureId();

        if (!string.IsNullOrWhiteSpace(entry.name))
        {
            if (!entryLookup.ContainsKey(entry.name))
            {
                entryLookup.Add(entry.name, entry);
            }
            else
            {
                Debug.LogWarning($"SoundLibrary: Duplicate name '{entry.name}'. Keeping first occurrence.");
            }
        }

        if (entry is SoundLibraryFolder folder && folder.children != null)
        {
            for (int i = 0; i < folder.children.Count; i++)
            {
                AddEntryRecursive(folder.children[i]);
            }
        }
    }

    private void EnsureLookup()
    {
        if (entryLookup == null) BuildLookup();
    }

    public SoundLibraryEntry GetEntry(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        EnsureLookup();
        entryLookup.TryGetValue(name, out var entry);
        return entry;
    }

    public T GetEntry<T>(string name) where T : SoundLibraryEntry
    {
        return GetEntry(name) as T;
    }

    public SfxDefinition GetSfx(string name) => GetEntry<SfxDefinition>(name);

    public MusicDefinition GetMusic(string name) => GetEntry<MusicDefinition>(name);

    public SoundLibraryFolder GetFolder(string name) => GetEntry<SoundLibraryFolder>(name);

    public SfxVariantGroup GetSfxVariantGroup(string name) => GetEntry<SfxVariantGroup>(name);
}

[Serializable]
public abstract class SoundLibraryEntry
{
    [SerializeField, HideInInspector]
    private string id;
    public string name = "";

    public string Id => id;

    public void EnsureId()
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            id = Guid.NewGuid().ToString("N");
        }
    }

    public void SetId(string value)
    {
        id = value;
    }
}

[Serializable]
public class SoundLibraryFolder : SoundLibraryEntry
{
    [SerializeReference]
    public List<SoundLibraryEntry> children = new();

    public SoundLibraryFolder() { }

    public SoundLibraryFolder(string name, List<SoundLibraryEntry> children = null)
    {
        this.name = name;
        if (children != null) this.children = children;
    }
}

[Serializable]
public abstract class SoundDefinition : SoundLibraryEntry
{
    public AudioClip clip;

    [Range(0f, 1f)] public float volume = 1f;

    public bool loop;

    protected SoundDefinition(string name)
    {
        this.name = name;
    }

    protected SoundDefinition() { }
}

[Serializable]
public class SfxDefinition : SoundDefinition
{
    public Vector2 pitchRange = new Vector2(1f, 1f);
    [Range(0f, 1f)] public float spatialBlend = 1f;
    public float minDistance = 1f;
    public float maxDistance = 25f;
    public AudioMixerGroup mixerGroup;
    [FormerlySerializedAs("variantGroup")]
    [SerializeField, HideInInspector]
    private SfxVariantGroup legacyVariantGroup;

    public SfxDefinition(string name) : base(name) { }
    public SfxDefinition() { }
}

[Serializable]
public class MusicDefinition : SoundDefinition
{
    public AudioClip introClip;
    public AudioClip loopClip;
    public Vector2 pitchRange = new Vector2(1f, 1f);
    public AudioMixerGroup mixerGroup;

    public MusicDefinition(string name) : base(name) { }
    public MusicDefinition() { }
}

[Serializable]
public class SfxVariant : SoundLibraryEntry
{
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    public Vector2 pitchRange = new Vector2(1f, 1f);
    [Range(0f, 1f)] public float probability = 1f;
}

[Serializable]
public class SfxVariantGroup : SoundLibraryEntry
{
    [Range(0f, 1f)] public float volume = 1f;
    public Vector2 pitchRange = new Vector2(1f, 1f);
    [Range(0f, 1f)] public float spatialBlend = 1f;
    public float minDistance = 1f;
    public float maxDistance = 25f;
    public AudioMixerGroup mixerGroup;
    public bool loop;

    [SerializeReference]
    public List<SfxVariant> variants = new();

    public SfxVariantGroup()
    {
        name = ".sfxvariants";
    }
}
