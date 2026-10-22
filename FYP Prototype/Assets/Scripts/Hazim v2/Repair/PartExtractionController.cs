using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class PartExtractionController : MonoBehaviour
{
    [Header("References")] 
    public ItemStateManager stateManager; 
    public ItemPickupController pickupController;

    [Header("Diegetic Animation (F10)")]
    [Tooltip("Reference to the in-world physical drawer system.")]
    public DiegeticInventoryDrawer partsDrawer;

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
        
        if (partsDrawer == null)
        {
            partsDrawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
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
        // Use RaycastAll so the item's own body collider can't block parts hidden inside it.
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.CompareTag(brokenPartTag))
            {
                ExtractPart(hit.collider.gameObject);
                return;
            }
            // Skip this item's own non-part colliders (body box) and keep looking behind them.
            if (hit.collider.transform.IsChildOf(this.transform)) continue;
            // Anything else (table, wall, etc.) blocks the click.
            return;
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
                StartCoroutine(AnimatePartToDrawer(part, partID));
            }
            else
            {
                Debug.Log($"[Scavenging] Trashed part '{part.name}' (componentName='{(pcgComponent != null ? pcgComponent.componentName : "NO ReplaceableComponent")}', state={(pcgComponent != null ? pcgComponent.currentState.ToString() : "n/a")}). Only Repaired parts on a non-customer item go to the drawer. No inventory gained.");
                part.SetActive(false);
            }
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
    private System.Collections.IEnumerator AnimatePartToDrawer(GameObject part, string partID)
    {
        Collider col = part.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        part.transform.SetParent(null);
        if (partsDrawer != null)
        {
            partsDrawer.OpenDrawer();
        }
        Vector3 startPos = part.transform.position;
        Vector3 startScale = part.transform.localScale;
        Vector3 targetPos = (partsDrawer != null && partsDrawer.dropPoint != null) ? partsDrawer.dropPoint.position : startPos + (Vector3.down * 0.5f);
        float duration = 0.5f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            
            part.transform.position = Vector3.Lerp(startPos, targetPos, smoothT);
            part.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, smoothT);
            
            yield return null;
        }
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null) partsBin.AddPart(partID);
        Debug.Log($"[Scavenging] Harvested working {partID}! Added to Parts Bin inventory.");
        part.SetActive(false);
    }
}