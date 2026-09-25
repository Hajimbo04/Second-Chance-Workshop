using UnityEngine;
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
        // get the data component to send to the Eco-Ledger
        BrokenPartData data = part.GetComponent<BrokenPartData>();
        
        string pName = data != null ? data.partName : "Unknown Part";
        float pWeight = data != null ? data.weightKg : 0.0f;
        string pMat = data != null ? data.materialType : "Unknown";

        // Broadcast to the upcoming Eco-Ledger system
        OnBrokenPartExtracted?.Invoke(pName, pWeight, pMat);
        Debug.Log($"Extracted: {pName}. Sent {pWeight}kg of {pMat} to Waste Tracker.");

        // Remove the part from the object
        part.SetActive(false);
        
        if (ghostSocket != null)
        {
            ghostSocket.SetActive(true);
        }
        
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.Reassembly);
            Debug.Log("Broken part removed! Phase updated to Reassembly. Parts Bin UI should now open.");
        }
    }
}