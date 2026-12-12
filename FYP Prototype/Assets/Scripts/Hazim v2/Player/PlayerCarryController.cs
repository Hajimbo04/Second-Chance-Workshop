using UnityEngine;

public class PlayerCarryController : MonoBehaviour
{
    [Header("Carry Settings")]
    [Tooltip("The transform child of the Camera where the item floats while carried.")]
    public Transform holdPosition;
    public float carrySmoothSpeed = 12f;

    [Header("Free Drop & Lost Item Recovery (V2-L10)")]
    [Tooltip("Press this key to drop a carried item anywhere (e.g. outside on the street).")]
    public KeyCode freeDropKey = KeyCode.Q;
    public float freeDropForwardDistance = 1.0f;
    public float freeDropUpOffset = 0.15f;
    [Tooltip("Optional fallback respawn transform (e.g. outside workshop door) if a dropped item falls below the world.")]
    public Transform lostItemRespawnPoint;
    public float outOfWorldYThreshold = -10f;
    public float lostItemRespawnDelay = 1.5f;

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
    private Vector3 initialFallbackRespawnPos;
    private readonly System.Collections.Generic.List<ItemPickupController> freeDroppedItems = new System.Collections.Generic.List<ItemPickupController>();
    private readonly System.Collections.Generic.Dictionary<ItemPickupController, System.Collections.Generic.List<MeshCollider>> nonConvexRestores = new System.Collections.Generic.Dictionary<ItemPickupController, System.Collections.Generic.List<MeshCollider>>();

    public static event System.Action<ItemPickupController> OnItemFreeDropped;

