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
        if (pickupController == null || !pickupController.isPickedUp) return;
        if (stateManager == null || stateManager.currentState != ItemState.InternalRepair) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;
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
        if (!isCustomer)
        {
            if (pcgComponent != null && pcgComponent.currentState == ReplaceableComponent.ComponentState.Repaired)
            {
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
            return;
        }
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