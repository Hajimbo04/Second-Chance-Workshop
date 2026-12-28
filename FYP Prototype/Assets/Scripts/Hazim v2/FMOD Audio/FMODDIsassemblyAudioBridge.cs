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

    [Tooltip("One-shot played when the access cover / back panel is reattached to the chassis.")]
    [SerializeField] private EventReference panelReattachEvent;

    [Tooltip("One-shot played when a loose bolt / screw is picked up from the tray or table.")]
    [SerializeField] private EventReference boltPickupEvent;

    [Tooltip("One-shot played when a loose bolt / screw is put back down to the tray or table.")]
    [SerializeField] private EventReference boltPutDownEvent;

    [Tooltip("One-shot played when a bolt is snapped / inserted into its screw hole.")]
    [SerializeField] private EventReference boltInsertEvent;

    [Header("Stop Behaviour")]
    [Tooltip("ON = let FMOD's AHDSR release fade the loop out (recommended, avoids clicks). OFF = cut instantly.")]
    [SerializeField] private bool allowFadeOutOnRelease = true;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for bolt hold/turn loop (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float boltHoldVolume = 1f;
    [Tooltip("Volume multiplier for bolt removed one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float boltRemovedVolume = 1f;
    [Tooltip("Volume multiplier for screw tray land one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float screwTrayVolume = 1f;
    [Tooltip("Volume multiplier for panel extracted one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float panelExtractedVolume = 1f;
    [Tooltip("Volume multiplier for screw fit one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float screwFitVolume = 1f;
    [Tooltip("Volume multiplier for screw not fit one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float screwNotFitVolume = 1f;
    [Tooltip("Volume multiplier for panel reattach one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float panelReattachVolume = 1f;
    [Tooltip("Volume multiplier for bolt pickup one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float boltPickupVolume = 1f;
    [Tooltip("Volume multiplier for bolt put down one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float boltPutDownVolume = 1f;
    [Tooltip("Volume multiplier for bolt insert one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float boltInsertVolume = 1f;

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
    [Tooltip("One-shot clip played when the access cover / back panel is reattached to the chassis.")]
    [SerializeField] private AudioClip panelReattachClip;
    [Tooltip("One-shot clip played when a loose bolt / screw is picked up.")]
    [SerializeField] private AudioClip boltPickupClip;
    [Tooltip("One-shot clip played when a loose bolt / screw is put back down.")]
    [SerializeField] private AudioClip boltPutDownClip;
    [Tooltip("One-shot clip played when a bolt is snapped / inserted into its screw hole.")]
    [SerializeField] private AudioClip boltInsertClip;

    [Header("Granular DSP Customization")]
    [SerializeField] private AudioClip customGranularClip;
    [Tooltip("Dedicated audio clip sliced by GranularSynthDSP in Version B. Falls back to the Unity Native clip if left empty.")]
    [SerializeField] private AudioClip granularSourceClip;
    [SerializeField] private Vector2 grainDensityRange = new Vector2(20f, 85f);
    [SerializeField] private Vector2 grainDurationMsRange = new Vector2(40f, 85f);
    [SerializeField] private Vector2 playbackRateRange = new Vector2(0.85f, 1.15f);
    [Range(0f, 1f)] [SerializeField] private float granularGainMultiplier = 0.75f;

    [SerializeField] private GranularSynthDSP granularDSP;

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
    private ReassemblyController reassemblyController;
    private EventInstance holdLoopInstance;
    private bool isLoopInstanceValid = false;
    private bool isLoopPlaying = false;

    private AudioSource unityLoopSource;
    private AudioSource unityOneShotSource;
    private bool isUnityLoopPlaying = false;

    private void Awake()
    {
        disassemblyController = GetComponent<DisassemblyController>();
        reassemblyController = GetComponent<ReassemblyController>();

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

        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(boltHoldLoopClip);
        PreloadClip(boltRemovedClip);
        PreloadClip(screwTrayClip);
        PreloadClip(panelExtractedClip);
        PreloadClip(screwFitClip);
        PreloadClip(screwNotFitClip);
        PreloadClip(panelReattachClip);
        PreloadClip(boltPickupClip);
        PreloadClip(boltPutDownClip);
        PreloadClip(boltInsertClip);

        AudioClip granClip = granularSourceClip != null ? granularSourceClip : (customGranularClip != null ? customGranularClip : boltHoldLoopClip);
        var existingDsps = GetComponents<GranularSynthDSP>();
        foreach (var d in existingDsps) { if (d.SourceClip == granClip && granClip != null) { granularDSP = d; break; } }
        if (granularDSP == null) {
            granularDSP = gameObject.AddComponent<GranularSynthDSP>();
            if (granClip != null) granularDSP.SourceClip = granClip;
        }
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
        if (reassemblyController != null)
        {
            reassemblyController.OnBackPanelInstalled += HandlePanelReattached;
            reassemblyController.OnPartPickedUp += HandlePartPickedUp;
            reassemblyController.OnPartDropped += HandlePartDropped;
            reassemblyController.OnPartSnapped += HandlePartSnapped;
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
        if (reassemblyController != null)
        {
            reassemblyController.OnBackPanelInstalled -= HandlePanelReattached;
            reassemblyController.OnPartPickedUp -= HandlePartPickedUp;
            reassemblyController.OnPartDropped -= HandlePartDropped;
            reassemblyController.OnPartSnapped -= HandlePartSnapped;
        }
        StopHoldLoop(immediate: true);
        StopUnityHoldLoop();
        if (granularDSP != null) granularDSP.IsActive = false;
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
                    if (!isLoopPlaying)
                    {
                        StartHoldLoop();
                    }
                    else
                    {
                        holdLoopInstance.setVolume(boltHoldVolume);
                    }
                    holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
                }

                if (granularDSP != null)
                {
                    granularDSP.IsActive = true;
                    float prog = disassemblyController.CurrentBoltProgress;
                    bool unscrew = disassemblyController.IsUnscrewing;
                    float sfxVol = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;

                    granularDSP.SetParams(
                        density: Mathf.Lerp(grainDensityRange.x, grainDensityRange.y, prog),
                        durMs: Mathf.Lerp(grainDurationMsRange.y, grainDurationMsRange.x, prog),
                        rate: unscrew ? Mathf.Lerp(playbackRateRange.x, playbackRateRange.y, prog) : Mathf.Lerp(playbackRateRange.y, playbackRateRange.x, prog),
                        cutoff: Mathf.Lerp(4000f, 8000f, prog),
                        gain: boltHoldVolume * sfxVol * granularGainMultiplier,
                        matID: 0
                    );
                }
            }
            else
            {
                StopHoldLoop(immediate: false);
                StartUnityHoldLoop();
                if (granularDSP != null) granularDSP.IsActive = false;
            }
        }
        else
        {
            StopHoldLoop(immediate: false);
            StopUnityHoldLoop();
            if (granularDSP != null) granularDSP.IsActive = false;
        }
    }

    private void StartHoldLoop()
    {
        if (isLoopPlaying || !isLoopInstanceValid) return;

        holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
        holdLoopInstance.setVolume(boltHoldVolume);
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
        unityLoopSource.volume = volume * boltHoldVolume;
        unityLoopSource.pitch = 1f;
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
                var instance = RuntimeManager.CreateInstance(boltRemovedEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(boltRemovedVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(boltRemovedClip, pos, boltRemovedVolume);
        }
    }

    private void HandleBoltLandedInTray(Vector3 trayPosition)
    {
        if (IsFMODActive)
        {
            if (!screwTrayEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(screwTrayEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(trayPosition));
                instance.setVolume(screwTrayVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(screwTrayClip, trayPosition, screwTrayVolume);
        }
    }

    private void HandlePanelExtracted(Vector3 panelPosition)
    {
        if (IsFMODActive)
        {
            if (!panelExtractedEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(panelExtractedEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(panelPosition));
                instance.setVolume(panelExtractedVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(panelExtractedClip, panelPosition, panelExtractedVolume);
        }
    }

    private void HandleScrewFit()
    {
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;

        if (IsFMODActive)
        {
            if (!screwFitEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(screwFitEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(screwFitVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(screwFitClip, pos, screwFitVolume);
        }
    }

    private void HandleScrewNotFit()
    {
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;

        if (IsFMODActive)
        {
            if (!screwNotFitEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(screwNotFitEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(screwNotFitVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(screwNotFitClip, pos, screwNotFitVolume);
        }
    }

    private void HandlePanelReattached()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!panelReattachEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(panelReattachEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(panelReattachVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(panelReattachClip, pos, panelReattachVolume);
        }
        Debug.Log($"[Audio Bridge] Disassembly (Panel reattach) on {gameObject.name}");
    }

    private void HandlePartPickedUp(GameObject part)
    {
        if (part == null) return;
        if (disassemblyController != null && !part.CompareTag(disassemblyController.boltTag)) return;
        Vector3 pos = part.transform.position;

        if (IsFMODActive)
        {
            if (!boltPickupEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(boltPickupEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(boltPickupVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(boltPickupClip, pos, boltPickupVolume);
        }
        Debug.Log($"[Audio Bridge] Disassembly (Bolt pickup) on {gameObject.name}");
    }

    private void HandlePartDropped(GameObject part)
    {
        if (part == null) return;
        if (disassemblyController != null && !part.CompareTag(disassemblyController.boltTag)) return;
        Vector3 pos = part.transform.position;

        if (IsFMODActive)
        {
            if (!boltPutDownEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(boltPutDownEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(boltPutDownVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(boltPutDownClip, pos, boltPutDownVolume);
        }
        Debug.Log($"[Audio Bridge] Disassembly (Bolt put down) on {gameObject.name}");
    }

    private void HandlePartSnapped(GameObject part)
    {
        if (part == null) return;
        if (disassemblyController != null && !part.CompareTag(disassemblyController.boltTag)) return;
        Vector3 pos = part.transform.position;

        if (IsFMODActive)
        {
            if (!boltInsertEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(boltInsertEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(boltInsertVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(boltInsertClip, pos, boltInsertVolume);
        }
        Debug.Log($"[Audio Bridge] Disassembly (Bolt insert) on {gameObject.name}");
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
        Debug.Log($"[Audio Bridge] Disassembly Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {unityOneShotSource.gameObject.name}");
    }

    private void OnDestroy()
    {
        if (isLoopInstanceValid)
        {
            holdLoopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            holdLoopInstance.release();
        }
        if (granularDSP != null) granularDSP.IsActive = false;
    }
}







