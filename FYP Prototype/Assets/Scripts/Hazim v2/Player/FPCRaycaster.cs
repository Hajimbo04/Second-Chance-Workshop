using UnityEngine; 
using TMPro;

public class FPCRaycaster : MonoBehaviour 
{ 
    [Header("Raycast Settings")] 
    public float interactionDistance = 3f; 
    public string workbenchTag = "Workbench";
    [Tooltip("How far in from the workbench edge a dropped item must stay.")]
    public float workbenchEdgeMargin = 0.1f;
    public string computerTag = "Computer";

    [Header("Interaction Settings")]
    public KeyCode interactKey = KeyCode.E;

    [Header("Dev Shortcuts")]
    public KeyCode devAddCashKey = KeyCode.Equals;
    public int devAddCashAmount = 100;
    public KeyCode devAddEcoPointsKey = KeyCode.Alpha0;
    public int devAddEcoPointsAmount = 100;
    public KeyCode devAddXPKey = KeyCode.Alpha9;
    public int devAddXPAmount = 100;

    [Header("References")]
    public WorkshopViewManager viewManager;
    public PlayerCarryController carryController;
    public GhostPlacementController ghostController;
    public ToolRaycastController toolRaycastController;
    private Camera cam;

    [Header("Optional UI Prompts")]
    public TMP_Text interactionPromptText;
    private SalvageSpawnerButton currentHoveredButton;
    private InteractableOutline currentOutline;
    private ElectricBoxInteractor electricBoxInteractor;
    private string externalPrompt;
    private string timedExternalPrompt;
    private float timedPromptRemaining;

    public void SetExternalPrompt(string prompt) => externalPrompt = prompt;
    public void ClearExternalPrompt() => externalPrompt = null;

    public void SetTimedExternalPrompt(string prompt, float duration = 3f)
    {
        timedExternalPrompt = prompt;
        timedPromptRemaining = Mathf.Max(0.1f, duration);
    }

    void Start()
    {
        cam = GetComponent<Camera>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (carryController == null) carryController = FindFirstObjectByType<PlayerCarryController>();
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
        if (toolRaycastController == null) toolRaycastController = GetComponent<ToolRaycastController>();
        if (electricBoxInteractor == null) electricBoxInteractor = FindFirstObjectByType<ElectricBoxInteractor>();
    }

