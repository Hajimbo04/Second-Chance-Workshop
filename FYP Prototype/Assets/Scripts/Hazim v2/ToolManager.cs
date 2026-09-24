using UnityEngine;

public class ToolManager : MonoBehaviour
{
    [Header("References")]
    public WorkshopViewManager viewManager;
    public ItemPickupController itemController;

    [Header("State")]
    public bool isToolModeActive = false;
    public int activeToolID = 0;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (itemController == null) itemController = FindFirstObjectByType<ItemPickupController>();
    }

    void Update()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            ToggleCleaningTool();
        }
    }

    private void ToggleCleaningTool()
    {
        if (itemController == null || !itemController.isPickedUp)
        {
            Debug.LogWarning("Cannot equip tool: Pick up item first");
            return;
        }

        if (activeToolID == 1)
        {
            UnequipTool();
        }
        else
        {
            EquipTool(1);
        }
    }

    private void EquipTool(int toolID)
    {
        activeToolID = toolID;
        isToolModeActive = true;
        itemController.SetToolModeState(true);
        if (toolID == 1)
        {
            Debug.Log("Cleaning Tool Equipped");
        }
    }

    public void UnequipTool()
    {
        activeToolID = 0;
        isToolModeActive = false;
        itemController.SetToolModeState(false);
        Debug.Log("Tool Unequipped. Hands are free.");
    }
}