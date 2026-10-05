using UnityEngine;
using UnityEngine.EventSystems;

public class PartInstallationController : MonoBehaviour
{
    [Header("References")]
    public ItemPickupController pickupController;
    public ItemStateManager stateManager;
    public PartsBinUIController partsBin;

    [Header("Installation Settings")]
    public string ghostSocketTag = "GhostSocket";

    [Tooltip("The exact name of the UI Button required to install this part.")]
    public string requiredPartID = "NewCircuitBoard";

    [Tooltip("The clean part object already placed in the correct position on the model (disabled by default)")]
    public GameObject cleanPartObject;

    void Start()
    {
        if (pickupController == null) pickupController = GetComponent<ItemPickupController>();
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();

        if (cleanPartObject != null)
        {
            cleanPartObject.SetActive(false);
        }
    }

    void Update()
    {
        // Guard 1: Must be holding the item
        if (pickupController == null || !pickupController.isPickedUp) return;

        // Guard 2: Must be in the Reassembly phase (where the GhostSocket is active after broken part extraction)
        // (Note: In Phase 10.3, we can also support PartInstallation before final bolt reassembly)
        if (stateManager == null || stateManager.currentState != ItemState.Reassembly) return;

        // Guard 3: Ignore 3D socket clicks if the mouse pointer is currently clicking on a 2D UI button
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        // Listen for Left-Click
        if (Input.GetMouseButtonDown(0))
        {
            HandleInstallationRaycast();
        }
    }

    private void HandleInstallationRaycast()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.CompareTag(ghostSocketTag))
            {
                TryInstallPart(hit.collider.gameObject);
            }
        }
    }

    private void TryInstallPart(GameObject clickedGhostSocket)
    {
        // Auto-resolve partsBin if it was somehow still null on a dynamically spawned prefab
        if (partsBin == null)
        {
            partsBin = FindFirstObjectByType<PartsBinUIController>();
        }

        // PHASE 10.2 (Fixes Bug #6): Strictly enforce that a valid part was actively selected from the '3' Parts Bin UI!
        if (partsBin == null || !partsBin.HasValidPartSelected())
        {
            Debug.LogWarning("Cannot install: No replacement part selected! Press [3] to open the Parts Bin UI and click a part button first.");
            return;
        }

        // Guard against an empty requiredPartID in the Inspector accidentally matching an empty string
        string trimmedRequiredID = requiredPartID != null ? requiredPartID.Trim() : "";
        string trimmedSelectedID = partsBin.selectedPartName.Trim();

        if (!string.IsNullOrEmpty(trimmedRequiredID) && trimmedSelectedID != trimmedRequiredID)
        {
            Debug.LogWarning($"Wrong part selected ({trimmedSelectedID})! This socket requires: {trimmedRequiredID}");
            return;
        }

        Debug.Log($"Successfully installed {trimmedSelectedID}!");

        // 1. Hide the translucent GhostSocket
        clickedGhostSocket.SetActive(false);

        // 2. Enable the clean 3D replacement part mesh
        if (cleanPartObject != null)
        {
            cleanPartObject.SetActive(true);
        }

        // 3. Reset the Parts Bin selection and close the '3' UI panel so it cannot be reused without selecting again
        partsBin.CloseAndReset();

        // 4. Advance the item's state machine to SurfacePrep (Cleaning)
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.SurfacePrep);
            Debug.Log("Part Installed! Phase updated to SurfacePrep. You can now press '1' to Clean.");
        }
    }
}