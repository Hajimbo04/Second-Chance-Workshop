using UnityEngine;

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
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (cleanPartObject != null) cleanPartObject.SetActive(false);
    }

    void Update()
    {
        // Guard 1: Must be holding the item
        if (pickupController == null || !pickupController.isPickedUp) return;
        // Guard 2: Must be in the Reassembly phase (where the Parts Bin UI is open)
        if (stateManager == null || stateManager.currentState != ItemState.Reassembly) return;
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
        if (partsBin == null || !partsBin.isPartSelected)
        {
            Debug.LogWarning("Cannot install: No part selected from the Parts Bin!");
            return;
        }

        if (partsBin.selectedPartName == requiredPartID)
        {
            Debug.Log($"Successfully installed {requiredPartID}!");
            clickedGhostSocket.SetActive(false);
            if (cleanPartObject != null)
            {
                cleanPartObject.SetActive(true);
            }
            partsBin.ClearSelection();
            if (stateManager != null)
            {
                stateManager.ChangeState(ItemState.SurfacePrep);
                Debug.Log("Part Installed! Phase updated to SurfacePrep. You can now press '1' to Clean.");
            }
        }
        else
        {
            Debug.LogWarning($"Wrong part selected! This socket requires: {requiredPartID}");
        }
    }
}