    void Update()
    {
        if (Input.GetKeyDown(devAddCashKey))
        {
            SaveManager saveManager = FindFirstObjectByType<SaveManager>();
            if (saveManager != null)
            {
                saveManager.AddCash(devAddCashAmount);
                Debug.Log($"[Dev Shortcut] Added ${devAddCashAmount} cash.");
            }
        }

        if (Input.GetKeyDown(devAddEcoPointsKey))
        {
            SaveManager saveManager = FindFirstObjectByType<SaveManager>();
            if (saveManager != null)
            {
                saveManager.AddEcoPoints(devAddEcoPointsAmount);
                Debug.Log($"[Dev Shortcut] Added {devAddEcoPointsAmount} Eco-Points.");
            }
        }

        if (Input.GetKeyDown(devAddXPKey))
        {
            SaveManager saveManager = FindFirstObjectByType<SaveManager>();
            if (saveManager != null)
            {
                saveManager.AddXP(devAddXPAmount);
                saveManager.UpdateAccreditationHUD();
                Debug.Log($"[Dev Shortcut] Added {devAddXPAmount} XP.");
            }
        }

        if (timedPromptRemaining > 0f)
        {
            timedPromptRemaining -= Time.deltaTime;
            if (timedPromptRemaining <= 0f)
            {
                timedExternalPrompt = null;
            }
        }

        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
        {
            viewManager.SetLookingAtWorkbench(false);
            viewManager.SetLookingAtComputer(false);
            ClearHoveredButton();
            ClearOutline();
            if (interactionPromptText != null)
            {
                interactionPromptText.text = "";
                interactionPromptText.gameObject.SetActive(false);
            }
            return;
        }
        
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool isLookingAtWorkbench = false;
        bool isLookingAtComputer = false;
        string currentPrompt = "";
        
        SalvageSpawnerButton hitSalvageButton = null;
        ItemPickupController hitCarryableItem = null;
        WorkshopDropZone hitDropZone = null;
        ShopDeliveryPoint hitDeliveryPoint = null;
        InteractableOutline hitOutline = null;
        Vector3 exactHitPoint = Vector3.zero; 
        
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        float nearestVisibleDistance = float.MaxValue;
        foreach (RaycastHit candidate in hits)
        {
            if (candidate.collider.isTrigger) continue;
            MeshRenderer marker = candidate.collider.GetComponent<MeshRenderer>();
            if (marker != null && !marker.enabled && candidate.collider.GetComponentInParent<InteractableOutline>() == null)
                continue;
            nearestVisibleDistance = Mathf.Min(nearestVisibleDistance, candidate.distance);
        }
        float closestDist = float.MaxValue;
        float outlineClosestDist = float.MaxValue;
        float workbenchDist = float.MaxValue;
        float computerDist = float.MaxValue;
        
        foreach (RaycastHit hit in hits)
        {
            InteractableOutline outline = hit.collider.GetComponentInParent<InteractableOutline>();
            if (!hit.collider.isTrigger && outline != null && outline.isActiveAndEnabled && hit.distance <= nearestVisibleDistance + 0.001f && hit.distance < outlineClosestDist)
            {
                outlineClosestDist = hit.distance;
                hitOutline = outline;
            }

            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtWorkbench = true;
                workbenchDist = Mathf.Min(workbenchDist, hit.distance);
            }
            if (hit.collider.CompareTag(computerTag))
            {
                isLookingAtComputer = true;
                computerDist = Mathf.Min(computerDist, hit.distance);
            }
            
            if (hit.distance < closestDist)
            {
                ShopDeliveryPoint deliveryPt = hit.collider.GetComponentInParent<ShopDeliveryPoint>();
                if (deliveryPt != null && deliveryPt.isActiveToday)
                {
                    hitDeliveryPoint = deliveryPt;
                }

                SalvageSpawnerButton btn = hit.collider.GetComponentInParent<SalvageSpawnerButton>();
                if (btn != null)
                {
                    closestDist = hit.distance;
                    hitSalvageButton = btn;
                }
                if (carryController != null && !carryController.isCarrying)
                {
                    ItemPickupController item = hit.collider.GetComponentInParent<ItemPickupController>();
                    if (item != null)
                    {
                        closestDist = hit.distance;
                        hitCarryableItem = item;
                    }
                }
                if (carryController != null && carryController.isCarrying)
                {
                    WorkshopDropZone zone = hit.collider.GetComponent<WorkshopDropZone>();
                    if (zone != null)
                    {
                        Vector3 point = hit.point;
                        if (zone.isWorkbenchZone)
                        {
                            if (hit.normal.y < 0.7f) { closestDist = hit.distance; continue; }
                            Bounds b = hit.collider.bounds;
                            point.x = Mathf.Clamp(point.x, b.min.x + workbenchEdgeMargin, b.max.x - workbenchEdgeMargin);
                            point.z = Mathf.Clamp(point.z, b.min.z + workbenchEdgeMargin, b.max.z - workbenchEdgeMargin);
                        }
                        closestDist = hit.distance;
                        hitDropZone = zone;
                        exactHitPoint = point;
                    }
                }
            }
        }

        if (isLookingAtWorkbench && isLookingAtComputer)
        {
            if (computerDist < workbenchDist) isLookingAtWorkbench = false;
            else isLookingAtComputer = false;
        }

        if (hitSalvageButton != currentHoveredButton)
        {
            ClearHoveredButton();
            currentHoveredButton = hitSalvageButton;
            if (currentHoveredButton != null) currentHoveredButton.SetPlayerLooking(true);
        }

        // Check if player is standing inside an active ShopDeliveryPoint trigger even if not staring straight at it
        if (hitDeliveryPoint == null && DailyDeliveryManager.Instance != null)
        {
            hitDeliveryPoint = DailyDeliveryManager.Instance.GetPointContainingPlayer();
        }

