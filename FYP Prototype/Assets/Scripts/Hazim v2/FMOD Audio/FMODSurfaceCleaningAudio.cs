using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(SurfaceCleaning))]
public class SurfaceCleaningAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("Select your continuous Tool_Scrubbing event.")]
    [SerializeField] private EventReference scrubbingEvent;

    [Tooltip("One-shot played when the surface reaches 100% clean (Task 3.3.4 chime).")]
    [SerializeField] private EventReference completionChimeEvent;

    [Header("Telemetry Settings")]
    [SerializeField] private float velocitySmoothing = 10f;
    [SerializeField] private float maxScreenDelta = 1200f;
    [SerializeField] private float stopInactivityTimeout = 0.12f;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for scrubbing loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping scrubbing clip for Unity Native Audio.")]
    [SerializeField] private AudioClip scrubbingClip;
    [Tooltip("One-shot played when cleaning reaches 100%.")]
    [SerializeField] private AudioClip completionChimeClip;

    [Header("Granular DSP Customization")]
    [SerializeField] private AudioClip customGranularClip;
    [Tooltip("Dedicated audio clip sliced by GranularSynthDSP in Version B. Falls back to the Unity Native clip if left empty.")]
    [SerializeField] private AudioClip granularSourceClip;
    [SerializeField] private Vector2 grainDensityRange = new Vector2(20f, 85f);
    [SerializeField] private Vector2 grainDurationMsRange = new Vector2(40f, 85f);
    [SerializeField] private Vector2 playbackRateRange = new Vector2(0.85f, 1.15f);
    [Range(0f, 1f)] [SerializeField] private float granularGainMultiplier = 0.75f;

    [SerializeField] private GranularSynthDSP granularDSP;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private SurfaceCleaning surfaceCleaning;
    private CleanableSurface cleanableSurface;
    private EventInstance scrubbingInstance;
    private bool isInstanceValid = false;
    private bool isScrubbing = false;

    private Vector2 previousMousePos;
    private float currentVelocityNormalized = 0f;
    private float lastWipeTime = 0f;
    private bool hasPlayedCompletionSound = false;

    private void Awake()
    {
        surfaceCleaning = GetComponent<SurfaceCleaning>();
        cleanableSurface = GetComponent<CleanableSurface>();

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
            unityAudioSource.spatialBlend = 1f;
            unityAudioSource.minDistance = 0.5f;
            unityAudioSource.maxDistance = 15f;
        }

        AudioClip granClip = granularSourceClip != null ? granularSourceClip : (customGranularClip != null ? customGranularClip : scrubbingClip);
        var existingDsps = GetComponents<GranularSynthDSP>();
        foreach (var d in existingDsps) { if (d.SourceClip == granClip && granClip != null) { granularDSP = d; break; } }
        if (granularDSP == null) {
            granularDSP = gameObject.AddComponent<GranularSynthDSP>();
            if (granClip != null) granularDSP.SourceClip = granClip;
        }
    }

    private void Start()
    {
        if (!scrubbingEvent.IsNull)
        {
            scrubbingInstance = RuntimeManager.CreateInstance(scrubbingEvent);
            isInstanceValid = true;
        }

        previousMousePos = Input.mousePosition;
    }

    private void Update()
    {
        if (surfaceCleaning == null) return;

        if (surfaceCleaning.toolManager == null || surfaceCleaning.toolManager.itemController == null ||
            surfaceCleaning.toolManager.itemController.gameObject != gameObject)
        {
            if (granularDSP != null) granularDSP.IsActive = false;
            return;
        }

        Vector2 currentMousePos = Input.mousePosition;

        bool isToolActive = (surfaceCleaning.toolManager != null && surfaceCleaning.toolManager.activeToolID == 1);
        bool isHoldingClick = Input.GetMouseButton(0);

        if (isToolActive && isHoldingClick && !surfaceCleaning.isClean)
        {
            Ray ray = Camera.main.ScreenPointToRay(currentMousePos);
            if (Physics.Raycast(ray, out RaycastHit hit) && (hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform)))
            {
                float pixelDelta = (currentMousePos - previousMousePos).magnitude;
                float instantSpeed = pixelDelta / Mathf.Max(Time.deltaTime, 0.0001f);
                float targetVelocity = Mathf.Clamp01(instantSpeed / maxScreenDelta) * 10f;

                currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, targetVelocity, Time.deltaTime * velocitySmoothing);

                if (instantSpeed > 30f)
                {
                    lastWipeTime = Time.time;
                    StartScrubbingAudio();
                }

                if (IsFMODActive)
                {
                    StopUnityScrubbingAudio();
                    if (isInstanceValid)
                    {
                        float dirtLevel = Mathf.Clamp01(1.0f - surfaceCleaning.cleanProgress);
                        int materialID = surfaceCleaning.MaterialID;

                        scrubbingInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                        scrubbingInstance.setParameterByName("Tool_Velocity", currentVelocityNormalized);
                        scrubbingInstance.setParameterByName("Rust_Level", dirtLevel);
                        scrubbingInstance.setParameterByName("Material_ID", materialID);
                    }

                    if (granularDSP != null)
                    {
                        bool isMoving = instantSpeed > 30f;
                        granularDSP.IsActive = isMoving;
                        if (isMoving)
                        {
                            float dirtLevel = Mathf.Clamp01(1.0f - surfaceCleaning.cleanProgress);
                        int materialID = surfaceCleaning.MaterialID;
                            float sfxVol = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;

                            granularDSP.SetParams(
                                density: Mathf.Lerp(grainDensityRange.x, grainDensityRange.y, currentVelocityNormalized / 10f),
                                durMs: Mathf.Lerp(grainDurationMsRange.y, grainDurationMsRange.x, dirtLevel),
                                rate: Mathf.Lerp(playbackRateRange.x, playbackRateRange.y, currentVelocityNormalized / 10f),
                                cutoff: Mathf.Lerp(8000f, 1500f, dirtLevel),
                                gain: Mathf.Max(0.35f, Mathf.Clamp01(currentVelocityNormalized / 8f)) * sfxVol * granularGainMultiplier,
                                matID: materialID
                            );
                        }
                    }
                }
                else
                {
                    StopFMODScrubbingAudio();
                    UpdateUnityScrubbingTelemetry(currentVelocityNormalized);
                    if (granularDSP != null) granularDSP.IsActive = false;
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

        if (surfaceCleaning.isClean && !hasPlayedCompletionSound)
        {
            hasPlayedCompletionSound = true;
            PlayCompletionChime();
        }
        else if (!surfaceCleaning.isClean)
        {
            hasPlayedCompletionSound = false;
        }

        previousMousePos = currentMousePos;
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
        unityAudioSource.volume = sfxVol;
        unityAudioSource.pitch = 1f;
    }

    private void StopScrubbingAudio()
    {
        if (!isScrubbing) return;

        StopFMODScrubbingAudio();
        StopUnityScrubbingAudio();
        if (granularDSP != null) granularDSP.IsActive = false;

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
            unityAudioSource.volume = 1f;
        }
    }

    private void PlayCompletionChime()
    {
        if (IsFMODActive)
        {
            if (!completionChimeEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(completionChimeEvent, transform.position);
            }
        }
        else
        {
            if (completionChimeClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                AudioSource.PlayClipAtPoint(completionChimeClip, transform.position, volume);
            }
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
        if (granularDSP != null) granularDSP.IsActive = false;
    }
}








