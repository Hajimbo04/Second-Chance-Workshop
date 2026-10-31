using UnityEngine;
using UnityEngine.InputSystem;
using FMODUnity;
using FMOD.Studio;

public class WorkbenchCleaningAudio : MonoBehaviour
{
    [Header("Workbench Link")]
    [SerializeField] private PrecisionWorkbenchManager workbenchManager;

    [Header("FMOD Event Reference")]
    [Tooltip("Select your Tool_Scrubbing event here.")]
    [SerializeField] private EventReference scrubbingEvent;

    [Header("Telemetry Settings")]
    [SerializeField] private float velocitySmoothing = 8f;
    [SerializeField] private float maxScreenSpeed = 1500f; // Screen pixels per second mapping to 10.0 in FMOD
    [SerializeField] private float stopInactivityTimeout = 0.15f;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for scrubbing loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping scrubbing clip for Unity Native Audio.")]
    [SerializeField] private AudioClip scrubbingClip;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private EventInstance scrubbingInstance;
    private bool isInstanceValid = false;
    private bool isScrubbing = false;

    private Vector2 previousMousePosition;
    private float currentVelocityNormalized = 0f;
    private float lastWipeTime = 0f;
    private CleanableSurface activeSurface = null;

    void Start()
    {
        if (workbenchManager == null)
        {
            workbenchManager = FindFirstObjectByType<PrecisionWorkbenchManager>();
        }

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
            }
        }

        if (!scrubbingEvent.IsNull)
        {
            scrubbingInstance = RuntimeManager.CreateInstance(scrubbingEvent);
            isInstanceValid = true;
        }
    }

    void Update()
    {
        if (Mouse.current == null) return;

        Vector2 currentMousePos = Mouse.current.position.ReadValue();

        // Check if player is holding Left Click and moving
        if (Mouse.current.leftButton.isPressed)
        {
            DetectCleaningTarget(currentMousePos);

            if (activeSurface != null && !activeSurface.IsFullyClean)
            {
                float pixelDelta = (currentMousePos - previousMousePosition).magnitude;
                float instantSpeed = pixelDelta / Mathf.Max(Time.deltaTime, 0.0001f);
                float targetVelocity = Mathf.Clamp01(instantSpeed / maxScreenSpeed) * 10f;

                currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, targetVelocity, Time.deltaTime * velocitySmoothing);

                if (instantSpeed > 50f)
                {
                    lastWipeTime = Time.time;
                    StartScrubbingAudio();
                }

                if (IsFMODActive)
                {
                    StopUnityScrubbingAudio();
                    if (isInstanceValid)
                    {
                        scrubbingInstance.setParameterByName("Tool_Velocity", currentVelocityNormalized);
                        scrubbingInstance.setParameterByName("Rust_Level", activeSurface.DirtPercentage);
                        scrubbingInstance.setParameterByName("Material_ID", activeSurface.MaterialID);
                    }
                }
                else
                {
                    StopFMODScrubbingAudio();
                    UpdateUnityScrubbingTelemetry(currentVelocityNormalized);
                }
            }
            else
            {
                StopScrubbingAudio();
            }
        }
        else
        {
            StopScrubbingAudio();
        }

        if (isScrubbing && (Time.time - lastWipeTime > stopInactivityTimeout))
        {
            StopScrubbingAudio();
        }

        previousMousePosition = currentMousePos;
    }

    private void DetectCleaningTarget(Vector2 screenPos)
    {
        if (workbenchManager == null || workbenchManager.mainCamera == null)
            return;

        Ray ray = workbenchManager.mainCamera.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            activeSurface = hit.collider.GetComponentInParent<CleanableSurface>();
        }
        else
        {
            activeSurface = null;
        }
    }

    private void StartScrubbingAudio()
    {
        if (isScrubbing) return;

        if (IsFMODActive)
        {
            if (isInstanceValid)
            {
                scrubbingInstance.getPlaybackState(out PLAYBACK_STATE state);
                if (state != PLAYBACK_STATE.PLAYING)
                {
                    scrubbingInstance.start();
                }
            }
        }
        else
        {
            StartUnityScrubbingAudio();
        }

        isScrubbing = true;
    }

    private void StartUnityScrubbingAudio()
    {
        if (scrubbingClip == null || unityAudioSource == null) return;

        if (!unityAudioSource.isPlaying || unityAudioSource.clip != scrubbingClip)
        {
            unityAudioSource.clip = scrubbingClip;
            unityAudioSource.loop = true;
            unityAudioSource.Play();
        }
    }

    private void UpdateUnityScrubbingTelemetry(float velocityNormalized)
    {
        if (unityAudioSource == null) return;
        float sfxVol = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        unityAudioSource.volume = Mathf.Clamp01(velocityNormalized / 6f) * sfxVol;
        unityAudioSource.pitch = Mathf.Lerp(0.85f, 1.25f, velocityNormalized / 10f);
    }

    private void StopScrubbingAudio()
    {
        if (!isScrubbing) return;

        StopFMODScrubbingAudio();
        StopUnityScrubbingAudio();

        isScrubbing = false;
    }

    private void StopFMODScrubbingAudio()
    {
        if (isInstanceValid)
        {
            currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, 0f, Time.deltaTime * 15f);
            scrubbingInstance.setParameterByName("Tool_Velocity", 0f);
            scrubbingInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }
    }

    private void StopUnityScrubbingAudio()
    {
        if (unityAudioSource != null && unityAudioSource.isPlaying && unityAudioSource.clip == scrubbingClip)
        {
            unityAudioSource.Stop();
        }
    }

    private void OnDestroy()
    {
        if (isInstanceValid)
        {
            scrubbingInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            scrubbingInstance.release();
        }
        StopUnityScrubbingAudio();
    }
}