        if (hitDeliveryPoint != null && carryController != null && carryController.isCarrying)
        {
            isLookingAtWorkbench = false;
            isLookingAtComputer = false;
            if (ghostController != null) ghostController.HideGhost();

            currentPrompt = hitDeliveryPoint.GetPromptForPlayer(carryController);
            if (Input.GetKeyDown(hitDeliveryPoint.deliverKey))
            {
                hitDeliveryPoint.TryDeliverHeldItem(carryController, this);
            }
        }
        else if (hitCarryableItem != null)
        {
            isLookingAtWorkbench = false; 
            isLookingAtComputer = false;
            ItemStateManager carryItemState = hitCarryableItem.GetComponent<ItemStateManager>();
            bool isMidRepairJob = hitCarryableItem.isCustomerItem && carryItemState != null && carryItemState.IsMidRepair();

            if (ghostController != null) ghostController.HideGhost();

            if (isMidRepairJob)
            {
                currentPrompt = "<color=#FFB84D>Reassemble cover & screws on Workbench before picking up</color>";
            }
            else
            {
                currentPrompt = "Press [E] to Pick Up Item";
                
                if (Input.GetKeyDown(interactKey))
                {
                    WorkshopDropZone zone = hitCarryableItem.GetComponentInParent<WorkshopDropZone>();
                    if (zone != null) zone.ClearOccupancy(hitCarryableItem);

                    carryController.PickUpItem(hitCarryableItem);
                }
            }
        }
        else if (hitDropZone != null && carryController != null && carryController.isCarrying)
        {
            isLookingAtWorkbench = false; 
            isLookingAtComputer = false;
            
            ItemPickupController heldItem = carryController.HeldItem;
            bool isHoldingCustomer = heldItem != null && heldItem.isCustomerItem;
            bool isValidPlacement = hitDropZone.isWorkbenchZone
                ? hitDropZone.CanAcceptWorkbenchItem(heldItem)
                : !hitDropZone.IsOccupied;

            // Check overlap with existing item on workbench (F26)
            bool isTooCloseToOtherItem = false;
            if (hitDropZone.isWorkbenchZone && isValidPlacement)
            {
                ItemPickupController otherItem = hitDropZone.GetOtherWorkbenchItem(heldItem);
                if (otherItem != null)
                {
                    Vector2 hitXZ = new Vector2(exactHitPoint.x, exactHitPoint.z);
                    Vector2 otherXZ = new Vector2(otherItem.transform.position.x, otherItem.transform.position.z);
                    if (Vector2.Distance(hitXZ, otherXZ) < 0.28f)
                    {
                        isTooCloseToOtherItem = true;
                        isValidPlacement = false;
                    }
                }
            }
            
            if (hitDropZone.isInboxTray)
            {
                currentPrompt = "Cannot place items on the Inbox Tray";
                isValidPlacement = false;
                if (ghostController != null) ghostController.HideGhost();
            }
            else if (hitDropZone.isTrashBin)
            {
                currentPrompt = "Press [E] to Recycle Item";
                isValidPlacement = true; 
                if (ghostController != null) ghostController.HideGhost();
            }
            else if (hitDropZone.isInventoryDeposit)
            {
                bool isPart = heldItem != null && !heldItem.isCustomerItem && heldItem.GetComponent<PhysicalReplacementPart>() != null;
                currentPrompt = isPart ? "Press [E] to Deposit into Drawer" : "Only parts can go in the drawer!";
                isValidPlacement = isPart && !hitDropZone.IsOccupied;
                if (ghostController != null) ghostController.HideGhost();
            }
            else if (hitDropZone.isDeliveryTray)
            {
                // F37: Allow dropping ANY customer item onto the Delivery Tray at any stage (unfinished or finished)
                if (isHoldingCustomer)
                {
                    currentPrompt = "Press [E] to Deliver Job";
                    isValidPlacement = !hitDropZone.IsOccupied;
                }
                else
                {
                    currentPrompt = "Only customer items can be delivered!";
                    isValidPlacement = false;
                }
                
                if (ghostController != null)
                {
                    Transform targetTransform = hitDropZone.dropPoint != null ? hitDropZone.dropPoint : hitDropZone.transform;
                    Vector3 ghostPos = targetTransform.position;
                    ghostPos.y += carryController.currentItemYOffset;
                    ghostController.UpdateGhostTransform(ghostPos, targetTransform.rotation);
                    ghostController.SetGhostValidity(isValidPlacement);
                }
            }
            else
            {
                string targetName = hitDropZone.isWorkbenchZone ? "Workbench" : "Shelf";
                bool isHoldingRawPart = heldItem != null && heldItem.GetComponent<PhysicalReplacementPart>() != null;

                if (isHoldingRawPart && hitDropZone.isWorkbenchZone)
                {
                    currentPrompt = "Deposit shop parts in the Drawer!";
                    isValidPlacement = false;
                }
                else if (hitDropZone.isWorkbenchZone)
                {
                    if (hitDropZone.IsOccupied)
                        currentPrompt = "Workbench Full (Max 2 Items)!";
                    else if (isHoldingCustomer && hitDropZone.HasCustomerItem)
                        currentPrompt = "Workbench already has a Customer Item!";
                    else if (!isHoldingCustomer && hitDropZone.HasDonorItem)
                        currentPrompt = "Workbench already has a Donor Item!";
                    else if (isTooCloseToOtherItem)
                        currentPrompt = "Too close to other item on Workbench!";
                    else
                        currentPrompt = isHoldingCustomer ? "Press [E] to Place Customer Item on Workbench" : "Press [E] to Place Donor on Workbench";
                }
                else
                {
                    if (hitDropZone.IsOccupied)
                        currentPrompt = "Slot Occupied!";
                    else
                        currentPrompt = $"Press [E] to Place on {targetName}";
                }
                    
                if (ghostController != null)
                {
                    Transform targetTransform = hitDropZone.dropPoint != null ? hitDropZone.dropPoint : hitDropZone.transform;
                    Vector3 ghostPos = hitDropZone.isWorkbenchZone ? exactHitPoint : targetTransform.position;
                    ghostPos.y += carryController.currentItemYOffset;
                    ghostController.UpdateGhostTransform(ghostPos, targetTransform.rotation);
                    ghostController.SetGhostValidity(isValidPlacement);
                }
            }
            
            if (Input.GetKeyDown(interactKey) && isValidPlacement)
            {
                carryController.DropItem(hitDropZone, exactHitPoint);
            }
        }
        else
        {
            if (carryController != null && carryController.isCarrying && ghostController != null)
            {
                ghostController.HideGhost();
            }
        }

