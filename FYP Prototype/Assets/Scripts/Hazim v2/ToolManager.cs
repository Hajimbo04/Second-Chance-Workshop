using UnityEngine;

public class ToolManager : MonoBehaviour
{
    [Header("Scene References")]
    public WorkshopViewManager viewManager;
    public SaveManager saveManager;

    [Header("Dynamic Item References (Auto-Assigned)")]
    public ItemPickupController itemController;
    public ItemStateManager stateManager;

    [Header("Cursor UI (Phase 16)")]
    public ToolCursorController cursorController;
    public Sprite spongeSprite;
    public Sprite spraySprite;

    [Header("State")]
    public bool isToolModeActive = false;
    public int activeToolID = 0; // 0 = No Tool, 1 = Cleaning Sponge, 2 = Spray Paint

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
    }

    void Update()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            ToggleTool(1, ItemState.SurfacePrep);
        }

        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            ToggleTool(2, ItemState.Finishing);
        }
    }

    private void ToggleTool(int toolID, ItemState requiredState)
    {
        if (activeToolID == toolID)
        {
            UnequipTool();
            return;
        }

        if (saveManager != null && !saveManager.IsToolUnlocked(toolID))
        {
            Debug.LogWarning($"[Workshop Accreditation] Cannot equip Tool {toolID} (Spray Paint): Locked! Complete repairs to reach Workshop Level 2.");
            return;
        }

        if (itemController == null || !itemController.isPickedUp)
        {
            Debug.LogWarning($"Cannot equip Tool {toolID}: Pick up item first!");
            return;
        }

        // --- PHASE 11.3: PREVENT TOOL USAGE ON DONOR HUSKS ---
        if (!itemController.isCustomerItem)
        {
            Debug.LogWarning($"[Tool Manager] Cannot use Tools on Donor Items! Unbolt and extract parts only.");
            return;
        }
        // -----------------------------------------------------

        if (stateManager != null && !stateManager.IsInState(requiredState))
        {
            Debug.LogWarning($"Cannot equip Tool {toolID}: Item is currently in {stateManager.currentState} phase. Requires {requiredState} phase.");
            return;
        }

        if (isToolModeActive)
        {
            UnequipTool();
        }

        EquipTool(toolID);
    }

    private void EquipTool(int toolID)
    {
        activeToolID = toolID;
        isToolModeActive = true;
        if (itemController != null) itemController.SetToolModeState(true);
        
        // --- PHASE 16.3: SHOW UI CURSOR ---
        if (cursorController != null)
        {
            Sprite cursorSprite = (toolID == 1) ? spongeSprite : spraySprite;
            cursorController.ShowCursor(cursorSprite);
        }
        
        string toolName = toolID == 1 ? "Cleaning Sponge" : "Spray Paint";
        Debug.Log($"{toolName} Equipped!");
    }

    public void UnequipTool()
    {
        if (!isToolModeActive) return;
        activeToolID = 0;
        isToolModeActive = false;
        if (itemController != null) itemController.SetToolModeState(false);
        
        // --- PHASE 16.3: HIDE UI CURSOR ---
        if (cursorController != null)
        {
            cursorController.HideCursor();
        }
        
        Debug.Log("Tool Unequipped. Hands are free.");
    }
}