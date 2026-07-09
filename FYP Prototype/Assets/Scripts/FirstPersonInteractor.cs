using UnityEngine;
using UnityEngine.InputSystem; // Required for the new system configuration
using TMPro; // Required for updating your TextMeshPro UI overlay elements

public class FirstPersonInteractor : MonoBehaviour
{
    [Header("Raycast Configurations")]
    [SerializeField] private float reachDistance = 3.5f;
    [SerializeField] private LayerMask interactableLayers;

    [Header("Holding Mechanics")]
    [Tooltip("Create an empty child GameObject under your camera to act as where the item floats while carried.")]
    [SerializeField] private Transform itemHoldPosition;

    [Header("UI Tooltips")]
    [Tooltip("Drag your Canvas overlay TextMeshPro text element here to track structural lookups.")]
    [SerializeField] private TextMeshProUGUI previewTextUI;

    [Header("Input Setup")]
    public InputAction interactAction;

    // Tracks the single device currently being carried by the player
    private DonorDevice currentlyHeldDevice = null;

    private void OnEnable()
    {
        interactAction.Enable();
    }

    private void OnDisable()
    {
        interactAction.Disable();
    }

    void Update()
    {
        HandleInteractionLoop();
    }

    /// <summary>
    /// Evaluates player crosshair targets every frame and routes input commands.
    /// </summary>
    private void HandleInteractionLoop()
    {
        // Shoot a ray out from the exact center of the viewport screen
        Ray centerRay = new Ray(transform.position, transform.forward);
        RaycastHit hit;

        // DEFAULT STATE: Instantly clear out text strings every single frame. 
        // If our raycast doesn't hit an unlooted locker, the screen stays clean.
        if (previewTextUI != null)
        {
            previewTextUI.text = "";
        }

        // =========================================================================
        // STATE A: Player is currently carrying an item -> Look for a place to put it
        // =========================================================================
        if (currentlyHeldDevice != null)
        {
            // Lock the item's transform dynamically to the player's carry anchor position
            if (itemHoldPosition != null)
            {
                currentlyHeldDevice.transform.position = itemHoldPosition.position;
                currentlyHeldDevice.transform.rotation = itemHoldPosition.rotation;
            }

            // Raycast ahead to search for placement points while holding an object
            if (Physics.Raycast(centerRay, out hit, reachDistance, interactableLayers))
            {
                // Look for your designated inspection table transform anchor object
                if (hit.collider.name == "Placement_Anchor" || hit.collider.CompareTag("TableAnchor"))
                {
                    if (interactAction.triggered)
                    {
                        PlaceItemOnTable(hit.collider.transform);
                    }
                }
            }
        }
        // =========================================================================
        // STATE B: Player's hands are empty -> Look for tagged interactables
        // =========================================================================
        else
        {
            if (Physics.Raycast(centerRay, out hit, reachDistance, interactableLayers))
            {
                // SAFETY GATING: If we hit something already looted, drop out early 
                // so the raycast can find smaller item colliders directly behind/inside it.
                if (hit.collider.CompareTag("Looted_Container"))
                {
                    return;
                }

                // 1. Check if targeting a fresh, unopened locker structure
                if (hit.collider.CompareTag("Locker"))
                {
                    StorageLocker targetedLocker = hit.collider.GetComponentInParent<StorageLocker>();
                    if (targetedLocker != null)
                    {
                        // UPDATE UI: Grab live dynamically-weighted tracking text and push to screen
                        if (previewTextUI != null)
                        {
                            previewTextUI.text = targetedLocker.GetLiveRarityPreview();
                        }

                        if (interactAction.triggered)
                        {
                            targetedLocker.OpenLocker();
                            
                            // Clear immediately upon extraction so UI drops visual elements cleanly
                            if (previewTextUI != null) previewTextUI.text = "";
                            return; 
                        }
                    }
                }

                // 2. Check if targeting a spawned physical item frame tagged for grabbing
                if (hit.collider.CompareTag("Grabbable"))
                {
                    DonorDevice targetDevice = hit.collider.GetComponentInParent<DonorDevice>();
                    if (targetDevice != null)
                    {
                        if (interactAction.triggered)
                        {
                            PickUpItem(targetDevice);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Attaches the item frame to the player view space and strips physical scene dynamics.
    /// </summary>
    private void PickUpItem(DonorDevice device)
    {
        currentlyHeldDevice = device;

        // Find and disable ALL colliders on this item, including hidden child colliders
        Collider[] deviceColliders = device.GetComponentsInChildren<Collider>();
        foreach (Collider col in deviceColliders)
        {
            col.enabled = false;
        }

        // Disable physics forces so the asset doesn't fly away while moving
        if (device.TryGetComponent<Rigidbody>(out Rigidbody rb))
        {
            rb.isKinematic = true;
        }

        Debug.Log($"[Interactor] Safely picked up: {device.deviceName}. Disabled {deviceColliders.Length} colliders to prevent physics glitching.");
    }

    /// <summary>
    /// Snaps the item transform flat onto the workbench target anchor coordinate system.
    /// </summary>
    private void PlaceItemOnTable(Transform anchorTransform)
    {
        // Align exact spatial coordinates to the table structure surface node
        currentlyHeldDevice.transform.position = anchorTransform.position;
        currentlyHeldDevice.transform.rotation = anchorTransform.rotation;
        currentlyHeldDevice.transform.SetParent(anchorTransform);

        // Reactivate ALL colliders on the object layout so you can raycast individual components on the table
        Collider[] deviceColliders = currentlyHeldDevice.GetComponentsInChildren<Collider>();
        foreach (Collider col in deviceColliders)
        {
            col.enabled = true;
        }

        Debug.Log($"[Interactor] Safely deployed {currentlyHeldDevice.deviceName} to workspace table node.");

        // Reset local hold pointer slot
        currentlyHeldDevice = null;
    }
}