        if (viewManager != null)
        {
            viewManager.SetLookingAtWorkbench(isLookingAtWorkbench);
            viewManager.SetLookingAtComputer(isLookingAtComputer);
        }
        
        if (string.IsNullOrEmpty(currentPrompt) && hitDeliveryPoint != null)
        {
            currentPrompt = hitDeliveryPoint.GetPromptForPlayer(carryController);
        }

        if (string.IsNullOrEmpty(currentPrompt) && viewManager != null)
        {
            if (isLookingAtComputer && viewManager.isPlayerInComputerZone)
            {
                currentPrompt = $"Press [{viewManager.enterComputerKey}] to Use Computer";
            }
            else if (isLookingAtWorkbench && viewManager.isPlayerInWorkbenchZone)
            {
                currentPrompt = $"Press [{viewManager.enterWorkbenchKey}] to Use Workbench";
            }
        }

        // If FPCRaycaster has no prompt, fall back to ToolRaycastController's prompt (tool pickup/place/scoop)
        if (string.IsNullOrEmpty(currentPrompt) && toolRaycastController != null)
        {
            currentPrompt = toolRaycastController.CurrentPrompt;
        }
        if (string.IsNullOrEmpty(currentPrompt) && electricBoxInteractor != null)
        {
            currentPrompt = electricBoxInteractor.CurrentPrompt;
        }
        
        if (string.IsNullOrEmpty(currentPrompt) && !string.IsNullOrEmpty(externalPrompt))
        {
            currentPrompt = externalPrompt;
        }

        if (string.IsNullOrEmpty(currentPrompt) && carryController != null && carryController.isCarrying && carryController.freeDropKey != KeyCode.None)
        {
            currentPrompt = $"Press [{carryController.freeDropKey}] to Drop Item";
        }

        // Timed feedback (e.g. payout / wrong-shop toast) takes priority so players never miss it
        if (!string.IsNullOrEmpty(timedExternalPrompt))
        {
            currentPrompt = timedExternalPrompt;
        }

        if (interactionPromptText != null)
        {
            interactionPromptText.text = currentPrompt;
            interactionPromptText.gameObject.SetActive(!string.IsNullOrEmpty(currentPrompt));
        }

        UpdateOutline(hitOutline);
    }

    private void UpdateOutline(InteractableOutline newOutline)
    {
        if (currentOutline != newOutline)
        {
            if (currentOutline != null)
            {
                currentOutline.HideOutline();
            }
            currentOutline = newOutline;
            if (currentOutline != null)
            {
                currentOutline.ShowOutline();
            }
        }
    }

    private void ClearOutline()
    {
        if (currentOutline != null)
        {
            currentOutline.HideOutline();
            currentOutline = null;
        }
    }

    private void OnDisable()
    {
        ClearOutline();
        ClearHoveredButton();
        if (interactionPromptText != null)
        {
            interactionPromptText.text = "";
            interactionPromptText.gameObject.SetActive(false);
        }
    }

    private void ClearHoveredButton()
    {
        if (currentHoveredButton != null)
        {
            currentHoveredButton.SetPlayerLooking(false);
            currentHoveredButton = null;
        }
    }
}
