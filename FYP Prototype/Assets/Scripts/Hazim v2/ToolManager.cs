using UnityEngine;

public class ToolManager : MonoBehaviour
{
    [Header("References")]
    public WorkshopViewManager viewManager;
    public ItemPickupController itemController;
    public ItemStateManager stateManager;

    [Header("State")]
    public bool isToolModeActive = false;
    public int activeToolID = 0; // 0 = No Tool, 1 = Cleaning Sponge, 2 = Spray Paint

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (itemController == null) itemController = FindFirstObjectByType<ItemPickupController>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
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

        if (activeToolID == toolID)
        {
            UnequipTool();
        }
        else
        {
            if (isToolModeActive)
            {
                UnequipTool();
            }
            EquipTool(toolID);
        }
    }

    private void EquipTool(int toolID)
    {
        activeToolID = toolID;
        isToolModeActive = true;
        itemController.SetToolModeState(true);
        string toolName = toolID == 1 ? "Cleaning Sponge" : "Spray Paint";
        Debug.Log($"{toolName} Equipped!");
    }

    public void UnequipTool()
    {
        if (!isToolModeActive) return;
        activeToolID = 0;
        isToolModeActive = false;
        itemController.SetToolModeState(false);
        Debug.Log("Tool Unequipped. Hands are free.");
    }
}