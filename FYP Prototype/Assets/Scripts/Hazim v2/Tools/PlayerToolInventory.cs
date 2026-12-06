using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Scene-session screwdriver inventory. Stores physical tools, not duplicate copies.</summary>
[DisallowMultipleComponent]
public class PlayerToolInventory : MonoBehaviour
{
    public static PlayerToolInventory Instance { get; private set; }
    [Header("Existing Systems")]
    public ToolHandStack handStack;
    public ToolSortingManager sortingManager;
    public WorkshopViewManager viewManager;
    public ToolManager toolManager;
    [Header("Configurable Keys")]
    public KeyCode storeKey = KeyCode.I;
    public KeyCode type1Key = KeyCode.Alpha3;
    public KeyCode type2Key = KeyCode.Alpha4;
    public KeyCode type3Key = KeyCode.Alpha5;
    public KeyCode type4Key = KeyCode.Alpha6;
    public bool alsoAcceptNumberPad = true;
    public KeyCode unequipKey = KeyCode.Alpha0;
    [Header("Inventory")]
    [Range(1, 4)] public int capacity = 4;
    [SerializeField] private List<ScrewdriverTool> storedTools = new List<ScrewdriverTool>();
    [SerializeField] private ScrewdriverType equippedType = ScrewdriverType.None;
    public ScrewdriverType EquippedType => equippedType;
    public int StoredCount { get { RemoveDestroyedTools(); return storedTools.Count; } }
    public event Action OnInventoryChanged;
    public event Action<ScrewdriverType> OnEquippedChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }
    private void Start()
    {
        if (handStack == null) handStack = ToolHandStack.Instance;
        if (sortingManager == null) sortingManager = ToolSortingManager.Instance;
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
    }
    private bool GameplayAvailable()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f) return false;
        var timer = ShiftTimerManager.Instance;
        return timer == null || timer.CurrentState == ShiftTimerManager.ShiftState.Active ||
            timer.CurrentState == ShiftTimerManager.ShiftState.NotStarted;
    }
    private bool WorkbenchItemHeld()
    {
        return GameplayAvailable() && viewManager != null && viewManager.IsInWorkshopMode &&
            !viewManager.IsTransitioning && toolManager != null && toolManager.itemController != null &&
            toolManager.itemController.isPickedUp;
    }
    private void Update()
    {
        if (equippedType != ScrewdriverType.None && (!WorkbenchItemHeld() || !HasTool(equippedType)))
            UnequipScrewdriver();
        if (!GameplayAvailable()) return;
        // Avoid consuming hotkeys while typing into a UI field.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected.GetComponent<TMPro.TMP_InputField>() != null || selected.GetComponent<UnityEngine.UI.InputField>() != null) return;
        }
        if (Input.GetKeyDown(storeKey)) TryStoreHeldTool();
        if (Input.GetKeyDown(unequipKey)) UnequipScrewdriver();
        if (Pressed(type1Key, KeyCode.Keypad3)) EquipScrewdriver(ScrewdriverType.Type1);
        else if (Pressed(type2Key, KeyCode.Keypad4)) EquipScrewdriver(ScrewdriverType.Type2);
        else if (Pressed(type3Key, KeyCode.Keypad5)) EquipScrewdriver(ScrewdriverType.Type3);
        else if (Pressed(type4Key, KeyCode.Keypad6)) EquipScrewdriver(ScrewdriverType.Type4);
    }
    private bool Pressed(KeyCode key, KeyCode keypad)
    {
        return Input.GetKeyDown(key) || (alsoAcceptNumberPad && Input.GetKeyDown(keypad));
    }
    public bool HasTool(ScrewdriverType type)
    {
        if (type == ScrewdriverType.None) return false;
        foreach (var tool in storedTools) if (tool != null && tool.type == type) return true;
        return false;
    }
    public bool TryStoreHeldTool()
    {
        if (!GameplayAvailable()) return false;
        if (viewManager == null || viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning)
            return Reject("Store tools in first-person mode after picking them up from the pegboard.");
        if (sortingManager == null || !sortingManager.HasCompletedSorting)
            return Reject("Finish the sorting quota before storing screwdrivers.");
        SortableTool held = handStack != null ? handStack.PeekNextTool() : null;
        ScrewdriverTool driver = held != null ? held.GetComponent<ScrewdriverTool>() : null;
        if (driver == null || driver.type == ScrewdriverType.None)
            return Reject("The top tool in your hand is not a configured screwdriver.");
        if (!driver.EligibleForInventory)
            return Reject("Pick this screwdriver up from a Pegboard zone after finishing sorting.");
        if (HasTool(driver.type)) return Reject($"You already own {driver.type.ToScrewdriverName()}. Tool stays in your hand.");
        if (StoredCount >= Mathf.Clamp(capacity, 1, 4)) return Reject("Inventory full. Tool stays in your hand.");
        handStack.PopNextTool();
        storedTools.Add(driver);
        held.SetOutline(false);
        held.SetPhysicsEnabled(false);
        held.transform.SetParent(transform, true);
        held.gameObject.SetActive(false);
        sortingManager.RecalculateGlobalSortedCount();
        Debug.Log($"[Tool Inventory] Stored {driver.type.ToScrewdriverName()}. Inventory: {StoredCount}/{capacity}.", this);
        OnInventoryChanged?.Invoke();
        return true;
    }
    public bool EquipScrewdriver(ScrewdriverType type)
    {
        if (!WorkbenchItemHeld()) return Reject("Enter workbench view and pick up the appliance first.");
        if (!HasTool(type)) return Reject($"{type.ToScrewdriverName()} is not in your inventory.");
        if (equippedType == type) { UnequipScrewdriver(); return true; }
        toolManager.UnequipTool();
        equippedType = type;
        Debug.Log($"[Tool Inventory] Equipped {type.ToScrewdriverName()}.", this);
        OnEquippedChanged?.Invoke(type);
        return true;
    }
    public void UnequipScrewdriver()
    {
        if (equippedType == ScrewdriverType.None) return;
        equippedType = ScrewdriverType.None;
        Debug.Log("[Tool Inventory] Screwdriver unequipped.", this);
        OnEquippedChanged?.Invoke(equippedType);
    }
    public bool CanUseOn(ItemPickupController item, ScrewdriverType required)
    {
        return WorkbenchItemHeld() && toolManager.itemController == item &&
            !toolManager.isToolModeActive && required != ScrewdriverType.None &&
            equippedType == required && HasTool(required);
    }
    private bool Reject(string reason) { Debug.Log($"[Tool Inventory] {reason}", this); return false; }
    private void RemoveDestroyedTools()
    {
        for (int i = storedTools.Count - 1; i >= 0; i--) if (storedTools[i] == null) storedTools.RemoveAt(i);
    }
    private void OnDisable() { UnequipScrewdriver(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}