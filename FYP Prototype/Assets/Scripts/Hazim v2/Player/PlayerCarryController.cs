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
        if (ToolHandStack.Instance != null && !ToolHandStack.Instance.IsEmpty)
        {
            Debug.LogWarning("[Carry System] Hands full holding tools! Put down tools before carrying appliances.");
            return;
        }
        
        // Customer item stays tracked as currentActiveItem while carried so it isn't lost if placed on a shelf or delivery tray,
        // unless another system clears it on delivery/abort.
        isCarrying = true;
        heldItem = item;
        
        if (jobManager != null)
        {
            if (jobManager.currentActiveItem == heldItem.gameObject && heldItem.isCustomerItem)
            {
                // Customer item stays tracked as currentActiveItem while carried so it isn't lost if placed on a shelf or delivery tray,
                // unless another system clears it on delivery/abort.
                if (viewManager != null) viewManager.isItemOnTable = true; 
            }
            else if (jobManager.currentDonorItem == heldItem.gameObject)
            {
                jobManager.currentDonorItem = null;
            }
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

        if (ghostController != null)
        {
            ghostController.CreateGhost(heldItem.gameObject);
        }

        var carryAudio = heldItem.GetComponent<ItemPickupAudioBridge>();
        carryAudio?.PlayCarryPickupSound();

        Debug.Log($"[Carry System] Picked up {heldItem.gameObject.name} (Calculated Y-Offset: {currentItemYOffset})");
    }

    public void DropItem(WorkshopDropZone dropZone, Vector3 exactDropPosition = default)
    {
        if (!isCarrying || heldItem == null || dropZone == null) return;
        if (dropZone.isInboxTray) return;
        
        if (ghostController != null)
        {
            ghostController.DestroyGhost();
        }
        
        if (dropZone.isTrashBin)
        {
            PhysicalReplacementPart repPart = heldItem.GetComponent<PhysicalReplacementPart>();
            int qty = repPart != null ? repPart.stackQuantity : 1;
            int totalEcoEarned = 10 * qty;

            Debug.Log($"[Recycling] Trashed {heldItem.gameObject.name} (x{qty}). Gained +{totalEcoEarned} Eco-Points!");
            EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();
            if (eco != null) 
            { 
                eco.totalEWastePreventedKg += 0.5f * qty; 
                eco.UpdateLedgerUI(); 
            }
            SaveManager save = FindFirstObjectByType<SaveManager>();
            if (save != null) 
            { 
                save.currentData.totalEcoPoints += totalEcoEarned; 
            }
            if (jobManager != null)
            {
                if (jobManager.currentActiveItem == heldItem.gameObject) jobManager.currentActiveItem = null;
                if (jobManager.currentDonorItem == heldItem.gameObject) jobManager.currentDonorItem = null;
            }
            Destroy(heldItem.gameObject);
            dropZone.ClearOccupancy(heldItem);
            localBoundsCenterOffset = Vector3.zero;
            isCarrying = false;
            heldItem = null;
            return;
        }

        if (dropZone.isInventoryDeposit)
        {
            if (heldItem.isCustomerItem || heldItem.GetComponent<PhysicalReplacementPart>() == null)
            {
                Debug.LogWarning($"[Restocking] Drawer rejected {heldItem.gameObject.name}: only parts allowed.");
                return;
            }

            PhysicalReplacementPart repPart = heldItem.GetComponent<PhysicalReplacementPart>();
            string partID = repPart != null ? repPart.partID : heldItem.gameObject.name.Replace("(Clone)", "").Trim();
            int qty = repPart != null ? repPart.stackQuantity : 1;

            Debug.Log($"[Restocking] Depositing {heldItem.gameObject.name} (x{qty}) into the Parts Drawer!");

            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            if (drawer != null) drawer.OpenDrawer();

            dropZone.SetOccupied(heldItem);
            StartCoroutine(AnimateRestockToDrawer(heldItem.gameObject, partID, qty, dropZone));
            
            localBoundsCenterOffset = Vector3.zero;
            isCarrying = false;
            heldItem = null;
            return;
        }
        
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
        
        if (dropZone.isWorkbenchZone)
        {
            if (jobManager != null)
            {
                if (heldItem.isCustomerItem)
                {
                    jobManager.currentActiveItem = heldItem.gameObject;
                }
                else
                {
                    jobManager.currentDonorItem = heldItem.gameObject;
                    if (jobManager.currentActiveItem == null)
                    {
                        // Keep fallback if no customer item is active yet
                    }
                }

                heldItem.inspectionPoint = jobManager.sceneInspectionPoint;
                heldItem.tableCollider = jobManager.workbenchTableCollider;
                
                ItemStateManager stateMgr = heldItem.GetComponent<ItemStateManager>();
                ToolManager tm = FindFirstObjectByType<ToolManager>();
                if (tm != null && (heldItem.isCustomerItem || tm.itemController == null))
                {
                    tm.itemController = heldItem;
                    tm.stateManager = stateMgr;
                }
                
                PartsBinUIController partsUI = FindFirstObjectByType<PartsBinUIController>();
                if (partsUI != null && (heldItem.isCustomerItem || partsUI.stateManager == null))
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
        
        // F37: Trigger delivery on delivery tray for any customer item (finished or unfinished)
        dropZone.SetOccupied(heldItem);
        if (dropZone.isDeliveryTray && heldItem.isCustomerItem)
        {
            RepairSummaryUIController summaryUI = FindFirstObjectByType<RepairSummaryUIController>();
            if (summaryUI != null) 
            {
                summaryUI.TriggerPhysicalDelivery(heldItem.gameObject);
            }
        }

        localBoundsCenterOffset = Vector3.zero;
        var carryAudio = heldItem.GetComponent<ItemPickupAudioBridge>();
        carryAudio?.PlayCarryPutDownSound();
        isCarrying = false;
        heldItem = null;
    }

    private System.Collections.IEnumerator AnimateRestockToDrawer(GameObject item, string partID, int quantity, WorkshopDropZone dropZone)
    {
        DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
        Vector3 startPos = item.transform.position;
        Vector3 startScale = item.transform.localScale;
        Vector3 targetPos = (drawer != null && drawer.dropPoint != null) ? drawer.dropPoint.position : startPos + (Vector3.down * 0.5f);

        // Hide original item colliders so they don't block physics or raycasts during animation
        Collider[] colliders = item.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders) if (col != null) col.enabled = false;

        // Animate sequential flying parts (one per item in quantity)
        int countToAnimate = Mathf.Clamp(quantity, 1, 5);
        float singleDuration = 0.4f;
        float staggerDelay = 0.12f;

        // Hide original main mesh and badge while sequential items fly
        MeshRenderer[] renderers = item.GetComponentsInChildren<MeshRenderer>();
        foreach (MeshRenderer r in renderers) if (r != null) r.enabled = false;

        for (int i = 0; i < countToAnimate; i++)
        {
            StartCoroutine(AnimateSingleRestockFlyer(item, startPos, targetPos, startScale, singleDuration));
            yield return new WaitForSeconds(staggerDelay);
        }

        // Wait for final flyer to complete
        yield return new WaitForSeconds(singleDuration);

        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null)
        {
            for (int i = 0; i < countToAnimate; i++)
            {
                partsBin.AddPart(partID);
            }
        }

        Debug.Log($"[Restock] Successfully deposited {countToAnimate}x {partID} into UI inventory!");
        
        dropZone.ClearOccupancy();
        Destroy(item);
        
        if (drawer != null) drawer.SyncPhysicalInventory();
    }

    private System.Collections.IEnumerator AnimateSingleRestockFlyer(GameObject originalItem, Vector3 startPos, Vector3 targetPos, Vector3 startScale, float duration)
    {
        // Duplicate the base mesh (excluding UI badges or scripts) for the flying animation
        GameObject flyer = new GameObject($"RestockFlyer_{originalItem.name}");
        flyer.transform.position = startPos;
        flyer.transform.rotation = originalItem.transform.rotation;
        flyer.transform.localScale = startScale;

        MeshFilter mf = originalItem.GetComponentInChildren<MeshFilter>();
        MeshRenderer mr = originalItem.GetComponentInChildren<MeshRenderer>();
        if (mf != null && mr != null)
        {
            MeshFilter fmf = flyer.AddComponent<MeshFilter>();
            fmf.sharedMesh = mf.sharedMesh;
            MeshRenderer fmr = flyer.AddComponent<MeshRenderer>();
            fmr.sharedMaterials = mr.sharedMaterials;
        }

        float elapsed = 0f;
        Vector3 endScale = startScale * 0.1f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            // Slight natural parabolic arc
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.15f;

            flyer.transform.position = currentPos;
            flyer.transform.localScale = Vector3.Lerp(startScale, endScale, smoothT);
            yield return null;
        }

        Destroy(flyer);
    }
}
