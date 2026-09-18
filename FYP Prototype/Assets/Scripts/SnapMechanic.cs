using UnityEngine;
using UnityEngine.InputSystem;
using System; // Required for Events

public class SimpleSnapMechanic : MonoBehaviour
{
    [Header("Snapping Targets")]
    public Transform snapTargetLocation;
    public float snapThresholdDistance = 1.5f;

    // --- EVENT BROADCASTER ---
    public event Action OnSnapEvent;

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
    }

    void Update()
    {
        // Don't do anything if there is no mouse
        // or this component has already been snapped.
        if (Mouse.current == null || isSnapped)
            return;

        // -------------------------------------------------
        // START DRAGGING
        // -------------------------------------------------
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(
                Mouse.current.position.ReadValue()
            );

            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.transform == transform)
                {
                    isDragging = true;

                    screenPoint =
                        mainCamera.WorldToScreenPoint(transform.position);

                    offset =
                        transform.position - GetMouseWorldPos();
                }
            }
        }

        // -------------------------------------------------
        // HANDLE ACTIVE MOVEMENT
        // -------------------------------------------------
        if (isDragging && Mouse.current.leftButton.isPressed)
        {
            transform.position =
                GetMouseWorldPos() + offset;
        }

        // -------------------------------------------------
        // RELEASE DRAG
        // -------------------------------------------------
        if (Mouse.current.leftButton.wasReleasedThisFrame && isDragging)
        {
            isDragging = false;

            CheckForSnapAlignment();
        }
    }

    private Vector3 GetMouseWorldPos()
    {
        Vector3 mousePoint =
            Mouse.current.position.ReadValue();

        mousePoint.z = screenPoint.z;

        return mainCamera
            .ScreenPointToRay(mousePoint)
            .GetPoint(screenPoint.z);
    }

    private void CheckForSnapAlignment()
    {
        // Safety check
        if (snapTargetLocation == null)
        {
            Debug.LogWarning(
                $"[Snap] {gameObject.name} has no Snap Target assigned."
            );

            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            snapTargetLocation.position
        );

        // Too far away from the snap point
        if (distance > snapThresholdDistance)
            return;

        // =================================================
        // SLOT OCCUPANCY CHECK
        // =================================================
        // If something is already parented to the snap
        // target, consider this slot occupied.
        if (snapTargetLocation.childCount > 0)
        {
            Debug.Log(
                $"[Snap Blocked] {gameObject.name} cannot snap to " +
                $"{snapTargetLocation.name} because the slot is already occupied."
            );

            return;
        }

        // =================================================
        // SNAP COMPONENT
        // =================================================
        isSnapped = true;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Move component exactly onto the target
        transform.position =
            snapTargetLocation.position;

        transform.rotation =
            snapTargetLocation.rotation;

        // Parent it to the target.
        // This also makes childCount become 1,
        // which prevents another component from snapping.
        transform.SetParent(snapTargetLocation);

        Debug.Log(
            $"[Snap Success] {gameObject.name} attached to " +
            $"{snapTargetLocation.name}."
        );

        // Tell other systems that a snap happened
        OnSnapEvent?.Invoke();
    }
}