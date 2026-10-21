using UnityEngine;
using UnityEngine.InputSystem; // Required for the new system configuration
using TMPro; // Required for updating your TextMeshPro UI overlay elements

public class FirstPersonInteractor : MonoBehaviour
{
    [Header("Raycast Configurations")]
    [SerializeField] private float reachDistance = 3.5f;
    [SerializeField] private LayerMask interactableLayers;

    [Header("Raycast Debug")]
    [SerializeField] private bool showRaycastDebug = true;
    [SerializeField] private float debugRayDuration = 2f;

    [Header("Holding Mechanics")]
    [Tooltip("Create an empty child GameObject under your camera to act as where the item floats while carried.")]
    [SerializeField] private Transform itemHoldPosition;

    [Header("UI Tooltips")]
    [Tooltip("Drag your Canvas overlay TextMeshPro text element here to track structural lookups.")]
    [SerializeField] private TextMeshProUGUI previewTextUI;

    [Header("Input Setup")]
    public InputAction interactAction;
    public InputAction inspectAction;

    // Tracks the single device currently being carried by the player
    private DonorDevice currentlyHeldDevice = null;

    private void OnEnable()
    {   
        interactAction.Enable();
        inspectAction.Enable();
    }

    private void OnDisable()
    {
        interactAction.Disable();
        inspectAction.Disable();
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

        if (interactAction.triggered)
        {
            DebugInteractionRay(centerRay);
        }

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
                    // Always grab the root script of the item, no matter which child part you look at
                    DonorDevice targetDevice = hit.collider.GetComponentInParent<DonorDevice>();

                    if (targetDevice != null)
                    {
                        // --- THE X-RAY CHECK ---
                        bool isOnTable = false;
                        Transform currentParent = targetDevice.transform.parent;

                        if (currentParent == null)
                        {
                            Debug.Log($"[Click Test] FAILED: {targetDevice.gameObject.name} has no parent at all!");
                        }
                        else
                        {
                            Debug.Log($"[Click Test] Immediate parent is: '{currentParent.name}' with Tag: '{currentParent.tag}'");

                            // Look all the way up the tree to see if ANY parent is the anchor
                            while (currentParent != null)
                            {
                                if (currentParent.CompareTag("TableAnchor"))
                                {
                                    isOnTable = true;
                                    break;
                                }
                                currentParent = currentParent.parent; // Move up one level
                            }
                        }

                        Debug.Log($"[Click Test] Final Result -> Is on table? {isOnTable}");

                        // --- THE RESTORED LOGIC BLOCK ---
                        if (isOnTable)
                        {
                            // THE ITEM IS ON THE WORKBENCH
                            // Left Click -> Switch Camera and enter Repair Mode
                            if (inspectAction.triggered)
                            {
                                Debug.Log("[Click Test] Left Click detected! Attempting to switch cameras...");
                                GameLoopManager.Instance.EnterWorkbenchState();
                                return;
                            }

                            // Press 'E' -> Pick it back up off the table
                            if (interactAction.triggered)
                            {
                                Collider anchorCol = currentParent.GetComponent<Collider>();
                                if (anchorCol != null) anchorCol.enabled = true;

                                PickUpItem(targetDevice);
                                return;
                            }
                        }
                        else
                        {
                            // THE ITEM IS IN THE LOCKER OR ON THE GROUND
                            // You can ONLY press 'E' to pick it up. Left Click is strictly ignored here.
                            if (interactAction.triggered)
                            {
                                PickUpItem(targetDevice);
                                return;
                            }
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
        currentlyHeldDevice.transform.position = anchorTransform.position;
        currentlyHeldDevice.transform.rotation = anchorTransform.rotation;
        currentlyHeldDevice.transform.SetParent(anchorTransform);

        // --- NEW: Turn off the invisible shield so we can click the console! ---
        Collider anchorCol = anchorTransform.GetComponent<Collider>();
        if (anchorCol != null) anchorCol.enabled = false;

        Collider[] deviceColliders = currentlyHeldDevice.GetComponentsInChildren<Collider>();
        foreach (Collider col in deviceColliders) col.enabled = true;

        // Force ALL child parts to update their home coordinates (including hidden ones)
        // Note the 'true' inside GetComponentsInChildren. This is crucial!
        InspectableItem[] itemScripts = currentlyHeldDevice.GetComponentsInChildren<InspectableItem>(true);
        foreach (InspectableItem item in itemScripts)
        {
            item.UpdateHomeTransform();
        }

        currentlyHeldDevice = null;
    }
    private void DebugInteractionRay(Ray ray)
    {
        if (!showRaycastDebug)
            return;

        RaycastHit debugHit;

        if (Physics.Raycast(ray, out debugHit, reachDistance, interactableLayers))
        {
            // Green = ray successfully hit something
            Debug.DrawLine(
                ray.origin,
                debugHit.point,
                Color.green,
                debugRayDuration
            );

            Debug.Log(
                $"[E Raycast Debug]\n" +
                $"Hit Object: {debugHit.collider.gameObject.name}\n" +
                $"Collider: {debugHit.collider.name}\n" +
                $"Distance: {debugHit.distance:F2}\n" +
                $"Hit Point: {debugHit.point}\n" +
                $"Layer: {LayerMask.LayerToName(debugHit.collider.gameObject.layer)}\n" +
                $"Tag: {debugHit.collider.tag}"
            );
        }
        else
        {
            // Red = E was pressed but nothing was hit
            Debug.DrawRay(
                ray.origin,
                ray.direction * reachDistance,
                Color.red,
                debugRayDuration
            );

            Debug.Log(
                $"[E Raycast Debug] E pressed, but raycast hit nothing. " +
                $"Reach Distance: {reachDistance}"
            );
        }
    }
}