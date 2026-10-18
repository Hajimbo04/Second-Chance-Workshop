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

        // --- NEW FIX: STRICT ORDER OF OPERATIONS ---
        // Guard Check 4: If the player has already selected a replacement part, 
        // block extraction. They must extract the broken part FIRST!
        PartsBinUIController pBin = FindFirstObjectByType<PartsBinUIController>();
        if (pBin != null && pBin.isPartSelected) 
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
        bool isCustomer = (pickupController != null && pickupController.isCustomerItem);
        ReplaceableComponent pcgComponent = part.GetComponent<ReplaceableComponent>();
        
        // --- PHASE 12.1: SCAVENGING FROM DONOR DEVICES ---
        if (!isCustomer)
        {
            if (pcgComponent != null && pcgComponent.currentState == ReplaceableComponent.ComponentState.Repaired)
            {
                // It's a working part! Add it to inventory!
                string partID = pcgComponent.componentName;
                PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
                if (partsBin != null) partsBin.AddPart(partID);
                
                Debug.Log($"[Scavenging] Harvested working {partID}! Added to Parts Bin inventory.");
            }
            else
            {
                Debug.Log("[Scavenging] Trashed broken/useless part. No inventory gained.");
            }
            
            part.SetActive(false);
            return; // STOP HERE! Donor devices do not get new parts installed, so we skip the Ghost Socket.
        }

        // --- NORMAL CUSTOMER JOB EXTRACTION ---
        BrokenPartData data = part.GetComponent<BrokenPartData>();

        string pName = data != null ? data.partName : "Unknown Part";
        float pWeight = data != null ? data.weightKg : 0.0f;
        string pMat = data != null ? data.materialType : "Unknown";

        OnBrokenPartExtracted?.Invoke(pName, pWeight, pMat);
        Debug.Log($"Extracted: {pName}. Sent {pWeight}kg of {pMat} to Waste Tracker.");

        part.SetActive(false);

        if (ghostSocket != null)
        {
            ghostSocket.SetActive(true);
        }

        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.InternalRepair);
            Debug.Log("Broken part removed! Press [3] to open the Parts Bin UI, select a replacement part, and click the green GhostSocket.");
        }
    }
}