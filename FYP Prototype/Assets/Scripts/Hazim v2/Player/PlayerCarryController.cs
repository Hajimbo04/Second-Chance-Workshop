using UnityEngine;

public class PlayerCarryController : MonoBehaviour
{
    [Header("Carry Settings")]
    [Tooltip("The transform child of the Camera where the item floats while carried.")]
    public Transform holdPosition;
    public float carrySmoothSpeed = 12f;

    [Header("System Links")]
    public WorkshopViewManager viewManager;
    public JobManager jobManager;

    public GhostPlacementController ghostController;
    [HideInInspector] public bool isCarrying = false;
    [HideInInspector] public float currentItemYOffset = 0f;
    private ItemPickupController heldItem;
    public ItemPickupController HeldItem => heldItem;
    private Collider[] heldItemColliders;
    private Vector3 localBoundsCenterOffset = Vector3.zero;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
    }

    void Update()
    {
        if (isCarrying && heldItem != null)
        {
            Quaternion targetRot = holdPosition.rotation;
            Vector3 targetPos = holdPosition.position - (targetRot * localBoundsCenterOffset);
            heldItem.transform.position = Vector3.Lerp(heldItem.transform.position, targetPos, Time.deltaTime * carrySmoothSpeed);
            heldItem.transform.rotation = Quaternion.Slerp(heldItem.transform.rotation, targetRot, Time.deltaTime * carrySmoothSpeed);
        }
    }

    public void PickUpItem(ItemPickupController item)
    {
        if (isCarrying || item == null) return;
        
        // Feature 15: The "Workbench Lockdown" Edge Case
        if (item.isCustomerItem)
        {
            DisassemblyController disasm = item.GetComponent<DisassemblyController>();
            // If the item is missing any bolts (meaning it's currently open/being worked on), block the pickup!
            if (disasm != null && disasm.remainingParts < disasm.totalBolts)
            {
                Debug.LogWarning("[Carry System] Cannot move an open Customer Job! Reassemble it completely before moving.");
                return;
            }
        }

        isCarrying = true;
        heldItem = item;
        
        if (jobManager != null && jobManager.currentActiveItem == heldItem.gameObject)
        {
            jobManager.currentActiveItem = null;
            if (viewManager != null) viewManager.isItemOnTable = true; 
        }
        
        heldItem.transform.SetParent(null);
        ShelfScale shelfScale = heldItem.GetComponent<ShelfScale>();
        if (shelfScale != null) shelfScale.RestoreScale();
        heldItemColliders = heldItem.GetComponentsInChildren<Collider>();
        currentItemYOffset = 0f;
        localBoundsCenterOffset = Vector3.zero;
        Bounds combinedBounds = new Bounds();
        bool hasBounds = false;
        float lowestBoundY = float.MaxValue;
        
        foreach (Collider col in heldItemColliders)
        {
            if (col != null && !col.isTrigger)
            {
                if (!hasBounds) { combinedBounds = col.bounds; hasBounds = true; }
                else { combinedBounds.Encapsulate(col.bounds); }

                if (col.bounds.min.y < lowestBoundY)
                {
                    lowestBoundY = col.bounds.min.y;
                }
            }
        }
        
        if (lowestBoundY != float.MaxValue)
        {
            currentItemYOffset = heldItem.transform.position.y - lowestBoundY;
        }

        if (hasBounds)
        {
            localBoundsCenterOffset = heldItem.transform.InverseTransformPoint(combinedBounds.center);
        }
        
        foreach (Collider col in heldItemColliders)
        {
            if (!col.isTrigger) col.enabled = false;
        }

        // Feature 12: Auto-Sweep loose junk parts when a Donor Item is picked up!
        if (!heldItem.isCustomerItem)
        {
            DisassemblyController disassembly = heldItem.GetComponent<DisassemblyController>();
            if (disassembly != null)
            {
                disassembly.SweepDetachedParts();
            }
        }
        
        if (ghostController != null)
        {
            ghostController.CreateGhost(heldItem.gameObject);
        }
        
        Debug.Log($"[Carry System] Picked up {heldItem.gameObject.name} (Calculated Y-Offset: {currentItemYOffset})");
    }

    public void DropItem(WorkshopDropZone dropZone, Vector3 exactDropPosition = default)
    {
        if (!isCarrying || heldItem == null || dropZone == null) return;
        if (dropZone.isInboxTray) return; // A6: inbox tray is spawn-only
        
        if (ghostController != null)
        {
            ghostController.DestroyGhost();
        }
        
        // Trash Bin Logic
        if (dropZone.isTrashBin)
        {
            Debug.Log($"[Recycling] Trashed {heldItem.gameObject.name}. Gained +10 Eco-Points!");
            EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();
            if (eco != null) 
            { 
                eco.totalEWastePreventedKg += 0.5f; 
                eco.UpdateLedgerUI(); 
            }
            SaveManager save = FindFirstObjectByType<SaveManager>();
            if (save != null) 
            { 
                save.currentData.totalEcoPoints += 10; 
            }
            Destroy(heldItem.gameObject);
            dropZone.ClearOccupancy();
        localBoundsCenterOffset = Vector3.zero;
            isCarrying = false;
            heldItem = null;
            return;
        }

        // Feature 9: Restocking Deposit Logic
        if (dropZone.isInventoryDeposit)
        {
            // A11: only loose parts may enter the drawer
            if (heldItem.isCustomerItem || heldItem.GetComponent<PhysicalReplacementPart>() == null)
            {
                Debug.LogWarning($"[Restocking] Drawer rejected {heldItem.gameObject.name}: only parts allowed.");
                return;
            }

            Debug.Log($"[Restocking] Depositing {heldItem.gameObject.name} into the Parts Drawer!");
            
            PhysicalReplacementPart repPart = heldItem.GetComponent<PhysicalReplacementPart>();
            string partID = repPart != null ? repPart.partID : heldItem.gameObject.name.Replace("(Clone)", "").Trim();

            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            if (drawer != null) drawer.OpenDrawer();

            dropZone.SetOccupied(heldItem);
            StartCoroutine(AnimateRestockToDrawer(heldItem.gameObject, partID, dropZone));
            
        localBoundsCenterOffset = Vector3.zero;
            isCarrying = false;
            heldItem = null;
            return;
        }
        
        // Re-enable colliders for placement
        if (heldItemColliders != null)
        {
            foreach (Collider col in heldItemColliders)
            {
                if (col != null && !col.isTrigger) col.enabled = true;
            }
        }
        
        Transform targetTransform = dropZone.dropPoint != null ? dropZone.dropPoint : dropZone.transform;
        Vector3 finalPos = (dropZone.isWorkbenchZone && exactDropPosition != Vector3.zero) ? exactDropPosition : targetTransform.position;
        float yOffset = currentItemYOffset;
        ShelfScale dropShelfScale = heldItem.GetComponent<ShelfScale>();
        if (dropShelfScale != null && !dropZone.isWorkbenchZone && !dropZone.isDeliveryTray)
        {
            dropShelfScale.ApplyShelfScale();
            yOffset *= dropShelfScale.CurrentRatio;
        }
        finalPos.y += yOffset;
        
        heldItem.transform.position = finalPos;
        heldItem.transform.rotation = targetTransform.rotation;
        heldItem.transform.SetParent(targetTransform);
        heldItem.UpdateBaseTablePosition(finalPos, targetTransform.rotation);
        
        // Workbench specific setup
        if (dropZone.isWorkbenchZone)
        {
            if (jobManager != null)
            {
                jobManager.currentActiveItem = heldItem.gameObject;
                heldItem.inspectionPoint = jobManager.sceneInspectionPoint;
                heldItem.tableCollider = jobManager.workbenchTableCollider;
                
                ItemStateManager stateMgr = heldItem.GetComponent<ItemStateManager>();
                ToolManager tm = FindFirstObjectByType<ToolManager>();
                if (tm != null)
                {
                    tm.itemController = heldItem;
                    tm.stateManager = stateMgr;
                }
                
                PartsBinUIController partsUI = FindFirstObjectByType<PartsBinUIController>();
                if (partsUI != null)
                {
                    partsUI.stateManager = stateMgr;
                    partsUI.CloseAndReset(); 
                }
            }
            if (viewManager != null)
            {
                viewManager.isItemOnTable = true;
            }
            string identity = heldItem.isCustomerItem ? "Customer Job" : "Donor Device";
            Debug.Log($"[Carry System] Placed {identity} on the Workbench!");
        }
        else
        {
            Debug.Log($"[Carry System] Placed {heldItem.gameObject.name} on Storage Shelf/Tray.");
        }
        
        // Finalize Placement
        dropZone.SetOccupied(heldItem);

        // Feature 6: Delivery Tray Physical Check
        if (dropZone.isDeliveryTray)
        {
            ItemStateManager state = heldItem.GetComponent<ItemStateManager>();
            if (heldItem.isCustomerItem && state != null && state.currentState == ItemState.Completed)
            {
                RepairSummaryUIController summaryUI = FindFirstObjectByType<RepairSummaryUIController>();
                if (summaryUI != null) 
                {
                    summaryUI.TriggerPhysicalDelivery(heldItem.gameObject);
                }
            }
        }

        // Clean up carry state
        localBoundsCenterOffset = Vector3.zero;
        isCarrying = false;
        heldItem = null;
    }

    private System.Collections.IEnumerator AnimateRestockToDrawer(GameObject item, string partID, WorkshopDropZone dropZone)
    {
        DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
        Vector3 startPos = item.transform.position;
        Vector3 startScale = item.transform.localScale;
        Vector3 targetPos = (drawer != null && drawer.dropPoint != null) ? drawer.dropPoint.position : startPos + (Vector3.down * 0.5f);

        float duration = 0.5f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            item.transform.position = Vector3.Lerp(startPos, targetPos, t);
            item.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            yield return null;
        }

        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null) partsBin.AddPart(partID);

        Debug.Log($"[Restock] Successfully deposited {partID} into UI inventory!");
        
        dropZone.ClearOccupancy();
        Destroy(item);
        
        if (drawer != null) drawer.SyncPhysicalInventory();
    }
}
