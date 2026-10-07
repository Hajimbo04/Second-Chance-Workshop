using UnityEngine;

/// <summary>
/// Phase 11.2: Allows the FPC player to physically pick up items (Donor Devices or Customer Jobs) 
/// from the Locker and carry them to Shelves or the Workbench.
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

    [HideInInspector] public bool isCarrying = false;
    private ItemPickupController heldItem;
    private Collider[] heldItemColliders;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
    }

    void Update()
    {
        // Smoothly lerp the held item to the hand position for a polished feel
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
            if (viewManager != null) viewManager.isItemOnTable = false;
        }

        // 1. Unparent from locker/shelf
        heldItem.transform.SetParent(null);
        
        // 2. Disable colliders so it doesn't bump the player's First-Person Character controller
        heldItemColliders = heldItem.GetComponentsInChildren<Collider>();
        foreach (Collider col in heldItemColliders)
        {
            if (!col.isTrigger) col.enabled = false;
        }

        Debug.Log($"[Carry System] Picked up {heldItem.gameObject.name}");
    }

    public void DropItem(WorkshopDropZone dropZone)
    {
        if (!isCarrying || heldItem == null || dropZone == null) return;

        // 1. Re-enable colliders
        if (heldItemColliders != null)
        {
            foreach (Collider col in heldItemColliders)
            {
                if (col != null && !col.isTrigger) col.enabled = true;
            }
        }

        // 2. Snap to drop zone
        Transform targetTransform = dropZone.dropPoint != null ? dropZone.dropPoint : dropZone.transform;
        heldItem.transform.position = targetTransform.position;
        heldItem.transform.rotation = targetTransform.rotation;
        heldItem.transform.SetParent(targetTransform);

        // Update the item's saved table origin so it remembers the workbench/shelf!
        heldItem.UpdateBaseTablePosition(targetTransform.position, targetTransform.rotation);

        // 3. If dropping onto the Workbench, wire it up!
        if (dropZone.isWorkbenchZone)
        {
            if (jobManager != null)
            {
                jobManager.currentActiveItem = heldItem.gameObject;
                
                // Ensure the item knows the workbench boundaries
                heldItem.inspectionPoint = jobManager.sceneInspectionPoint;
                heldItem.tableCollider = jobManager.workbenchTableCollider;
                
                // --- BUG FIX: Wire up the Global UI & Tool Managers for physically placed items! ---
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
                }
                // ---------------------------------------------------------------------------------
            }
            if (viewManager != null)
            {
                viewManager.isItemOnTable = true;
            }
            Debug.Log($"[Carry System] Placed {heldItem.gameObject.name} on the Workbench!");
        }
        else
        {
            Debug.Log($"[Carry System] Placed {heldItem.gameObject.name} on Storage Shelf.");
        }

        dropZone.SetOccupied(heldItem);
        
        isCarrying = false;
        heldItem = null;
    }
}