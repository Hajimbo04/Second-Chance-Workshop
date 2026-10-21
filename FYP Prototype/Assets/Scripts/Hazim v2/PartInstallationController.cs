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
        if (pickupController == null || !pickupController.isPickedUp) return;
        if (stateManager == null) return;
        bool isValidInstallPhase = stateManager.currentState == ItemState.InternalRepair ||
                                   stateManager.currentState == ItemState.Reassembly;
        if (!isValidInstallPhase) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;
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
        partsBin.ConsumePart(trimmedSelectedID);
        clickedGhostSocket.SetActive(false);
        if (cleanPartObject != null)
        {
            cleanPartObject.SetActive(true);
        }
        else
        {
            Debug.LogWarning("[Part Installation] cleanPartObject is NOT ASSIGNED in the Inspector!");
        }
        partsBin.CloseAndReset();
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.SurfacePrep);
            Debug.Log("Part Installed! You can now press '1' to Clean the casing.");
        }
    }
}