    public bool IsFreeDroppedItem(ItemPickupController item)
    {
        return item != null && freeDroppedItems.Contains(item);
    }

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
        initialFallbackRespawnPos = transform.position + transform.forward * 1.2f + Vector3.up * 0.5f;
    }

    void Update()
    {
        if (isCarrying && heldItem != null)
        {
            if (holdPosition != null)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                Quaternion targetRot = holdPosition.rotation;
                Vector3 targetPos = holdPosition.position - (targetRot * localBoundsCenterOffset);
                heldItem.transform.position = Vector3.Lerp(heldItem.transform.position, targetPos, dt * carrySmoothSpeed);
                heldItem.transform.rotation = Quaternion.Slerp(heldItem.transform.rotation, targetRot, dt * carrySmoothSpeed);
            }

            if (freeDropKey != KeyCode.None && Input.GetKeyDown(freeDropKey) && CanFreeDropNow())
            {
                FreeDropHeldItem();
            }
        }

        MonitorOutOfWorldItems();
    }

    private bool CanFreeDropNow()
    {
        if (Time.timeScale <= 0f) return false;
        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
            return false;
        return true;
    }

    /// <summary>
    /// Drops the currently carried item in front of the player with physics enabled (Q key).
    /// </summary>
    public void FreeDropHeldItem()
    {
        if (!isCarrying || heldItem == null) return;

        if (ghostController != null)
        {
            ghostController.DestroyGhost();
        }

        ItemPickupController dropped = heldItem;
        isCarrying = false;
        heldItem = null;

        // Re-enable non-trigger colliders before placing; ensure any non-convex MeshColliders
        // (e.g. ToyBox_Body) are temporarily convex so Unity PhysX collides with the floor on dynamic Rigidbody.
        if (heldItemColliders != null)
        {
            System.Collections.Generic.List<MeshCollider> converted = null;
            foreach (Collider col in heldItemColliders)
            {
                if (col == null || col.isTrigger) continue;
                if (col is MeshCollider mc && !mc.convex)
                {
                    mc.convex = true;
                    if (converted == null) converted = new System.Collections.Generic.List<MeshCollider>();
                    converted.Add(mc);
                }
                col.enabled = true;
            }
            if (converted != null && converted.Count > 0)
            {
                nonConvexRestores[dropped] = converted;
            }
        }

        // Compute wall-safe drop point in front of camera
        Transform origin = Camera.main != null ? Camera.main.transform : (holdPosition != null ? holdPosition : transform);
        Vector3 dropOrigin = origin.position;
        Vector3 dropDir = origin.forward;
        float dist = freeDropForwardDistance;
        if (Physics.Raycast(dropOrigin, dropDir, out RaycastHit hit, freeDropForwardDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            dist = Mathf.Max(0.35f, hit.distance - 0.2f);
        }

        Vector3 dropPos = dropOrigin + dropDir * dist + Vector3.up * freeDropUpOffset;
        dropped.transform.SetParent(null);
        dropped.transform.position = dropPos;

        Rigidbody rb = dropped.GetComponent<Rigidbody>();
        if (rb == null) rb = dropped.gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        if (!freeDroppedItems.Contains(dropped))
        {
            freeDroppedItems.Add(dropped);
        }

        localBoundsCenterOffset = Vector3.zero;
        var carryAudio = dropped.GetComponent<ItemPickupAudioBridge>();
        carryAudio?.PlayCarryPutDownSound();
        OnItemFreeDropped?.Invoke(dropped);
    }

    /// <summary>
    /// Releases the currently held item cleanly (used on exterior delivery or day-end cleanup).
    /// </summary>
    public void ForceClearHeldItem(bool destroyItem)
    {
        if (ghostController != null)
        {
            ghostController.DestroyGhost();
        }

        if (heldItem != null && destroyItem)
        {
            Destroy(heldItem.gameObject);
        }

        heldItem = null;
        heldItemColliders = null;
        localBoundsCenterOffset = Vector3.zero;
        isCarrying = false;
    }

    private void MonitorOutOfWorldItems()
    {
        for (int i = freeDroppedItems.Count - 1; i >= 0; i--)
        {
            ItemPickupController item = freeDroppedItems[i];
            if (item == null)
            {
                freeDroppedItems.RemoveAt(i);
                continue;
            }

            if (item.transform.position.y < outOfWorldYThreshold)
            {
                freeDroppedItems.RemoveAt(i);
                StartCoroutine(RespawnLostItemRoutine(item));
            }
        }
    }

    private System.Collections.IEnumerator RespawnLostItemRoutine(ItemPickupController item)
    {
        if (item == null) yield break;
        yield return new WaitForSeconds(lostItemRespawnDelay);
        if (item == null || (isCarrying && heldItem == item)) yield break;

        Vector3 respawnPos = lostItemRespawnPoint != null
            ? lostItemRespawnPoint.position
            : (jobManager != null && jobManager.customerInboxZone != null
                ? jobManager.customerInboxZone.transform.position + Vector3.up * 0.5f
                : initialFallbackRespawnPos);

        Rigidbody rb = item.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        item.transform.position = respawnPos;
        if (!freeDroppedItems.Contains(item)) freeDroppedItems.Add(item);
        Debug.LogWarning($"[Carry System] Recovered lost item '{item.name}' back to workshop recovery point.");
    }

    public void PickUpItem(ItemPickupController item)
    {
        if (isCarrying || item == null) return;
        if (ToolHandStack.Instance != null && !ToolHandStack.Instance.IsEmpty)
        {
            Debug.LogWarning("[Carry System] Hands full holding tools! Put down tools before carrying appliances.");
            return;
        }
        if (item.isCustomerItem)
        {
            ItemStateManager itemState = item.GetComponent<ItemStateManager>();
            if (itemState != null && itemState.IsMidRepair())
            {
                Debug.LogWarning("[Carry System] Cannot pick up a mid-repair customer item! Reassemble the cover and bolts on the workbench first.");
                return;
            }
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
        freeDroppedItems.Remove(heldItem);
        if (nonConvexRestores.TryGetValue(heldItem, out var toRestore))
        {
            foreach (MeshCollider mc in toRestore)
            {
                if (mc != null) mc.convex = false;
            }
            nonConvexRestores.Remove(heldItem);
        }
        Rigidbody existingRb = heldItem.GetComponent<Rigidbody>();
        if (existingRb != null)
        {
            existingRb.isKinematic = true;
            existingRb.useGravity = false;
        }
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

    /// <summary>
    /// Trashes/recycles an item into a trash bin WorkshopDropZone.
    /// Used both for direct [E] DropItem and for [Q] free-dropped items colliding with a trash bin collider.
    /// </summary>
    public bool TrashItem(ItemPickupController item, WorkshopDropZone dropZone)
    {
        if (item == null || !item.enabled || dropZone == null || !dropZone.isTrashBin)
            return false;

        if (isCarrying && heldItem == item)
        {
            if (ghostController != null) ghostController.DestroyGhost();
            localBoundsCenterOffset = Vector3.zero;
            isCarrying = false;
            heldItem = null;
        }

        freeDroppedItems.Remove(item);

        PhysicalReplacementPart repPart = item.GetComponent<PhysicalReplacementPart>();
        int qty = repPart != null ? repPart.stackQuantity : 1;
        int totalEcoEarned = 10 * qty;

        Debug.Log($"[Recycling] Trashed {item.gameObject.name} (x{qty}). Gained +{totalEcoEarned} Eco-Points!");
        EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();
        if (eco != null)
        {
            eco.totalEWastePreventedKg += 0.5f * qty;
            eco.UpdateLedgerUI();
        }
        SaveManager save = FindFirstObjectByType<SaveManager>();
        if (save != null)
        {
            save.AddEcoPoints(totalEcoEarned);
        }
        if (jobManager != null)
        {
            if (jobManager.currentActiveItem == item.gameObject) jobManager.ClearActiveJob();
            if (jobManager.currentDonorItem == item.gameObject) jobManager.currentDonorItem = null;
        }

        GameObject trashedObject = item.gameObject;
        DisassemblyController disasm = trashedObject.GetComponent<DisassemblyController>();
        if (disasm != null) disasm.SweepDetachedParts();

        dropZone.ClearOccupancy(item);
        item.enabled = false;

        Rigidbody rb = trashedObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        foreach (Collider col in trashedObject.GetComponentsInChildren<Collider>())
        {
            if (col != null) col.enabled = false;
        }
        trashedObject.transform.SetParent(null);

        Vector3 binTarget = dropZone.dropPoint != null ? dropZone.dropPoint.position : dropZone.transform.position;
        StartCoroutine(AnimateTrashToss(trashedObject, binTarget, 0.38f));
        return true;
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
            TrashItem(heldItem, dropZone);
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
            int qty = Mathf.Max(1, repPart != null ? repPart.stackQuantity : 1);

            Debug.Log($"[Restocking] Depositing {heldItem.gameObject.name} (x{qty}) into the Parts Drawer!");

            // Commit to inventory immediately so entering Workbench View before the flying animation completes
            // never loses deposited shop parts.
            PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
            if (partsBin != null)
            {
                for (int i = 0; i < qty; i++)
                {
                    partsBin.AddPart(partID);
                }
            }

            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            if (drawer != null)
            {
                drawer.SyncPhysicalInventory();
                drawer.OpenDrawer();
                dropZone.SetOccupied(heldItem);
                // Run the flying animation on the drawer (always active) so switching to Workbench View
                // (which disables playerCamera) never kills the coroutine or strands flyers in mid-air.
                drawer.PlayRestockAnimation(heldItem.gameObject, partID, qty, dropZone);
            }
            else
            {
                dropZone.ClearOccupancy();
                Destroy(heldItem.gameObject);
            }
            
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

    private System.Collections.IEnumerator AnimateRestockToDrawer(GameObject item, string partID, int quantity, WorkshopDropZone dropZone, bool alreadyCommitted = false)
    {
        if (item == null)
        {
            if (dropZone != null) dropZone.ClearOccupancy();
            yield break;
        }

        DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
        Vector3 startPos = item.transform.position;
        Vector3 startScale = item.transform.localScale;
        Vector3 targetPos = (drawer != null && drawer.dropPoint != null) ? drawer.dropPoint.position : startPos + (Vector3.down * 0.5f);

        // Hide original item colliders so they don't block physics or raycasts during animation
        Collider[] colliders = item.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders) if (col != null) col.enabled = false;

        // Animate sequential flying parts (one per item in quantity, capped visually at 5)
        int countToAnimate = Mathf.Clamp(quantity, 1, 5);
        float singleDuration = 0.4f;
        float staggerDelay = 0.12f;

        // Collect all currently visible part meshes (excluding UI badges) before hiding them
        MeshRenderer[] allRenderers = item.GetComponentsInChildren<MeshRenderer>(true);
        var visiblePartRenderers = new System.Collections.Generic.List<MeshRenderer>();
        foreach (MeshRenderer r in allRenderers)
        {
            if (r == null) continue;
            if (r.enabled && r.GetComponent<TMPro.TMP_Text>() == null && r.GetComponentInParent<Canvas>() == null)
            {
                visiblePartRenderers.Add(r);
            }
            r.enabled = false;
        }

        for (int i = 0; i < countToAnimate; i++)
        {
            if (item != null)
            {
                StartCoroutine(AnimateSingleRestockFlyer(item, visiblePartRenderers, startPos, targetPos, startScale, singleDuration));
            }
            yield return new WaitForSeconds(staggerDelay);
        }

        // Wait for final flyer to complete
        yield return new WaitForSeconds(singleDuration);

        if (!alreadyCommitted)
        {
            PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
            if (partsBin != null)
            {
                for (int i = 0; i < Mathf.Max(1, quantity); i++)
                {
                    partsBin.AddPart(partID);
                }
            }
        }

        Debug.Log($"[Restock] Successfully deposited {Mathf.Max(1, quantity)}x {partID} into UI inventory!");
        
        if (dropZone != null) dropZone.ClearOccupancy();
        if (item != null) Destroy(item);
        
        if (drawer != null) drawer.SyncPhysicalInventory();
    }

    private System.Collections.IEnumerator AnimateSingleRestockFlyer(
        GameObject originalItem,
        System.Collections.Generic.List<MeshRenderer> partRenderers,
        Vector3 startPos,
        Vector3 targetPos,
        Vector3 startScale,
        float duration)
    {
        // Duplicate all visible part meshes (preserving child offsets/scales, excluding UI badges or scripts)
        GameObject flyer = new GameObject($"RestockFlyer_{originalItem.name}");
        flyer.transform.position = startPos;
        flyer.transform.rotation = originalItem.transform.rotation;
        flyer.transform.localScale = startScale;

        Vector3 rootLossy = originalItem.transform.lossyScale;
        if (partRenderers != null)
        {
            foreach (MeshRenderer mr in partRenderers)
            {
                if (mr == null) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                GameObject meshPart = new GameObject(mr.gameObject.name);
                meshPart.transform.SetParent(flyer.transform, false);
                meshPart.transform.localPosition = originalItem.transform.InverseTransformPoint(mr.transform.position);
                meshPart.transform.localRotation = Quaternion.Inverse(originalItem.transform.rotation) * mr.transform.rotation;

                Vector3 mrLossy = mr.transform.lossyScale;
                meshPart.transform.localScale = new Vector3(
                    Mathf.Abs(rootLossy.x) > 1e-5f ? mrLossy.x / rootLossy.x : mrLossy.x,
                    Mathf.Abs(rootLossy.y) > 1e-5f ? mrLossy.y / rootLossy.y : mrLossy.y,
                    Mathf.Abs(rootLossy.z) > 1e-5f ? mrLossy.z / rootLossy.z : mrLossy.z
                );

                MeshFilter fmf = meshPart.AddComponent<MeshFilter>();
                fmf.sharedMesh = mf.sharedMesh;
                MeshRenderer fmr = meshPart.AddComponent<MeshRenderer>();
                fmr.sharedMaterials = mr.sharedMaterials;
            }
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

    private System.Collections.IEnumerator AnimateTrashToss(GameObject item, Vector3 targetPos, float duration)
    {
        if (item == null) yield break;

        Vector3 startPos = item.transform.position;
        Vector3 startScale = item.transform.localScale;
        Vector3 endScale = startScale * 0.1f;
        Vector3 spinAxis = new Vector3(UnityEngine.Random.Range(-1f, 1f), 1f, UnityEngine.Random.Range(-1f, 1f)).normalized;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (item == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.25f;

            item.transform.position = currentPos;
            item.transform.Rotate(spinAxis, 360f * Time.deltaTime, Space.World);
            item.transform.localScale = Vector3.Lerp(startScale, endScale, smoothT);
            yield return null;
        }

        if (item != null) Destroy(item);
    }
}
