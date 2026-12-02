using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Looping engine audio bridge for car traffic actors.
/// Placed alongside WaypointWalker; the loop plays only while the actor is moving.
/// </summary>
[RequireComponent(typeof(WaypointWalker))]
public class TrafficMovementAudioBridge : MonoBehaviour
{
    [Header("Car Loop (Engine)")]
    [Tooltip("LOOPING FMOD event for the car engine. Must loop in FMOD Studio.")]
    [SerializeField] private EventReference carLoopEvent;
    [Tooltip("Looping Unity clip for the car engine.")]
    [SerializeField] private AudioClip carLoopClip;
    [Tooltip("Volume multiplier for the car engine loop (0-1).")]
    [Range(0f, 1f)] public float carLoopVolume = 1f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Unity Pitch By Speed")]
    [Tooltip("Speed at which Unity pitch equals 1.0. Pitch scales with walker.speed / referenceSpeed.")]
    [Min(0.01f)] public float referenceSpeed = 3f;
    [Tooltip("Minimum Unity pitch multiplier.")]
    [Min(0f)] public float minPitch = 0.7f;
    [Tooltip("Maximum Unity pitch multiplier.")]
    [Min(0f)] public float maxPitch = 1.4f;

    [Header("3D Attributes")]
    [Min(0f)] public float minDistance = 2f;
    [Min(0f)] public float maxDistance = 40f;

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

    private WaypointWalker walker;
    private EventInstance loopInstance;
    private bool isLoopInstanceValid = false;
    private bool isLoopPlaying = false;

    private AudioSource unityLoopSource;
    private bool isUnityLoopPlaying = false;

    private void Awake()
    {
        walker = GetComponent<WaypointWalker>();

        unityLoopSource = gameObject.AddComponent<AudioSource>();
        unityLoopSource.playOnAwake = false;
        unityLoopSource.loop = true;
        unityLoopSource.spatialBlend = 1f;
        unityLoopSource.minDistance = minDistance;
        unityLoopSource.maxDistance = maxDistance;

        PreloadClip(carLoopClip);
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
        if (!carLoopEvent.IsNull)
        {
            loopInstance = RuntimeManager.CreateInstance(carLoopEvent);
            isLoopInstanceValid = true;
        }
    }

    private void Update()
    {
        if (walker == null) return;

        bool shouldPlay = walker.IsMoving && walker.speed > 0f;
        bool fmodActive = IsFMODActive;

        if (shouldPlay)
        {
            if (fmodActive)
            {
                StopUnityLoop();
                if (isLoopInstanceValid)
                {
                    if (!isLoopPlaying)
                    {
                        StartLoop();
                    }
                    else
                    {
                        loopInstance.setVolume(carLoopVolume);
                    }
                    Vector3 velocity = walker.TravelDirection * walker.speed;
                    loopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform, velocity));
                }
            }
            else
            {
                StopLoop(immediate: false);
                StartUnityLoop();
            }
        }
        else
        {
            StopLoop(immediate: false);
            StopUnityLoop();
        }
    }

    private void StartLoop()
    {
        if (isLoopPlaying || !isLoopInstanceValid) return;

        Vector3 velocity = walker.TravelDirection * walker.speed;
        loopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform, velocity));
        loopInstance.setVolume(carLoopVolume);
        loopInstance.start();
        isLoopPlaying = true;
    }

    private void StopLoop(bool immediate)
    {
        if (!isLoopPlaying || !isLoopInstanceValid) return;

        loopInstance.stop(immediate ? FMOD.Studio.STOP_MODE.IMMEDIATE : FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        isLoopPlaying = false;
    }

    private void StartUnityLoop()
    {
        AudioClip clip = carLoopClip;
        if (clip == null || isUnityLoopPlaying) return;

        if (unityLoopSource == null)
        {
            unityLoopSource = gameObject.AddComponent<AudioSource>();
            unityLoopSource.playOnAwake = false;
        }

        unityLoopSource.spatialBlend = 1f;
        unityLoopSource.minDistance = minDistance;
        unityLoopSource.maxDistance = maxDistance;
        unityLoopSource.mute = false;
        unityLoopSource.clip = clip;
        unityLoopSource.loop = true;
        unityLoopSource.pitch = PitchForSpeed();

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
        if (volume <= 0.001f) volume = 1f;
        unityLoopSource.volume = volume * carLoopVolume;
        unityLoopSource.Play();
        isUnityLoopPlaying = true;
    }

    private void StopUnityLoop()
    {
        if (!isUnityLoopPlaying) return;

        if (unityLoopSource != null && unityLoopSource.isPlaying)
        {
            unityLoopSource.Stop();
        }
        isUnityLoopPlaying = false;
    }

    private float PitchForSpeed()
    {
        float normalized = walker.speed / Mathf.Max(0.01f, referenceSpeed);
        return Mathf.Clamp(normalized, minPitch, maxPitch);
    }

    private void OnDestroy()
    {
        if (isLoopInstanceValid)
        {
            loopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            loopInstance.release();
        }
    }
}