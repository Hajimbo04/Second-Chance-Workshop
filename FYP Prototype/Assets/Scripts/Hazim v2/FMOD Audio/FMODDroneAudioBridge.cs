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

    [Tooltip("One-shot played when the workshop explodes (called at explosion position, not drone).")]
    [SerializeField] private EventReference workshopExplosionEvent;

    [Header("Stop Behaviour")]
    [Tooltip("ON = let FMOD's AHDSR release fade the engine loop out. OFF = cut instantly.")]
    [SerializeField] private bool allowFadeOutOnRelease = true;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for Unity Native baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for the drone engine/propeller loop (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float engineVolume = 1f;
    [Tooltip("Volume multiplier for the workshop explosion one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float explosionVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for Unity native engine hum loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping audio clip for the drone engine hum.")]
    [SerializeField] private AudioClip droneEngineLoopClip;
    [Tooltip("One-shot clip for the incoming missile sound.")]
    [SerializeField] private AudioClip incomingMissileClip;
    [Tooltip("One-shot clip for the drone scanning sound.")]
    [SerializeField] private AudioClip droneScanningClip;
    [Tooltip("One-shot clip for the workshop explosion sound.")]
    [SerializeField] private AudioClip workshopExplosionClip;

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

    [Header("Follow Target")]
    [Tooltip("Transform the FMOD engine loop follows (e.g. DroneRoot). Defaults to this GameObject.")]
    [SerializeField] private Transform followTarget;

    /// <summary>External setter so DroneArrivalController can wire the moving drone root.</summary>
    public Transform FollowTarget { set { followTarget = value; } }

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
        PreloadClip(workshopExplosionClip);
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
        EnsureEngineInstance();
    }

    private void EnsureEngineInstance()
    {
        if (isEngineInstanceValid || droneEngineLoopEvent.IsNull) return;

        engineLoopInstance = RuntimeManager.CreateInstance(droneEngineLoopEvent);
        isEngineInstanceValid = true;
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
            EnsureEngineInstance();

            if (isEngineInstanceValid)
            {
                // Recover only if FMOD fully stopped the event unexpectedly (e.g. event not looping at runtime)
                if (isEngineLoopPlaying)
                {
                    engineLoopInstance.getPlaybackState(out PLAYBACK_STATE state);
                    if (state == PLAYBACK_STATE.STOPPED)
                    {
                        isEngineLoopPlaying = false;
                        StartEngineLoop();
                    }
                    else
                    {
                        // Update volume in real-time if slider changed
                        engineLoopInstance.setVolume(engineVolume);
                    }
                }
                else
                {
                    StartEngineLoop();
                }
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

        EnsureEngineInstance();
        if (isEngineLoopPlaying || !isEngineInstanceValid) return;

        Transform target = followTarget != null ? followTarget : transform;
        // Attach so FMOD tracks this moving emitter (and uses its 3D attributes) each frame
        RuntimeManager.AttachInstanceToGameObject(engineLoopInstance, target.gameObject);
        engineLoopInstance.setVolume(engineVolume);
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
        unityLoopSource.volume = volume * engineVolume;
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

    /// <label>Public Trigger: Workshop Explosion Sound</label>
    /// <summary>Call this method when the workshop explodes. Position is the explosion point, not the drone.</summary>
    public void PlayExplosionSound(Vector3 explosionPosition)
    {
        Vector3 pos = explosionPosition;

        if (IsFMODActive)
        {
            if (!workshopExplosionEvent.IsNull)
            {
                // Create temporary instance for volume control
                var instance = RuntimeManager.CreateInstance(workshopExplosionEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(explosionVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            if (workshopExplosionClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f;
                if (AudioManager.Instance != null) AudioManager.Instance.EnsureActiveAudioListener();
                if (workshopExplosionClip.loadState == AudioDataLoadState.Unloaded) workshopExplosionClip.LoadAudioData();
                AudioSource.PlayClipAtPoint(workshopExplosionClip, pos, volume * explosionVolume);
            }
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
            unityOneShotSource.spatialBlend = 1f;
        }

        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 1f;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume * volumeMultiplier);
        Debug.Log($"[Audio Bridge] Drone Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {unityOneShotSource.gameObject.name}");
    }

    private void OnDestroy()
    {
        if (isEngineInstanceValid)
        {
            RuntimeManager.DetachInstanceFromGameObject(engineLoopInstance);
            engineLoopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            engineLoopInstance.release();
        }
    }
}