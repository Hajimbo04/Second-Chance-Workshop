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

        if (!scrubbingEvent.IsNull)
        {
            scrubbingInstance = RuntimeManager.CreateInstance(scrubbingEvent);
            isInstanceValid = true;
        }
    }

    void Update()
    {
        // 1. Safety Guard Checks First
        if (!useFMOD || !isInstanceValid || Mouse.current == null)
            return;

        Vector2 currentMousePos = Mouse.current.position.ReadValue();

        // 2. Check if player is holding Left Click and moving
        if (Mouse.current.leftButton.isPressed)
        {
            DetectCleaningTarget(currentMousePos);

            if (activeSurface != null && !activeSurface.IsFullyClean)
            {
                // Calculate real-time continuous mouse velocity
                float pixelDelta = (currentMousePos - previousMousePosition).magnitude;
                float instantSpeed = pixelDelta / Mathf.Max(Time.deltaTime, 0.0001f);
                float targetVelocity = Mathf.Clamp01(instantSpeed / maxScreenSpeed) * 10f; // Scale 0 to 10 for FMOD

                currentVelocityNormalized = Mathf.Lerp(currentVelocityNormalized, targetVelocity, Time.deltaTime * velocitySmoothing);

                if (instantSpeed > 50f)
                {
                    lastWipeTime = Time.time;
                    StartScrubbingAudio();
                }

                // Push continuous parameters safely to FMOD DSP
                scrubbingInstance.setParameterByName("Tool_Velocity", currentVelocityNormalized);
                scrubbingInstance.setParameterByName("Rust_Level", activeSurface.DirtPercentage);
                scrubbingInstance.setParameterByName("Material_ID", activeSurface.MaterialID);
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

        // Auto-fade if user holds the click down but stops moving the mouse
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

    private void OnDestroy()
    {
        if (isInstanceValid)
        {
            scrubbingInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            scrubbingInstance.release();
        }
    }
}