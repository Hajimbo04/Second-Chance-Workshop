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

    private void Awake()
    {
        disassemblyController = GetComponent<DisassemblyController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
        }
        unityAudioSource.spatialBlend = 0f;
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
        }
    }

    private void OnDisable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltRemoved -= HandleBoltRemoved;
            disassemblyController.OnBoltLandedInTray -= HandleBoltLandedInTray;
            disassemblyController.OnPanelExtracted -= HandlePanelExtracted;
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
        if (boltHoldLoopClip == null) return;

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
        }

        unityAudioSource.spatialBlend = 0f;
        unityAudioSource.mute = false;

        if (!unityAudioSource.isPlaying || unityAudioSource.clip != boltHoldLoopClip)
        {
            unityAudioSource.clip = boltHoldLoopClip;
            unityAudioSource.loop = true;
            float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
            if (volume <= 0.001f) volume = 1f;
            unityAudioSource.volume = volume;
            unityAudioSource.Play();
        }
    }

    private void StopUnityHoldLoop()
    {
        if (unityAudioSource != null && unityAudioSource.isPlaying && unityAudioSource.clip == boltHoldLoopClip)
        {
            unityAudioSource.Stop();
        }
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
            unityAudioSource.spatialBlend = 0f;
            unityAudioSource.mute = false;
            unityAudioSource.PlayOneShot(clip, volume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, position, volume);
        }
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
