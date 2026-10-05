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
    [SerializeField] private float maxScreenDelta = 1200f; // Screen pixels per sec mapping to 10.0 in FMOD
    [SerializeField] private float stopInactivityTimeout = 0.12f;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    private SurfaceCleaning surfaceCleaning;
    private CleanableSurface cleanableSurface; // Optional: if object also has material identity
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
        if (!useFMOD || !isInstanceValid || surfaceCleaning == null) return;

        Vector2 currentMousePos = Input.mousePosition;

        // Check if Sponge (Tool 1) is active and item is not yet fully clean
        bool isToolActive = (surfaceCleaning.toolManager != null && surfaceCleaning.toolManager.activeToolID == 1);
        bool isHoldingClick = Input.GetMouseButton(0);

        if (isToolActive && isHoldingClick && !surfaceCleaning.isClean)
        {
            // Verify mouse is hovering/hitting this object
            Ray ray = Camera.main.ScreenPointToRay(currentMousePos);
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.gameObject == gameObject)
            {
                // Calculate continuous drag velocity
                float pixelDelta = (currentMousePos - previousMousePos).magnitude;
                float instantSpeed = pixelDelta / Mathf.Max(Time.deltaTime, 0.0001f);
                float targetVelocity = Mathf.Clamp01(instantSpeed / maxScreenDelta) * 10f;

                currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, targetVelocity, Time.deltaTime * velocitySmoothing);

                if (instantSpeed > 30f)
                {
                    lastWipeTime = Time.time;
                    StartScrubbingAudio();
                }

                // Push real-time parameters to FMOD DSP
                // Dirt Level: 1.0 (filthy) down to 0.0 (spotless)
                float dirtLevel = Mathf.Clamp01(1.0f - surfaceCleaning.cleanProgress);
                int materialID = cleanableSurface != null ? cleanableSurface.MaterialID : 0; // Default 0 (Metal)

                scrubbingInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                scrubbingInstance.setParameterByName("Tool_Velocity", currentVelocityNormalized);
                scrubbingInstance.setParameterByName("Rust_Level", dirtLevel);
                scrubbingInstance.setParameterByName("Material_ID", materialID);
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

        // Auto-fade if player holds click down but stops moving the cursor
        if (isScrubbing && (Time.time - lastWipeTime > stopInactivityTimeout))
        {
            StopScrubbingAudio();
        }

        // Check for 100% completion chime (Section 3.3.4 PowerWash "Ding")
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

        scrubbingInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (state != PLAYBACK_STATE.PLAYING)
        {
            scrubbingInstance.start();
        }
        isScrubbing = true;
    }

    private void StopScrubbingAudio()
    {
        if (!isScrubbing) return;

        currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, 0f, Time.deltaTime * 15f);
        scrubbingInstance.setParameterByName("Tool_Velocity", 0f);
        scrubbingInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        isScrubbing = false;
    }

    private void PlayCompletionChime()
    {
        if (completionChimeEvent.IsNull) return;
        RuntimeManager.PlayOneShot(completionChimeEvent, transform.position);
    }

    private void OnDestroy()
    {
        if (isInstanceValid)
        {
            scrubbingInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            scrubbingInstance.release();
        }
    }
}