using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for DoorToggleController.
/// Implements SEC C: Shutter open and shut (SHUTTER OPEN.ogg / SHUTTER CLOSE.ogg)
/// or Industrial door open / close when applied to DoorToggleController doors.
/// Attaches to DoorToggleController without requiring modifications to DoorToggleController.cs.
/// </summary>
[RequireComponent(typeof(DoorToggleController))]
public class FMODDoorToggleAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - SEC C")]
    [Tooltip("One-shot played when the door/shutter opens.")]
    [SerializeField] private EventReference openEvent;

    [Tooltip("One-shot played when the door/shutter closes.")]
    [SerializeField] private EventReference closeEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for door open/close sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float doorVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for open/close sound. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when door/shutter opens (e.g. SHUTTER OPEN.ogg or Industrial Door Open.ogg).")]
    [SerializeField] private AudioClip openClip;

    [Tooltip("Audio clip played when door/shutter closes (e.g. SHUTTER CLOSE.ogg or Industrial Door Close.ogg).")]
    [SerializeField] private AudioClip closeClip;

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

    private DoorToggleController doorController;
    private bool lastRecordedIsOpen;
    private bool isInitialized = false;

    private void Awake()
    {
        doorController = GetComponent<DoorToggleController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 1f;
                unityAudioSource.maxDistance = 20f;
            }
        }

        PreloadClip(openClip);
        PreloadClip(closeClip);
    }

    private void Start()
    {
        if (doorController != null)
        {
            lastRecordedIsOpen = doorController.IsOpen;
            isInitialized = true;
        }
    }

    private void Update()
    {
        if (doorController == null) return;

        bool currentlyOpen = doorController.IsOpen;
        if (!isInitialized)
        {
            lastRecordedIsOpen = currentlyOpen;
            isInitialized = true;
            return;
        }

        if (currentlyOpen != lastRecordedIsOpen)
        {
            HandleDoorStateChanged(currentlyOpen);
            lastRecordedIsOpen = currentlyOpen;
        }
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void HandleDoorStateChanged(bool isOpen)
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            EventReference targetEvent = isOpen ? openEvent : closeEvent;
            if (!targetEvent.IsNull)
            {
                // Create temporary instance for volume control
                var instance = RuntimeManager.CreateInstance(targetEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(doorVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            AudioClip targetClip = isOpen ? openClip : closeClip;
            PlayUnityClip(targetClip, pos);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position)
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
            unityAudioSource.PlayOneShot(clip, volume * doorVolume);
            Debug.Log($"[Audio Bridge] DoorToggle Clip (Unity): Playing '{clip.name}' (Vol={volume * doorVolume}) on {gameObject.name}");
        }
    }
}
