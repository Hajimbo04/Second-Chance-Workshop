using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(ItemPickupController))]
public class ItemPickupAudioBridge : MonoBehaviour
{
    [Header("FMOD One-Shot References")]
    [Tooltip("Triggered when lifting the item off the table for inspection.")]
    [SerializeField] private EventReference itemPickupEvent;

    [Tooltip("Triggered when the item impacts and rests back down on the workbench.")]
    [SerializeField] private EventReference itemPutDownEvent;

    [Header("FMOD Continuous Drag Loop")]
    [Tooltip("Continuous looping friction event while dragging the item across the desk.")]
    [SerializeField] private EventReference tableSlideEvent;

    [Header("Friction Telemetry Settings")]
    [SerializeField] private float maxSlideSpeed = 5.0f; // Maps to 1.0 in FMOD parameter
    [SerializeField] private float slideFadeThreshold = 0.05f;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    private ItemPickupController pickupController;
    private EventInstance slideInstance;
    private bool isSlideInstanceValid = false;
    private bool isSliding = false;

    private bool wasPickedUpLastFrame = false;
    private Vector3 previousPosition;

    private void Awake()
    {
        pickupController = GetComponent<ItemPickupController>();
    }

    private void Start()
    {
        previousPosition = transform.position;

        if (!tableSlideEvent.IsNull)
        {
            slideInstance = RuntimeManager.CreateInstance(tableSlideEvent);
            isSlideInstanceValid = true;
        }
    }

    private void Update()
    {
        if (!useFMOD || pickupController == null) return;

        HandlePickupPutDownAudio();
        HandleTableSlideAudio();

        previousPosition = transform.position;
    }

    private void HandlePickupPutDownAudio()
    {
        bool currentlyPickedUp = pickupController.isPickedUp;

        // Transition 1: Lift from desk
        if (currentlyPickedUp && !wasPickedUpLastFrame)
        {
            if (!itemPickupEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(itemPickupEvent, transform.position);
            }
            StopSlideLoop();
        }
        // Transition 2: Dropped back onto desk
        else if (!currentlyPickedUp && wasPickedUpLastFrame)
        {
            if (!itemPutDownEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(itemPutDownEvent, transform.position);
            }
        }

        wasPickedUpLastFrame = currentlyPickedUp;
    }

    private void HandleTableSlideAudio()
    {
        if (!isSlideInstanceValid) return;

        // Only slide when actively in table-drag mode and not picked up
        if (pickupController.isDraggingOnTable && !pickupController.isPickedUp)
        {
            float speed = (transform.position - previousPosition).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            float normalizedSpeed = Mathf.Clamp01(speed / maxSlideSpeed);

            if (normalizedSpeed > slideFadeThreshold)
            {
                StartSlideLoop();
                slideInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                slideInstance.setParameterByName("Slide_Speed", normalizedSpeed);
            }
            else
            {
                StopSlideLoop();
            }
        }
        else
        {
            StopSlideLoop();
        }
    }

    private void StartSlideLoop()
    {
        if (isSliding) return;

        slideInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (state != PLAYBACK_STATE.PLAYING)
        {
            slideInstance.start();
        }
        isSliding = true;
    }

    private void StopSlideLoop()
    {
        if (!isSliding) return;

        slideInstance.setParameterByName("Slide_Speed", 0f);
        slideInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        isSliding = false;
    }

    private void OnDestroy()
    {
        if (isSlideInstanceValid)
        {
            slideInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            slideInstance.release();
        }
    }
}