using UnityEngine;
using TMPro; // Needed if you want to update on-screen UI text for the F-prompts

public class FPCRaycaster : MonoBehaviour
{
    [Header("Raycast Settings")]
    public float interactionDistance = 3f;
    public string workbenchTag = "Workbench";

    [Header("References")]
    public WorkshopViewManager viewManager;
    public PlayerCarryController carryController;
    
    [Header("Phase 14: Ghost Reference")]
    public GhostPlacementController ghostController;
    
    private Camera cam;

    [Header("Optional UI Prompts")]
    [Tooltip("Text element to display 'Pick Up [F]', 'Place [F]', etc.")]
    public TMP_Text interactionPromptText;

    // Phase 11.1 Hover Tracking
    private SalvageSpawnerButton currentHoveredButton;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (carryController == null) carryController = FindFirstObjectByType<PlayerCarryController>();
        
        // Auto-assign Ghost controller
        if (ghostController == null) ghostController = FindFirstObjectByType<GhostPlacementController>();
    }

    void Update()
    {
        if (viewManager != null && viewManager.IsInWorkshopMode)
        {
            ClearHoveredButton();
            if (interactionPromptText != null) interactionPromptText.text = "";
            return;
        }

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool isLookingAtWorkbench = false;
        string currentPrompt = "";

        SalvageSpawnerButton hitSalvageButton = null;
        ItemPickupController hitCarryableItem = null;
        WorkshopDropZone hitDropZone = null;
        
        Vector3 exactHitPoint = Vector3.zero; 

        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        float closestDist = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            // 1. Detect Workbench View Trigger (Press E)
            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtWorkbench = true;
            }

            // Phase 11 & 14 logic prioritizes the closest interactable
            if (hit.distance < closestDist)
            {
                // 2. Detect Salvage Spawner Button
                SalvageSpawnerButton btn = hit.collider.GetComponentInParent<SalvageSpawnerButton>();
                if (btn != null)
                {
                    closestDist = hit.distance;
                    hitSalvageButton = btn;
                }

                // 3. Detect Carryable Items - Ignore if we are already carrying something
                if (carryController != null && !carryController.isCarrying)
                {
                    ItemPickupController item = hit.collider.GetComponentInParent<ItemPickupController>();
                    if (item != null)
                    {
                        closestDist = hit.distance;
                        hitCarryableItem = item;
                    }
                }

                // 4. Detect Drop Zones - Active if we ARE carrying something
                if (carryController != null && carryController.isCarrying)
                {
                    WorkshopDropZone zone = hit.collider.GetComponent<WorkshopDropZone>();
                    // PHASE 14.3 FIX: We now detect occupied zones too, so we can show the RED ghost!
                    if (zone != null)
                    {
                        closestDist = hit.distance;
                        hitDropZone = zone;
                        
                        exactHitPoint = hit.point; 
                    }
                }
            }
        }

        // --- Execute Actions based on Raycast Priority ---

        // A. Handle Salvage Button Hover
        if (hitSalvageButton != currentHoveredButton)
        {
            ClearHoveredButton();
            currentHoveredButton = hitSalvageButton;
            if (currentHoveredButton != null) currentHoveredButton.SetPlayerLooking(true);
        }

        // B. Handle Physical Carry Logic
        if (hitCarryableItem != null)
        {
            isLookingAtWorkbench = false; // Override E prompt
            currentPrompt = "Press [F] to Pick Up Item";
            
            // Safety: Hide ghost if we are looking at an item to pick up
            if (ghostController != null) ghostController.HideGhost();

            if (Input.GetKeyDown(KeyCode.F))
            {
                WorkshopDropZone zone = hitCarryableItem.GetComponentInParent<WorkshopDropZone>();
                if (zone != null) zone.ClearOccupancy();
                
                carryController.PickUpItem(hitCarryableItem);
            }
        }
        else if (hitDropZone != null && carryController != null && carryController.isCarrying)
        {
            isLookingAtWorkbench = false; // Override E prompt
            
            JobManager jm = FindFirstObjectByType<JobManager>();
            bool isWorkbenchBlocked = (hitDropZone.isWorkbenchZone && jm != null && jm.currentActiveItem != null);
            bool isValidPlacement = !hitDropZone.IsOccupied && !isWorkbenchBlocked;

            // --- PHASE 14.3: HOLOGRAPHIC GHOST LOGIC ---
            if (hitDropZone.isTrashBin)
            {
                currentPrompt = "Press [F] to Recycle Item";
                isValidPlacement = true; // Trash bins are always valid
            }
            else
            {
                string targetName = hitDropZone.isWorkbenchZone ? "Workbench" : "Shelf";
                
                if (hitDropZone.IsOccupied) 
                    currentPrompt = "Slot Occupied!";
                else if (isWorkbenchBlocked) 
                    currentPrompt = "Workbench Occupied!";
                else 
                    currentPrompt = $"Press [F] to Place on {targetName}";
            }

            if (ghostController != null)
            {
                Transform targetTransform = hitDropZone.dropPoint != null ? hitDropZone.dropPoint : hitDropZone.transform;
                
                Vector3 ghostPos = hitDropZone.isWorkbenchZone ? exactHitPoint : targetTransform.position;
                
                ghostController.UpdateGhostTransform(ghostPos, targetTransform.rotation);
                ghostController.SetGhostValidity(isValidPlacement);
            }
            // -------------------------------------------
            
            if (Input.GetKeyDown(KeyCode.F) && isValidPlacement)
            {
                carryController.DropItem(hitDropZone, exactHitPoint);
            }
        }
        else
        {
            // --- PHASE 14.3: HIDE GHOST ON LOOK-AWAY ---
            if (carryController != null && carryController.isCarrying && ghostController != null)
            {
                ghostController.HideGhost();
            }
        }

        // C. Update the E to Inspect Prompt via ViewManager
        if (viewManager != null)
        {
            viewManager.SetLookingAtWorkbench(isLookingAtWorkbench);
        }

        // D. Update on-screen generic text
        if (interactionPromptText != null)
        {
            interactionPromptText.text = currentPrompt;
        }

        // Debug drawing
        if (hitCarryableItem != null || hitDropZone != null || currentHoveredButton != null)
            Debug.DrawRay(ray.origin, ray.direction * closestDist, Color.cyan);
        else if (isLookingAtWorkbench)
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.green);
        else
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.red);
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