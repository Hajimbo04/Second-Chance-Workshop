using UnityEngine;
using FMODUnity;

/// <summary>
/// Per-step footstep audio for pedestrian traffic actors.
/// Plays a one-shot every stepDistance metres while the WaypointWalker is moving.
/// </summary>
[RequireComponent(typeof(WaypointWalker))]
public class TrafficFootstepAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Configuration")]
    [Tooltip("One-shot FMOD footstep event. Use a Multi Instrument for per-step variation.")]
    [SerializeField] private EventReference footstepEvent;

    [Header("Step Timing")]
    [Tooltip("Distance in metres the actor must travel before triggering a footstep.")]
    [Min(0.01f)] public float stepDistance = 2.0f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for footsteps (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float footstepVolume = 1f;

    [Header("3D Attributes")]
    [Min(0f)] public float minDistance = 1f;
    [Min(0f)] public float maxDistance = 20f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for footsteps. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Randomly picked one-shot clips for footsteps.")]
    [SerializeField] private AudioClip[] footstepClips;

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
    private float distanceTraveled;
    private Vector3 previousPosition;

    private void Awake()
    {
        walker = GetComponent<WaypointWalker>();
        previousPosition = transform.position;

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
            }
        }
        unityAudioSource.spatialBlend = 1f;
        unityAudioSource.minDistance = minDistance;
        unityAudioSource.maxDistance = maxDistance;
    }

    private void Update()
    {
        if (walker == null) return;

        Vector3 horizontalMove = transform.position - previousPosition;
        horizontalMove.y = 0f;
        previousPosition = transform.position;

        if (!walker.IsMoving || walker.speed <= 0f)
        {
            distanceTraveled = 0f;
            return;
        }

        distanceTraveled += horizontalMove.magnitude;
        if (distanceTraveled >= stepDistance)
        {
            distanceTraveled = 0f;
            PlayFootstep();
        }
    }

    private void PlayFootstep()
    {
        if (IsFMODActive)
        {
            if (footstepEvent.IsNull) return;

            var stepInstance = RuntimeManager.CreateInstance(footstepEvent);
            stepInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
            stepInstance.setVolume(footstepVolume);
            stepInstance.start();
            stepInstance.release();
        }
        else
        {
            PlayUnityFootstep();
        }
    }

    private void PlayUnityFootstep()
    {
        if (footstepClips == null || footstepClips.Length == 0) return;

        AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
        if (clip == null || unityAudioSource == null) return;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        unityAudioSource.pitch = Random.Range(0.92f, 1.08f);
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;
        unityAudioSource.PlayOneShot(clip, volume * footstepVolume);
    }

    private void OnDisable()
    {
        distanceTraveled = 0f;
    }
}