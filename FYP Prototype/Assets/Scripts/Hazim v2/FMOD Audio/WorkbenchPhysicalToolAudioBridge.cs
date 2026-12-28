using UnityEngine;
using FMODUnity;
using FMOD.Studio;


[RequireComponent(typeof(WorkbenchPhysicalTool))]
[DisallowMultipleComponent]
public class WorkbenchPhysicalToolAudioBridge : MonoBehaviour
{
    [Header("FMOD One-Shot References")]
    [Tooltip("One-shot FMOD event played when this physical workbench tool is picked up into the hand.")]
    [SerializeField] private EventReference toolPickupEvent;

    [Tooltip("One-shot FMOD event played when this physical workbench tool is put back down on its dock.")]
    [SerializeField] private EventReference toolPutDownEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for tool pickup one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float pickupVolume = 1f;
    [Tooltip("Volume multiplier for tool put down one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float putDownVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Dedicated one-shot AudioSource. Auto-created if null.")]
    [SerializeField] private AudioSource unityOneShotSource;
    [Tooltip("One-shot clip played when this tool is picked up.")]
    [SerializeField] private AudioClip toolPickupClip;
    [Tooltip("One-shot clip played when this tool is put back down.")]
    [SerializeField] private AudioClip toolPutDownClip;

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

    private WorkbenchPhysicalTool tool;

    private void Awake()
    {
        tool = GetComponent<WorkbenchPhysicalTool>();

        if (unityOneShotSource == null)
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
        }
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(toolPickupClip);
        PreloadClip(toolPutDownClip);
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
        WorkbenchToolController.OnToolPickedUp += HandleToolPickedUp;
        WorkbenchToolController.OnToolPutDown += HandleToolPutDown;
    }

    private void OnDisable()
    {
        WorkbenchToolController.OnToolPickedUp -= HandleToolPickedUp;
        WorkbenchToolController.OnToolPutDown -= HandleToolPutDown;
    }

    private void HandleToolPickedUp(WorkbenchPhysicalTool pickedTool)
    {
        if (pickedTool != tool) return;
        PlaySound(toolPickupEvent, toolPickupClip, pickupVolume, "Tool pickup");
    }

    private void HandleToolPutDown(WorkbenchPhysicalTool putDownTool)
    {
        if (putDownTool != tool) return;
        PlaySound(toolPutDownEvent, toolPutDownClip, putDownVolume, "Tool put down");
    }

    private void PlaySound(EventReference fmodEvent, AudioClip unityClip, float volumeMultiplier, string label)
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!fmodEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(fmodEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(volumeMultiplier);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(unityClip, pos, volumeMultiplier);
        }

        Debug.Log($"[Audio Bridge] WorkbenchPhysicalTool ({label}) on {gameObject.name}");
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
