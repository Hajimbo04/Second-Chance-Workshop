using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for ToolSpawnManager.
/// Implements SEC C: Item spawn sound when tools are spawned into the workbench area.
/// Attaches to ToolSpawnManager without requiring modifications to ToolSpawnManager.cs.
/// </summary>
[RequireComponent(typeof(ToolSpawnManager))]
public class FMODToolSpawnAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when a tool prefab is spawned.")]
    [SerializeField] private EventReference itemSpawnEvent;

[Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for tool spawn sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float spawnVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for item spawn sound. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when a tool is spawned (e.g. ITEM SPAWN CONCEPT.ogg).")]
    [SerializeField] private AudioClip itemSpawnClip;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
            {
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            }
            return useFMOD;
        }
    }

    private ToolSpawnManager toolSpawnManager;
    private int previousCount = 0;

    private void Awake()
    {
        toolSpawnManager = GetComponent<ToolSpawnManager>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 0.5f;
                unityAudioSource.maxDistance = 15f;
            }
        }

        if (itemSpawnClip != null && itemSpawnClip.loadState == AudioDataLoadState.Unloaded)
        {
            itemSpawnClip.LoadAudioData();
        }
    }

    private void Start()
    {
        if (toolSpawnManager != null)
        {
            previousCount = toolSpawnManager.ActiveObjectCount;
        }
    }

    private void Update()
    {
        if (toolSpawnManager == null) return;

        int currentCount = toolSpawnManager.ActiveObjectCount;
        if (currentCount > previousCount)
        {
            PlayToolSpawnAudio(transform.position);
        }
        previousCount = currentCount;
    }

    public void PlayToolSpawnAudio(Vector3 spawnPosition)
    {
        if (IsFMODActive)
        {
            if (!itemSpawnEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(itemSpawnEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(spawnPosition));
                instance.setVolume(spawnVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(itemSpawnClip, spawnPosition, spawnVolume);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position, float volumeMultiplier = 1f)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
            Debug.Log($"[Audio Bridge] ToolSpawn Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
    }
}
