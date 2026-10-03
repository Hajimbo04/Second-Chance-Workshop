using UnityEngine;

public class ToolManager : MonoBehaviour
{
    [Header("Scene References")]
    public WorkshopViewManager viewManager;
    public SaveManager saveManager;

    [Header("Dynamic Item References (Auto-Assigned by JobManager)")]
    [Tooltip("Leave empty! JobManager will fill this when a job is accepted.")]
    public ItemPickupController itemController;
    [Tooltip("Leave empty! JobManager will fill this when a job is accepted.")]
    public ItemStateManager stateManager;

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
        // Allow unequipping the currently active tool regardless of locks or state
        if (activeToolID == toolID)
        {
            UnequipTool();
            return;
        }

        // PHASE 9.2 GUARD: Check if the player has unlocked this tool via Workshop Accreditation!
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
        string toolName = toolID == 1 ? "Cleaning Sponge" : "Spray Paint";
        Debug.Log($"{toolName} Equipped!");
    }

    public void UnequipTool()
    {
        if (!isToolModeActive) return;
        activeToolID = 0;
        isToolModeActive = false;
        if (itemController != null) itemController.SetToolModeState(false);
        Debug.Log("Tool Unequipped. Hands are free.");
    }
}