using UnityEngine; 
using TMPro;

public class FPCRaycaster : MonoBehaviour 
{ 
    [Header("Raycast Settings")] 
    public float interactionDistance = 3f; 
    public string workbenchTag = "Workbench";
    [Tooltip("A10: How far in from the workbench edge a dropped item must stay.")]
    public float workbenchEdgeMargin = 0.1f;
    public string computerTag = "Computer"; // F8: Tag for the PC Monitor

    [Header("Interaction Settings")]
    public KeyCode interactKey = KeyCode.E;

    [Header("References")]
    public WorkshopViewManager viewManager;
    public PlayerCarryController carryController;
    public GhostPlacementController ghostController;
    private Camera cam;

    [Header("Optional UI Prompts")]
    public TMP_Text interactionPromptText;
    private SalvageSpawnerButton currentHoveredButton;
    private InteractableOutline currentOutline;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (carryController == null) carryController = FindFirstObjectByType<PlayerCarryController>();
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
    }

    void Update()
    {
        // A8: strict state check - no prompts at all while in a mode or while the camera is transitioning.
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
        bool isLookingAtComputer = false; // F8 State
        string currentPrompt = "";
        
        SalvageSpawnerButton hitSalvageButton = null;
        ItemPickupController hitCarryableItem = null;
        WorkshopDropZone hitDropZone = null;
        InteractableOutline hitOutline = null;
        Vector3 exactHitPoint = Vector3.zero; 
        
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        float closestDist = float.MaxValue;
        float outlineClosestDist = float.MaxValue;
        float workbenchDist = float.MaxValue;
        float computerDist = float.MaxValue;
        
        foreach (RaycastHit hit in hits)
        {
            InteractableOutline outline = hit.collider.GetComponentInParent<InteractableOutline>();
            if (outline != null && hit.distance < outlineClosestDist)
            {
                outlineClosestDist = hit.distance;
                hitOutline = outline;
            }

            // DEBUG: Print every single thing the crosshair touches
            Debug.Log($"[Raycast Debug] Crosshair touching: {hit.collider.gameObject.name} | Tag: {hit.collider.tag}");

            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtWorkbench = true;
                workbenchDist = Mathf.Min(workbenchDist, hit.distance);
            }
            if (hit.collider.CompareTag(computerTag))
            {
                isLookingAtComputer = true;
                computerDist = Mathf.Min(computerDist, hit.distance);
                Debug.Log("[Raycast Debug] SUCCESS: Looking at the Computer!");
            }
            
            if (hit.distance < closestDist)
            {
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
                            // A10: ignore the sides of the workbench; only the top surface counts
                            if (hit.normal.y < 0.7f) { closestDist = hit.distance; continue; }

                            // Keep the drop point inside the top surface so items cannot overhang the edge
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

        // A8/A9: if the ray touches both, only the nearer target counts (prevents both prompts/modes).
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

        if (hitCarryableItem != null)
        {
            isLookingAtWorkbench = false; 
            isLookingAtComputer = false;
            
            // F15 QoL: UI Prompt reflecting the Lockdown state
            bool isLockedDown = false;
            if (hitCarryableItem.isCustomerItem)
            {
                DisassemblyController disasm = hitCarryableItem.GetComponent<DisassemblyController>();
                if (disasm != null && disasm.remainingParts < disasm.totalBolts)
                {
                    isLockedDown = true;
                }
            }

            if (isLockedDown)
            {
                currentPrompt = "Finish reassembly before moving!";
            }
            else
            {
                currentPrompt = "Press [E] to Pick Up Item";
            }
            
            if (ghostController != null) ghostController.HideGhost();
            
            if (Input.GetKeyDown(interactKey) && !isLockedDown)
            {
                WorkshopDropZone zone = hitCarryableItem.GetComponentInParent<WorkshopDropZone>();
                if (zone != null) zone.ClearOccupancy();

                carryController.PickUpItem(hitCarryableItem);
            }
        }
        else if (hitDropZone != null && carryController != null && carryController.isCarrying)
        {
            isLookingAtWorkbench = false; 
            isLookingAtComputer = false;
            
            JobManager jm = FindFirstObjectByType<JobManager>();
            bool isWorkbenchBlocked = (hitDropZone.isWorkbenchZone && jm != null && jm.currentActiveItem != null);
            bool isValidPlacement = !hitDropZone.IsOccupied && !isWorkbenchBlocked;
            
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
                bool isPart = carryController.HeldItem != null && !carryController.HeldItem.isCustomerItem && carryController.HeldItem.GetComponent<PhysicalReplacementPart>() != null;
                currentPrompt = isPart ? "Press [E] to Deposit into Drawer" : "Only parts can go in the drawer!";
                isValidPlacement = isPart && !hitDropZone.IsOccupied;
                if (ghostController != null) ghostController.HideGhost();
            }
            else if (hitDropZone.isDeliveryTray)
            {
                ItemStateManager state = carryController.HeldItem != null ? carryController.HeldItem.GetComponent<ItemStateManager>() : null;
                bool isReady = carryController.HeldItem != null && carryController.HeldItem.isCustomerItem && state != null && state.currentState == ItemState.Completed;
                
                if (isReady)
                {
                    currentPrompt = "Press [E] to Deliver Job";
                    isValidPlacement = !hitDropZone.IsOccupied;
                }
                else
                {
                    currentPrompt = "Item not ready for delivery!";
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
                
                // Identify if the player is holding a raw shop part instead of a device
                bool isHoldingRawPart = carryController.HeldItem != null && carryController.HeldItem.GetComponent<PhysicalReplacementPart>() != null;

                if (hitDropZone.IsOccupied) 
                    currentPrompt = "Slot Occupied!";
                else if (isWorkbenchBlocked) 
                    currentPrompt = "Workbench Occupied!";
                else if (isHoldingRawPart && hitDropZone.isWorkbenchZone)
                {
                    // Block placement on the main table
                    currentPrompt = "Deposit shop parts in the Drawer!";
                    isValidPlacement = false;
                }
                else 
                    currentPrompt = $"Press [E] to Place on {targetName}";
                    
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

        // Send look state to the View Manager
        if (viewManager != null)
        {
            viewManager.SetLookingAtWorkbench(isLookingAtWorkbench);
            viewManager.SetLookingAtComputer(isLookingAtComputer); // F8 Hook
            
            // DEBUG: Check if the Trigger Zone is working
            if (isLookingAtComputer)
            {
                Debug.Log($"[State Debug] Looking at PC = TRUE | Standing in Trigger Zone = {viewManager.isPlayerInComputerZone}");
            }
        }
        
        // --- ADD TEXT PROMPTS FOR [E] INTERACTIONS ---
        if (string.IsNullOrEmpty(currentPrompt) && viewManager != null)
        {
            if (isLookingAtComputer && viewManager.isPlayerInComputerZone)
            {
                currentPrompt = "Press [E] to Use Computer";
            }
            else if (isLookingAtWorkbench && viewManager.isPlayerInWorkbenchZone)
            {
                currentPrompt = "Press [E] to Use Workbench";
            }
        }
        
        if (interactionPromptText != null)
        {
            interactionPromptText.text = currentPrompt;
            // Single prompt object: visible only when there is something to show.
            interactionPromptText.gameObject.SetActive(!string.IsNullOrEmpty(currentPrompt));
        }

        // Update Outline Highlight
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

    private void ClearHoveredButton()
    {
        if (currentHoveredButton != null)
        {
            currentHoveredButton.SetPlayerLooking(false);
            currentHoveredButton = null;
        }
    }
}
