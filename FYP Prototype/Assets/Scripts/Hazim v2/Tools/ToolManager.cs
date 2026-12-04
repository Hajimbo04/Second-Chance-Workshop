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
    [Tooltip("Allow legacy 1/2 keyboard shortcuts to equip 2D cursor tools. Keep false when using physical 3D workbench tools.")]
    public bool allowLegacyKeyEquip = false;
    public ToolCursorController cursorController;
    public Sprite spongeSprite;
    public Sprite spraySprite;

    [Header("State")]
    public bool isToolModeActive = false;
    public int activeToolID = 0;
    public bool isUsingPhysical3DTool = false;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
    }

    void Update()
    {
        if (!allowLegacyKeyEquip)
            return;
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
        if (!itemController.isCustomerItem)
        {
            Debug.LogWarning($"[Tool Manager] Cannot use Tools on Donor Items! Unbolt and extract parts only.");
            return;
        }
        // F36: Allow player freedom to equip cleaning sponge or spray paint in any phase while holding the item
        if (isToolModeActive)
        {
            UnequipTool();
        }
        EquipTool(toolID);
    }

    private void EquipTool(int toolID)
    {
        if (PlayerToolInventory.Instance != null) PlayerToolInventory.Instance.UnequipScrewdriver();
        activeToolID = toolID;
        isToolModeActive = true;
        if (itemController != null) itemController.SetToolModeState(true);
        if (cursorController != null)
        {
            Sprite cursorSprite = (toolID == 1) ? spongeSprite : spraySprite;
            cursorController.ShowCursor(cursorSprite);
        }
        string toolName = toolID == 1 ? "Cleaning Sponge" : "Spray Paint";
        Debug.Log($"{toolName} Equipped!");
    }

    /// <summary>
    /// Activates Cleaning Cloth (1) or Spray Paint (2) via a physical 3D workbench tool.
    /// Skips the 2D UI sprite cursor since the 3D model follows the mouse directly.
    /// </summary>
    public void EquipPhysicalTool(int toolID)
    {
        if (PlayerToolInventory.Instance != null) PlayerToolInventory.Instance.UnequipScrewdriver();
        activeToolID = toolID;
        isToolModeActive = true;
        isUsingPhysical3DTool = true;

        // Auto-link to whichever item is currently picked up for inspection on the workbench
        if (itemController == null || !itemController.isPickedUp)
        {
            foreach (ItemPickupController p in FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None))
            {
                if (p != null && p.isPickedUp)
                {
                    itemController = p;
                    stateManager = p.GetComponent<ItemStateManager>();
                    break;
                }
            }
        }

        if (itemController != null) itemController.SetToolModeState(true);
        if (cursorController != null) cursorController.HideCursor();
    }

    public void UnequipTool()
    {
        UnequipTool(notifyPhysicalController: true);
    }

    public void UnequipTool(bool notifyPhysicalController)
    {
        if (!isToolModeActive) return;
        activeToolID = 0;
        isToolModeActive = false;
        isUsingPhysical3DTool = false;
        if (itemController != null) itemController.SetToolModeState(false);
        if (cursorController != null)
        {
            cursorController.HideCursor();
        }
        if (notifyPhysicalController && WorkbenchToolController.Instance != null)
        {
            WorkbenchToolController.Instance.NotifyToolManagerUnequipped();
        }
        Debug.Log("Tool Unequipped. Hands are free.");
    }
}