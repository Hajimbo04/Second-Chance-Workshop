using UnityEngine;
using UnityEngine.InputSystem;

public class SimpleSnapMechanic : MonoBehaviour
{
    [Header("Snapping Targets")]
    public Transform snapTargetLocation; // Assign 'Snap_Target_Location' here
    public float snapThresholdDistance = 1.5f;

    [Header("Audio Reference")]
    public ContextAudioManager audioManager; // Assign your 'AudioManager' object here

    private Camera mainCamera;
    private bool isDragging = false;
    private bool isSnapped = false;
    private Vector3 screenPoint;
    private Vector3 offset;

    private Rigidbody rb;

    void Start()
    {
        mainCamera = Camera.main;
        rb = GetComponent<Rigidbody>();

        if (audioManager == null)
        {
            audioManager = Object.FindAnyObjectByType<ContextAudioManager>();
        }
    }

    void Update()
    {
        if (Mouse.current == null || isSnapped) return;

        // Start Dragging when clicking on this object
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.transform == transform)
                {
                    isDragging = true;
                    screenPoint = mainCamera.WorldToScreenPoint(transform.position);
                    offset = transform.position - GetMouseWorldPos();
                }
            }
        }

        // Handle active movement
        if (isDragging && Mouse.current.leftButton.isPressed)
        {
            transform.position = GetMouseWorldPos() + offset;
        }

        // Release Drag and check context alignment (Snap validation)
        if (Mouse.current.leftButton.wasReleasedThisFrame && isDragging)
        {
            isDragging = false;
            CheckForSnapAlignment();
        }
    }

    private Vector3 GetMouseWorldPos()
    {
        Vector3 mousePoint = Mouse.current.position.ReadValue();
        mousePoint.z = screenPoint.z; // Distance of the object from camera
        return mainCamera.ScreenPointToRay(mousePoint).GetPoint(screenPoint.z);
    }

    private void CheckForSnapAlignment()
    {
        if (snapTargetLocation == null) return;

        float distance = Vector3.Distance(transform.position, snapTargetLocation.position);

        // Scenario 1: Close enough to snap -> Success!
        if (distance <= snapThresholdDistance)
        {
            isSnapped = true;

            if (rb != null)
            {
                // 1. CLEAR VELOCITY FIRST (While it's still a normal Rigidbody)
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;

                // 2. NOW TURN ON KINEMATIC (Locks it out of the physics engine)
                rb.isKinematic = true;
            }

            // 3. Lock it perfectly into place
            transform.position = snapTargetLocation.position;
            transform.rotation = snapTargetLocation.rotation;

            // 4. Parent it to the base
            transform.SetParent(snapTargetLocation);

            // Trigger context audio
            if (audioManager != null)
            {
                audioManager.HandleInteraction(true, true);
            }
        }
    }
}