using UnityEngine;
using UnityEngine.Serialization;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(DisassemblyController))]
public class DisassemblyAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("LOOPING event played for exactly as long as Left-Click is held on a bolt (screwing or unscrewing). " +
             "The event must loop in FMOD Studio (loop region or Loop Playback on the instrument).")]
    [FormerlySerializedAs("boltTurnEvent")]
    [SerializeField] private EventReference boltHoldLoopEvent;

    [Tooltip("One-shot played when a screw is completely extracted and pops out.")]
    [SerializeField] private EventReference boltRemovedEvent;

    [Tooltip("One-shot played when an extracted screw lands in the parts tray.")]
    [SerializeField] private EventReference screwTrayEvent;

    [Tooltip("One-shot played when the access cover / back panel is detached and extracted.")]
    [SerializeField] private EventReference panelExtractedEvent;

    [Tooltip("One-shot played when the correct screwdriver is used on a screw.")]
    [SerializeField] private EventReference screwFitEvent;

    [Tooltip("One-shot played when an incorrect screwdriver is used on a screw.")]
    [SerializeField] private EventReference screwNotFitEvent;

    [Header("Stop Behaviour")]
    [Tooltip("ON = let FMOD's AHDSR release fade the loop out (recommended, avoids clicks). OFF = cut instantly.")]
    [SerializeField] private bool allowFadeOutOnRelease = true;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for Unity native audio loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping clip played while holding/turning bolt.")]
    [SerializeField] private AudioClip boltHoldLoopClip;
    [Tooltip("One-shot played when a screw is completely extracted and pops out.")]
    [SerializeField] private AudioClip boltRemovedClip;
    [Tooltip("One-shot played when an extracted screw lands in the parts tray.")]
    [SerializeField] private AudioClip screwTrayClip;
    [Tooltip("One-shot played when the access cover / back panel is detached and extracted.")]
    [SerializeField] private AudioClip panelExtractedClip;
    [Tooltip("One-shot played when the correct screwdriver is used on a screw.")]
    [SerializeField] private AudioClip screwFitClip;
    [Tooltip("One-shot played when an incorrect screwdriver is used on a screw.")]
    [SerializeField] private AudioClip screwNotFitClip;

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

    private DisassemblyController disassemblyController;
    private EventInstance holdLoopInstance;
    private bool isLoopInstanceValid = false;
    private bool isLoopPlaying = false;

    // Dedicated sources for loop vs one-shots to prevent voice cannibalization
    private AudioSource unityLoopSource;
    private AudioSource unityOneShotSource;
    private bool isUnityLoopPlaying = false;

    private void Awake()
    {
        disassemblyController = GetComponent<DisassemblyController>();

        // 1. Setup looping AudioSource (for bolt turn loop)
        if (unityAudioSource != null)
        {
            unityLoopSource = unityAudioSource;
        }
        else
        {
            unityLoopSource = gameObject.AddComponent<AudioSource>();
            unityLoopSource.playOnAwake = false;
        }
        unityLoopSource.spatialBlend = 0f;
        unityLoopSource.loop = true;

        // 2. Setup dedicated one-shot AudioSource (so PlayOneShot is never killed by StopUnityHoldLoop)
        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        // Preload clips into memory so PlayOneShot never drops them
        PreloadClip(boltHoldLoopClip);
        PreloadClip(boltRemovedClip);
        PreloadClip(screwTrayClip);
        PreloadClip(panelExtractedClip);
        PreloadClip(screwFitClip);
        PreloadClip(screwNotFitClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void Start()
    {
        if (!boltHoldLoopEvent.IsNull)
        {
            holdLoopInstance = RuntimeManager.CreateInstance(boltHoldLoopEvent);
            isLoopInstanceValid = true;
        }
    }

    private void OnEnable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltRemoved += HandleBoltRemoved;
            disassemblyController.OnBoltLandedInTray += HandleBoltLandedInTray;
            disassemblyController.OnPanelExtracted += HandlePanelExtracted;
            disassemblyController.OnScrewFit += HandleScrewFit;
            disassemblyController.OnScrewNotFit += HandleScrewNotFit;
        }
    }

    private void OnDisable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltRemoved -= HandleBoltRemoved;
            disassemblyController.OnBoltLandedInTray -= HandleBoltLandedInTray;
            disassemblyController.OnPanelExtracted -= HandlePanelExtracted;
            disassemblyController.OnScrewFit -= HandleScrewFit;
            disassemblyController.OnScrewNotFit -= HandleScrewNotFit;
        }
        StopHoldLoop(immediate: true);
        StopUnityHoldLoop();
    }

    private void Update()
    {
        if (disassemblyController == null) return;

        bool shouldPlay = disassemblyController.IsHoldingBolt;
        bool fmodActive = IsFMODActive;

        if (shouldPlay)
        {
            if (fmodActive)
            {
                StopUnityHoldLoop();
                if (isLoopInstanceValid)
                {
                    StartHoldLoop();
                    holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
                }
            }
            else
            {
                StopHoldLoop(immediate: false);
                StartUnityHoldLoop();
            }
        }
        else
        {
            StopHoldLoop(immediate: false);
            StopUnityHoldLoop();
        }
    }

    private void StartHoldLoop()
    {
        if (isLoopPlaying || !isLoopInstanceValid) return;

        holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
        holdLoopInstance.start();
        isLoopPlaying = true;
    }

    private void StopHoldLoop(bool immediate)
    {
        if (!isLoopPlaying || !isLoopInstanceValid) return;

        bool fade = allowFadeOutOnRelease && !immediate;
        holdLoopInstance.stop(fade ? FMOD.Studio.STOP_MODE.ALLOWFADEOUT : FMOD.Studio.STOP_MODE.IMMEDIATE);
        isLoopPlaying = false;
    }

    private void StartUnityHoldLoop()
    {
        if (boltHoldLoopClip == null || isUnityLoopPlaying) return;

        if (unityLoopSource == null)
        {
            unityLoopSource = gameObject.AddComponent<AudioSource>();
            unityLoopSource.playOnAwake = false;
        }

        unityLoopSource.spatialBlend = 0f;
        unityLoopSource.mute = false;
        unityLoopSource.clip = boltHoldLoopClip;
        unityLoopSource.loop = true;

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
        if (volume <= 0.001f) volume = 1f;
        unityLoopSource.volume = volume;
        unityLoopSource.Play();
        isUnityLoopPlaying = true;
    }

    private void StopUnityHoldLoop()
    {
        if (!isUnityLoopPlaying) return;

        if (unityLoopSource != null && unityLoopSource.isPlaying)
        {
            unityLoopSource.Stop();
        }
        isUnityLoopPlaying = false;
    }

    private void HandleBoltRemoved()
    {
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;

        if (IsFMODActive)
        {
            if (!boltRemovedEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(boltRemovedEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(boltRemovedClip, pos);
        }
    }

    private void HandleBoltLandedInTray(Vector3 trayPosition)
    {
        if (IsFMODActive)
        {
            if (!screwTrayEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(screwTrayEvent, trayPosition);
            }
        }
        else
        {
            PlayUnityClip(screwTrayClip, trayPosition);
        }
    }

    private void HandlePanelExtracted(Vector3 panelPosition)
    {
        if (IsFMODActive)
        {
            if (!panelExtractedEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(panelExtractedEvent, panelPosition);
            }
        }
        else
        {
            PlayUnityClip(panelExtractedClip, panelPosition);
        }
    }

    private void HandleScrewFit()
    {
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;

        if (IsFMODActive)
        {
            if (!screwFitEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(screwFitEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(screwFitClip, pos);
        }
    }

    private void HandleScrewNotFit()
    {
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;

        if (IsFMODActive)
        {
            if (!screwNotFitEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(screwNotFitEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(screwNotFitClip, pos);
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

        // Dedicated one-shot source guarantees no interference with the hold loop
        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume);
        Debug.Log($"[Audio Bridge] Disassembly Clip (Unity): Playing '{clip.name}' (Vol={volume}) on {unityOneShotSource.gameObject.name}");
    }

    private void OnDestroy()
    {
        if (isLoopInstanceValid)
        {
            holdLoopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            holdLoopInstance.release();
        }
    }
}
