using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class PartExtractionController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    public ItemPickupController pickupController;

    [Header("Settings")]
    public string brokenPartTag = "BrokenPart";

    [Tooltip("The transparent 'Ghost' placeholder to show after extraction.")]
    public GameObject ghostSocket;

    // Eco-Ledger Event Broadcaster
    // Sends: (Part Name, Weight, Material) to the Waste Tracker UI
    public event Action<string, float, string> OnBrokenPartExtracted;

    void Start()
    {
        if (stateManager == null)
        {
            stateManager = GetComponent<ItemStateManager>();
        }
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }
        if (pickupController == null)
        {
            pickupController = GetComponent<ItemPickupController>();
        }
    }

    void Update()
    {
        // Guard Check 1: must be holding the item
        if (pickupController == null || !pickupController.isPickedUp) return;

        // Guard Check 2: MUST be in the InternalRepair phase (all bolts removed)
        if (stateManager == null || stateManager.currentState != ItemState.InternalRepair) return;

        // Guard Check 3: Ignore clicks on 2D UI buttons
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (Input.GetMouseButtonDown(0))
        {
            HandleExtractionRaycast();
        }
    }

    private void HandleExtractionRaycast()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.CompareTag(brokenPartTag))
            {
                ExtractPart(hit.collider.gameObject);
            }
        }
    }

    private void ExtractPart(GameObject part)
    {
        BrokenPartData data = part.GetComponent<BrokenPartData>();

        string pName = data != null ? data.partName : "Unknown Part";
        float pWeight = data != null ? data.weightKg : 0.0f;
        string pMat = data != null ? data.materialType : "Unknown";

        OnBrokenPartExtracted?.Invoke(pName, pWeight, pMat);
        Debug.Log($"Extracted: {pName}. Sent {pWeight}kg of {pMat} to Waste Tracker.");

        // 1. Hide the broken part
        part.SetActive(false);

        // 2. Show the green GhostSocket so the player can install the replacement part
        if (ghostSocket != null)
        {
            ghostSocket.SetActive(true);
        }

        // BUG FIX: Stay in ItemState.InternalRepair instead of jumping to ItemState.Reassembly!
        // Jumping to Reassembly here caused DisassemblyController to prematurely pop the bolts and back panel back on!
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.InternalRepair);
            Debug.Log("Broken part removed! Press [3] to open the Parts Bin UI, select a replacement part, and click the green GhostSocket.");
        }
    }
}