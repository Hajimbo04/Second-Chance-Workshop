using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class SimpleSnapMechanic : MonoBehaviour
{
    [Header("Snapping Targets")]
    public Transform snapTargetLocation;
    public float snapThresholdDistance = 1.5f;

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
        if (Mouse.current == null || isSnapped)
            return;

        // ================================
        // START DRAGGING
        // ================================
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

        // ================================
        // DRAGGING
        // ================================
        if (isDragging && Mouse.current.leftButton.isPressed)
        {
            transform.position =
                GetMouseWorldPos() + offset;
        }

        // ================================
        // RELEASE
        // ================================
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
        if (snapTargetLocation == null)
        {
            Debug.LogError(
                $"[SNAP ERROR] {gameObject.name} has no Snap Target Location!"
            );

            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            snapTargetLocation.position
        );

        if (distance > snapThresholdDistance)
            return;

    }
}