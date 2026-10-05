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

        // Guard 2: Allow installing the replacement part while in InternalRepair (or Reassembly if PartExtractionController set it before bolt reassembly starts)
        if (stateManager == null) return;
        bool isValidInstallPhase = stateManager.currentState == ItemState.InternalRepair ||
                                   stateManager.currentState == ItemState.Reassembly;
        if (!isValidInstallPhase) return;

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

        // 3. Reset the Parts Bin selection and close the '3' UI panel
        partsBin.CloseAndReset();

        // 4. Re-enable the bolts and back panel immediately after installing the new part into the GhostSocket!
        DisassemblyController disassembly = GetComponent<DisassemblyController>();
        if (disassembly != null)
        {
            disassembly.BeginBoltReassembly();
        }

        // 5. Advance the item's state machine to SurfacePrep (Cleaning) or Reassembly
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.SurfacePrep);
            Debug.Log("Part Installed! Bolts and cover are ready to be screwed back in, and you can press '1' to Clean!");
        }
    }
}