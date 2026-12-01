using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using System.Collections;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for loose PC components (cpu, gpu, ram, psu, etc.).
/// Attaches to the same GameObject as PCComponentPickup (each PC-component prefab) and plays
/// pickup / drop / install sounds by observing Unity lifecycle messages, since the shared
/// ElectricBoxInteractor exposes no events and cannot be modified.
///
/// PC components reuse the ElectricBoxInteractor flow, so the lifecycle mapping is identical:
///   Pickup  -> SetActive(false)  (PickUp)         -> OnDisable
///   Drop    -> SetActive(true)   (DropHeldPart)   -> OnEnable
///   Install -> Destroy(go)       (InstallHeldPart)-> OnDestroy (object already inactive)
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PCComponentPickup))]
public class PCComponentPickupAudioBridge : MonoBehaviour
{
    [Header("FMOD One-Shot References")]
    [Tooltip("Played when this component is lifted off the table into the player's hand.")]
    [SerializeField] private EventReference partPickupEvent;

    [Tooltip("Played when this component is dropped back into the world from the hand.")]
    [SerializeField] private EventReference partDroppedEvent;

    [Tooltip("Played when this component is seated into its matching socket and consumed.")]
    [SerializeField] private EventReference partInstalledEvent;

    [Tooltip("Played when an install attempt for this component is blocked (e.g. only one RAM stick held).")]
    [SerializeField] private EventReference partInstallBlockedEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline (Unity native) test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for pickup one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float pickupVolume = 1f;
    [Tooltip("Volume multiplier for dropped one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float droppedVolume = 1f;
    [Tooltip("Volume multiplier for installed one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float installedVolume = 1f;
    [Tooltip("Volume multiplier for blocked-install one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float installBlockedVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Dedicated one-shot AudioSource. Auto-created if null.")]
    [SerializeField] private AudioSource unityOneShotSource;
    [Tooltip("One-shot played when the component is lifted into the hand.")]
    [SerializeField] private AudioClip partPickupClip;
    [Tooltip("One-shot played when the component is dropped back into the world.")]
    [SerializeField] private AudioClip partDroppedClip;
    [Tooltip("One-shot played when the component is seated into its socket.")]
    [SerializeField] private AudioClip partInstalledClip;
    [Tooltip("One-shot played when an install attempt for this component is blocked.")]
    [SerializeField] private AudioClip partInstallBlockedClip;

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

    private PCComponentPickup part;
    private bool hasBeenEnabledOnce = false;
    private Vector3 lastWorldPosition;
    private ElectricBoxInteractor interactor;
    private bool wasHeld = false;
    private Coroutine pendingDrop;

    private void Awake()
    {
        part = GetComponent<PCComponentPickup>();

        if (unityOneShotSource == null)
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
        }
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        lastWorldPosition = transform.position;

        if (interactor == null) interactor = FindFirstObjectByType<ElectricBoxInteractor>();

        PreloadClip(partPickupClip);
        PreloadClip(partDroppedClip);
        PreloadClip(partInstalledClip);
        PreloadClip(partInstallBlockedClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void OnEnable() { }

    private void OnDisable() { }

    private void Update()
    {
        if (interactor == null) interactor = FindFirstObjectByType<ElectricBoxInteractor>();
        if (interactor == null) return;

        bool isHeldNow = interactor.HeldPart == part;
        if (isHeldNow && !wasHeld)
        {
            lastWorldPosition = transform.position;
            HandlePickup();
        }
        else if (!isHeldNow && wasHeld)
        {
            if (pendingDrop != null) StopCoroutine(pendingDrop);
            pendingDrop = StartCoroutine(PlayDropNextFrame());
        }
        wasHeld = isHeldNow;
    }

    private IEnumerator PlayDropNextFrame()
    {
        yield return null;
        HandleDropped();
        pendingDrop = null;
    }

    private void OnDestroy()
    {
        if (pendingDrop != null) { StopCoroutine(pendingDrop); pendingDrop = null; }
        HandleInstalled();
    }

    private void HandlePickup()
    {
        if (IsFMODActive)
        {
            if (!partPickupEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(partPickupEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(lastWorldPosition));
                instance.setVolume(pickupVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(partPickupClip, lastWorldPosition, pickupVolume);
        }
    }

    private void HandleDropped()
    {
        Vector3 pos = transform.position;
        if (IsFMODActive)
        {
            if (!partDroppedEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(partDroppedEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(droppedVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(partDroppedClip, pos, droppedVolume);
        }
    }

    private void HandleInstalled()
    {
        if (IsFMODActive)
        {
            if (!partInstalledEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(partInstalledEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(lastWorldPosition));
                instance.setVolume(installedVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            if (partInstalledClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f;
                if (AudioManager.Instance != null) AudioManager.Instance.EnsureActiveAudioListener();
                if (partInstalledClip.loadState == AudioDataLoadState.Unloaded) partInstalledClip.LoadAudioData();
                AudioSource.PlayClipAtPoint(partInstalledClip, transform.position, volume * installedVolume);
            }
        }
    }

    public void PlayInstallBlocked()
    {
        Vector3 pos = transform.position;
        if (IsFMODActive)
        {
            if (!partInstallBlockedEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(partInstallBlockedEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(installBlockedVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(partInstallBlockedClip, pos, installBlockedVolume);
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
        Debug.Log($"[Audio Bridge] PCComponent (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
    }
}