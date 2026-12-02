using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Bridges ToolPlacementZone and ToolSortingManager sort events to FMOD or Unity Native audio.
/// Plays correct peg (soft click), wrong peg (error), and all-sorted (success) sounds as 2D camera-space one-shots.
/// Subscribes to ToolPlacementZone and ToolSortingManager events; does not modify source scripts.
/// </summary>
[RequireComponent(typeof(ToolPlacementZone))]
public class ToolPlacementZoneAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot FMOD event played when a tool is correctly placed into the zone (soft click).")]
    [SerializeField] private EventReference correctPegEvent;

    [Tooltip("One-shot FMOD event played when a tool is rejected from the zone (wrong type or zone full).")]
    [SerializeField] private EventReference wrongPegEvent;

    [Tooltip("One-shot FMOD event played when all tools are sorted and daily quota is achieved (success fanfare).")]
    [SerializeField] private EventReference allSortedEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for correct peg sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float correctPegVolume = 1f;

    [Tooltip("Volume multiplier for wrong peg sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float wrongPegVolume = 1f;

    [Tooltip("Volume multiplier for all-sorted success sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float allSortedVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Unity clip played when a tool is correctly placed into the zone.")]
    [SerializeField] private AudioClip correctPegClip;

    [Tooltip("Unity clip played when a tool is rejected from the zone.")]
    [SerializeField] private AudioClip wrongPegClip;

    [Tooltip("Unity clip played when all tools are sorted and daily quota is achieved.")]
    [SerializeField] private AudioClip allSortedClip;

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

    private ToolPlacementZone zone;
    private ToolSortingManager sortingManager;
    private AudioSource unityOneShotSource;

    private void Awake()
    {
        zone = GetComponent<ToolPlacementZone>();
        sortingManager = ToolSortingManager.Instance;

        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(correctPegClip);
        PreloadClip(wrongPegClip);
        PreloadClip(allSortedClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void OnEnable()
    {
        if (zone != null)
        {
            ToolPlacementZone.OnToolPlacedInZone += HandleToolPlaced;
            ToolPlacementZone.OnToolRejectedFromZone += HandleToolRejected;
        }
        if (sortingManager != null)
        {
            ToolSortingManager.OnSortingQuotaAchieved += HandleAllSorted;
        }
    }

    private void OnDisable()
    {
        if (zone != null)
        {
            ToolPlacementZone.OnToolPlacedInZone -= HandleToolPlaced;
            ToolPlacementZone.OnToolRejectedFromZone -= HandleToolRejected;
        }
        if (sortingManager != null)
        {
            ToolSortingManager.OnSortingQuotaAchieved -= HandleAllSorted;
        }
    }

    private void HandleToolPlaced(ToolPlacementZone zone, SortableTool tool)
    {
        if (zone != this.zone) return;
        PlayCorrectPeg();
    }

    private void HandleToolRejected(ToolPlacementZone zone, SortableTool tool, string rejectReason)
    {
        if (zone != this.zone) return;
        PlayWrongPeg();
    }

    private void HandleAllSorted(int bonusCashAwarded)
    {
        PlayAllSorted();
    }

    private void PlayCorrectPeg()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!correctPegEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(correctPegEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(correctPegVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(correctPegClip, pos, correctPegVolume);
        }
    }

    private void PlayWrongPeg()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!wrongPegEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(wrongPegEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(wrongPegVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(wrongPegClip, pos, wrongPegVolume);
        }
    }

    private void PlayAllSorted()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!allSortedEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(allSortedEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(allSortedVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(allSortedClip, pos, allSortedVolume);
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

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        if (unityOneShotSource == null)
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
            unityOneShotSource.spatialBlend = 0f;
        }

        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume * volumeMultiplier);
    }
}