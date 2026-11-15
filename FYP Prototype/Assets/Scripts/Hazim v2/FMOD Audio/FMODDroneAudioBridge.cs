using UnityEngine;
using UnityEngine.Serialization;
using FMODUnity;
using FMOD.Studio;

public class DroneAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("LOOPING event played for the drone's continuous engine hum/hover. " +
             "The event must loop in FMOD Studio (loop region or Loop Playback on the instrument).")]
    [SerializeField] private EventReference droneEngineLoopEvent;

    [Tooltip("One-shot played when an incoming missile is detected or launched toward the drone.")]
    [SerializeField] private EventReference incomingMissileEvent;

    [Tooltip("One-shot played when the drone executes its optical or radar scan.")]
    [SerializeField] private EventReference droneScanningEvent;

    [Header("Stop Behaviour")]
    [Tooltip("ON = let FMOD's AHDSR release fade the engine loop out. OFF = cut instantly.")]
    [SerializeField] private bool allowFadeOutOnRelease = true;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for Unity Native baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for Unity native engine hum loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping audio clip for the drone engine hum.")]
    [SerializeField] private AudioClip droneEngineLoopClip;
    [Tooltip("One-shot clip for the incoming missile sound.")]
    [SerializeField] private AudioClip incomingMissileClip;
    [Tooltip("One-shot clip for the drone scanning sound.")]
    [SerializeField] private AudioClip droneScanningClip;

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

    // FMOD Instance for looping engine hum
    private EventInstance engineLoopInstance;
    private bool isEngineInstanceValid = false;
    private bool isEngineLoopPlaying = false;

    // Dedicated Unity Native sources for loop vs one-shots to prevent voice cannibalization
    private AudioSource unityLoopSource;
    private AudioSource unityOneShotSource;
    private bool isUnityLoopPlaying = false;

    private void Awake()
    {
        // 1. Setup looping AudioSource (for Unity Native engine hum)
        if (unityAudioSource != null)
        {
            unityLoopSource = unityAudioSource;
        }
        else
        {
            unityLoopSource = gameObject.AddComponent<AudioSource>();
            unityLoopSource.playOnAwake = false;
        }
        unityLoopSource.spatialBlend = 1f; // 3D spatial sound for drone
        unityLoopSource.loop = true;

        // 2. Setup dedicated one-shot AudioSource
        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 1f;

        // Preload clips into memory
        PreloadClip(droneEngineLoopClip);
        PreloadClip(incomingMissileClip);
        PreloadClip(droneScanningClip);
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
        if (!droneEngineLoopEvent.IsNull)
        {
            engineLoopInstance = RuntimeManager.CreateInstance(droneEngineLoopEvent);
            isEngineInstanceValid = true;
        }
    }

    private void OnEnable()
    {
        StartEngineLoop();
    }

    private void OnDisable()
    {
        StopEngineLoop(immediate: true);
        StopUnityEngineLoop();
    }

    private void Update()
    {
        // Dynamically handle backend switching (FMOD vs Unity Native) during runtime
        bool fmodActive = IsFMODActive;

        if (fmodActive)
        {
            StopUnityEngineLoop();
            if (isEngineInstanceValid)
            {
                StartEngineLoop();
                // Keep 3D attributes updated to the drone's moving position
                engineLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
            }
        }
        else
        {
            StopEngineLoop(immediate: false);
            StartUnityEngineLoop();
        }
    }

    private void StartEngineLoop()
    {
        if (!IsFMODActive) return;
        if (isEngineLoopPlaying || !isEngineInstanceValid) return;

        engineLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
        engineLoopInstance.start();
        isEngineLoopPlaying = true;
    }

    private void StopEngineLoop(bool immediate)
    {
        if (!isEngineLoopPlaying || !isEngineInstanceValid) return;

        bool fade = allowFadeOutOnRelease && !immediate;
        engineLoopInstance.stop(fade ? FMOD.Studio.STOP_MODE.ALLOWFADEOUT : FMOD.Studio.STOP_MODE.IMMEDIATE);
        isEngineLoopPlaying = false;
    }

    private void StartUnityEngineLoop()
    {
        if (droneEngineLoopClip == null || isUnityLoopPlaying) return;

        if (unityLoopSource == null)
        {
            unityLoopSource = gameObject.AddComponent<AudioSource>();
            unityLoopSource.playOnAwake = false;
        }

        unityLoopSource.spatialBlend = 1f;
        unityLoopSource.mute = false;
        unityLoopSource.clip = droneEngineLoopClip;
        unityLoopSource.loop = true;

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
        if (volume <= 0.001f) volume = 1f;
        unityLoopSource.volume = volume;
        unityLoopSource.Play();
        isUnityLoopPlaying = true;
    }

    private void StopUnityEngineLoop()
    {
        if (!isUnityLoopPlaying) return;

        if (unityLoopSource != null && unityLoopSource.isPlaying)
        {
            unityLoopSource.Stop();
        }
        isUnityLoopPlaying = false;
    }

    /// <label>Public Trigger: Incoming Missile Sound</label>
    /// <summary>Call this method from your drone AI/combat controller when a missile targets the drone.</summary>
    public void PlayIncomingMissile()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!incomingMissileEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(incomingMissileEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(incomingMissileClip, pos);
        }
    }

    /// <label>Public Trigger: Scanning Sound</label>
    /// <summary>Call this method from your drone behavior script when scanning begins.</summary>
    public void PlayScanningSound()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!droneScanningEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(droneScanningEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(droneScanningClip, pos);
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
            unityOneShotSource.spatialBlend = 1f;
        }

        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 1f;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume);
        Debug.Log($"[Audio Bridge] Drone Clip (Unity): Playing '{clip.name}' (Vol={volume}) on {unityOneShotSource.gameObject.name}");
    }

    private void OnDestroy()
    {
        if (isEngineInstanceValid)
        {
            engineLoopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            engineLoopInstance.release();
        }
    }
}