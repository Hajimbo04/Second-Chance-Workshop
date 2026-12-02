using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Bridges SortableTool pickup/drop events to FMOD or Unity Native audio.
/// Plays pickup (hand scoop) and drop (loose toss) sounds as 2D camera-space one-shots.
/// Attach to the same GameObject as SortableTool.
/// </summary>
[RequireComponent(typeof(SortableTool))]
public class SortableToolAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot FMOD event played when tool is picked up into hand (scoop).")]
    [SerializeField] private EventReference pickupEvent;

    [Tooltip("One-shot FMOD event played when tool is dropped loosely (toss/throw).")]
    [SerializeField] private EventReference dropEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for pickup sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float pickupVolume = 1f;

    [Tooltip("Volume multiplier for drop sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float dropVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Unity clip played when tool is picked up into hand.")]
    [SerializeField] private AudioClip pickupClip;

    [Tooltip("Unity clip played when tool is dropped loosely.")]
    [SerializeField] private AudioClip dropClip;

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

    private SortableTool tool;
    private AudioSource unityOneShotSource;

    private void Awake()
    {
        tool = GetComponent<SortableTool>();

        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(pickupClip);
        PreloadClip(dropClip);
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
        SortableTool.OnToolPickedUp += HandleToolPickedUp;
        SortableTool.OnToolDropped += HandleToolDropped;
    }

    private void OnDisable()
    {
        SortableTool.OnToolPickedUp -= HandleToolPickedUp;
        SortableTool.OnToolDropped -= HandleToolDropped;
    }

    private void HandleToolPickedUp(SortableTool pickedTool)
    {
        if (pickedTool != tool) return;
        PlayPickup();
    }

    private void HandleToolDropped(SortableTool droppedTool)
    {
        if (droppedTool != tool) return;
        PlayDrop();
    }

    private void PlayPickup()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!pickupEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(pickupEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(pickupVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(pickupClip, pos, pickupVolume);
        }
    }

    private void PlayDrop()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!dropEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(dropEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(dropVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(dropClip, pos, dropVolume);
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