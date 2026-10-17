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

        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        float closestDist = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            // 1. Detect Workbench View Trigger (Press E)
            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtWorkbench = true;
            }

            // Phase 11 logic prioritizes the closest interactable
            if (hit.distance < closestDist)
            {
                // 2. Detect Salvage Spawner Button (Phase 11.1)
                SalvageSpawnerButton btn = hit.collider.GetComponentInParent<SalvageSpawnerButton>();
                if (btn != null)
                {
                    closestDist = hit.distance;
                    hitSalvageButton = btn;
                }

                // 3. Detect Carryable Items (Phase 11.2) - Ignore if we are already carrying something
                if (carryController != null && !carryController.isCarrying)
                {
                    ItemPickupController item = hit.collider.GetComponentInParent<ItemPickupController>();
                    if (item != null)
                    {
                        closestDist = hit.distance;
                        hitCarryableItem = item;
                    }
                }

                // 4. Detect Empty Drop Zones (Phase 11.2) - Only active if we ARE carrying something
                if (carryController != null && carryController.isCarrying)
                {
                    WorkshopDropZone zone = hit.collider.GetComponent<WorkshopDropZone>();
                    if (zone != null && !zone.IsOccupied)
                    {
                        closestDist = hit.distance;
                        hitDropZone = zone;
                    }
                }
            }
        }

        // --- Execute Actions based on Raycast Priority ---

        // A. Handle Salvage Button Hover (Phase 11.1)
        if (hitSalvageButton != currentHoveredButton)
        {
            ClearHoveredButton();
            currentHoveredButton = hitSalvageButton;
            if (currentHoveredButton != null) currentHoveredButton.SetPlayerLooking(true);
        }

        // B. Handle Physical Carry Logic (Phase 11.2)
        if (hitCarryableItem != null)
        {
            isLookingAtWorkbench = false; // Override E prompt
            currentPrompt = "Press [F] to Pick Up Item";
            if (Input.GetKeyDown(KeyCode.F))
            {
                // BUG FIX: Tell the drop zone it was sitting on that it's now empty BEFORE unparenting!
                WorkshopDropZone zone = hitCarryableItem.GetComponentInParent<WorkshopDropZone>();
                if (zone != null) zone.ClearOccupancy();
                
                carryController.PickUpItem(hitCarryableItem);
            }
        }
        else if (hitDropZone != null)
        {
            isLookingAtWorkbench = false; // Override E prompt
            
            // BUG FIX: Check if it's the Recycling Bin for the correct UI prompt!
            if (hitDropZone.isTrashBin)
            {
                currentPrompt = "Press [F] to Recycle Item";
            }
            else
            {
                string targetName = hitDropZone.isWorkbenchZone ? "Workbench" : "Shelf";
                currentPrompt = $"Press [F] to Place on {targetName}";
            }
            
            // Block placing on workbench if the job manager says there's already a customer job active!
            JobManager jm = FindFirstObjectByType<JobManager>();
            if (hitDropZone.isWorkbenchZone && jm != null && jm.currentActiveItem != null)
            {
                currentPrompt = "Workbench Occupied!";
            }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                carryController.DropItem(hitDropZone);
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