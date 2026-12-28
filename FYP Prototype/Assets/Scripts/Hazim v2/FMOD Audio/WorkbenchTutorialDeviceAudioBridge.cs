using UnityEngine;
using FMODUnity;
using FMOD.Studio;


[RequireComponent(typeof(WorkbenchTutorialDevice))]
[DisallowMultipleComponent]
public class WorkbenchTutorialDeviceAudioBridge : MonoBehaviour
{
    [Header("FMOD One-Shot References")]
    [Tooltip("One-shot FMOD event played when the tutorial tablet/phone is picked up (flies up to view).")]
    [SerializeField] private EventReference tabletPickupEvent;

    [Tooltip("One-shot FMOD event played when the tutorial tablet/phone is put back down on the workbench.")]
    [SerializeField] private EventReference tabletPutDownEvent;

    [Tooltip("One-shot FMOD event played when a button within the tablet UI is pressed (page change / next / close).")]
    [SerializeField] private EventReference tabletButtonPressEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for tablet pickup one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float pickupVolume = 1f;
    [Tooltip("Volume multiplier for tablet put down one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float putDownVolume = 1f;
    [Tooltip("Volume multiplier for tablet button press one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float buttonPressVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Dedicated one-shot AudioSource. Auto-created if null.")]
    [SerializeField] private AudioSource unityOneShotSource;
    [Tooltip("One-shot clip played when the tablet/phone is picked up.")]
    [SerializeField] private AudioClip tabletPickupClip;
    [Tooltip("One-shot clip played when the tablet/phone is put back down.")]
    [SerializeField] private AudioClip tabletPutDownClip;
    [Tooltip("One-shot clip played when a tablet UI button is pressed.")]
    [SerializeField] private AudioClip tabletButtonPressClip;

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

    private WorkbenchTutorialDevice device;

    private void Awake()
    {
        device = GetComponent<WorkbenchTutorialDevice>();

        if (unityOneShotSource == null)
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
        }
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(tabletPickupClip);
        PreloadClip(tabletPutDownClip);
        PreloadClip(tabletButtonPressClip);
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
        if (device == null) return;
        device.onOpened.AddListener(HandleTabletOpened);
        device.onClosed.AddListener(HandleTabletClosed);
        device.onPageChanged.AddListener(HandlePageChanged);
    }

    private void OnDisable()
    {
        if (device == null) return;
        device.onOpened.RemoveListener(HandleTabletOpened);
        device.onClosed.RemoveListener(HandleTabletClosed);
        device.onPageChanged.RemoveListener(HandlePageChanged);
    }

    private void HandleTabletOpened()
    {
        PlaySound(tabletPickupEvent, tabletPickupClip, pickupVolume, "Tablet pickup");
    }

    private void HandleTabletClosed()
    {
        PlaySound(tabletPutDownEvent, tabletPutDownClip, putDownVolume, "Tablet put down");
    }

    private void HandlePageChanged()
    {
        PlaySound(tabletButtonPressEvent, tabletButtonPressClip, buttonPressVolume, "Tablet button press");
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

        Debug.Log($"[Audio Bridge] WorkbenchTutorialDevice ({label}) on {gameObject.name}");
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
