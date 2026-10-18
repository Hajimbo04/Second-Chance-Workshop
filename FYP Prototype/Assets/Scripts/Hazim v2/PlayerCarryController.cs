using UnityEngine;

/// <summary>
/// Phase 11.2 & 11.3: Allows the FPC player to physically pick up items
/// and route them between Inbox Trays, Workbench, Shelves, and the Trash Bin.
/// </summary>
public class PlayerCarryController : MonoBehaviour
{
    [Header("Carry Settings")]
    [Tooltip("The transform child of the Camera where the item floats while carried.")]
    public Transform holdPosition;
    public float carrySmoothSpeed = 12f;

    [Header("System Links")]
    public WorkshopViewManager viewManager;
    public JobManager jobManager;
    
    [Header("Phase 14: QoL Links")]
    public GhostPlacementController ghostController;

    [HideInInspector] public bool isCarrying = false;
    private ItemPickupController heldItem;
    private Collider[] heldItemColliders;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        
        // Auto-assign the new Ghost controller!
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
    }

    void Update()
    {
        if (isCarrying && heldItem != null)
        {
            heldItem.transform.position = Vector3.Lerp(heldItem.transform.position, holdPosition.position, Time.deltaTime * carrySmoothSpeed);
            heldItem.transform.rotation = Quaternion.Slerp(heldItem.transform.rotation, holdPosition.rotation, Time.deltaTime * carrySmoothSpeed);
        }
    }

    public void PickUpItem(ItemPickupController item)
    {
        if (isCarrying || item == null) return;

        isCarrying = true;
        heldItem = item;

        // If taking from the workbench, clear the workbench tracking
        if (jobManager != null && jobManager.currentActiveItem == heldItem.gameObject)
        {
            jobManager.currentActiveItem = null;
            if (viewManager != null) viewManager.isItemOnTable = true; 
        }

        heldItem.transform.SetParent(null);
        
        heldItemColliders = heldItem.GetComponentsInChildren<Collider>();
        foreach (Collider col in heldItemColliders)
        {
            if (!col.isTrigger) col.enabled = false;
        }

        // --- PHASE 14.2: GHOST SPAWNING ---
        if (ghostController != null)
        {
            ghostController.CreateGhost(heldItem.gameObject);
        }

        Debug.Log($"[Carry System] Picked up {heldItem.gameObject.name}");
    }

    public void DropItem(WorkshopDropZone dropZone, Vector3 exactDropPosition = default)
    {
        if (!isCarrying || heldItem == null || dropZone == null) return;

        // --- PHASE 14.2: GHOST CLEANUP ---
        if (ghostController != null)
        {
            ghostController.DestroyGhost();
        }

        // --- PHASE 11.3: TRASH BIN / RECYCLING LOGIC ---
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
            isCarrying = false;
            heldItem = null;
            return;
        }
        // -----------------------------------------------

        // 1. Re-enable colliders for normal placement
        if (heldItemColliders != null)
        {
            foreach (Collider col in heldItemColliders)
            {
                if (col != null && !col.isTrigger) col.enabled = true;
            }
        }

        // 2. Snap to drop zone (Phase 15.2 Dynamic Drop Logic)
        Transform targetTransform = dropZone.dropPoint != null ? dropZone.dropPoint : dropZone.transform;
        
        // If it's the workbench and we have a valid raycast hit, use the dynamic spot!
        Vector3 finalPos = (dropZone.isWorkbenchZone && exactDropPosition != Vector3.zero) ? exactDropPosition : targetTransform.position;

        heldItem.transform.position = finalPos;
        heldItem.transform.rotation = targetTransform.rotation;
        heldItem.transform.SetParent(targetTransform);

        // Update the item's home base so the inspection camera still knows where to return it!
        heldItem.UpdateBaseTablePosition(finalPos, targetTransform.rotation);

        // 3. If dropping onto the Workbench, wire up the tools!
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

        dropZone.SetOccupied(heldItem);
        
        isCarrying = false;
        heldItem = null;
    }
}