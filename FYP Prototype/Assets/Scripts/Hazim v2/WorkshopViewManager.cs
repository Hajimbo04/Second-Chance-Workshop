using UnityEngine;
using System.Collections; // Required for Coroutines

public class WorkshopViewManager : MonoBehaviour
{
    [Header("Component References")]
    public FirstPersonController fpc;
    public Camera playerCamera;
    public Camera workbenchCamera;
    public GameObject interactPromptUI;

    [Header("UI Overlay Panels (Bug Fixes)")]
    public GameObject clipboardPanel;
    public GameObject partsBinPanel;
    public GameObject summaryPanel;
    public GameObject shopPanel; 

    [Header("Phase 2 State Check")]
    public bool isItemOnTable = true;
    public bool IsInWorkshopMode { get; private set; }
    private bool isLookingAtWorkbench = false;

    void Start()
    {
        IsInWorkshopMode = false;

        // Auto-find the Player and Camera so you never have to drag them in again!
        if (fpc == null) fpc = FindFirstObjectByType<FirstPersonController>();
        if (playerCamera == null && fpc != null) playerCamera = fpc.playerCamera;

        if (workbenchCamera != null) workbenchCamera.gameObject.SetActive(false);
        if (interactPromptUI != null) interactPromptUI.SetActive(false);

        // Auto-resolve UI panel references if not manually dragged into the Inspector
        if (clipboardPanel == null)
        {
            JobQueueUIController jobUI = FindFirstObjectByType<JobQueueUIController>();
            if (jobUI != null) clipboardPanel = jobUI.clipboardPanel;
        }

        if (partsBinPanel == null)
        {
            PartsBinUIController partsUI = FindFirstObjectByType<PartsBinUIController>();
            if (partsUI != null) partsBinPanel = partsUI.partsBinPanel;
        }

        if (summaryPanel == null)
        {
            RepairSummaryUIController summaryUI = FindFirstObjectByType<RepairSummaryUIController>();
            if (summaryUI != null) summaryPanel = summaryUI.summaryPanel;
        }
        
        if (shopPanel == null)
        {
            ShopUIController shopUI = FindFirstObjectByType<ShopUIController>();
            if (shopUI != null) shopPanel = shopUI.shopPanel;
        }
        
        // BULLETPROOF FIX: Wait 1 frame before locking the player so UI scripts have time to hide themselves!
        StartCoroutine(DelayedCursorRefresh());
    }

    private IEnumerator DelayedCursorRefresh()
    {
        yield return null; // Wait exactly 1 frame
        RefreshCursorState();
    }

    public void SetLookingAtWorkbench(bool isLooking)
    {
        if (isLookingAtWorkbench != isLooking)
        {
            isLookingAtWorkbench = isLooking;
            if (!IsInWorkshopMode && interactPromptUI != null)
            {
                interactPromptUI.SetActive(isLookingAtWorkbench);
            }
        }
    }

    void Update()
    {
        if ((clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
            (summaryPanel != null && summaryPanel.activeInHierarchy) ||
            (shopPanel != null && shopPanel.activeInHierarchy))
        {
            return;
        }

        if (isLookingAtWorkbench && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterWorkshopMode();
        }
        else if (IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            bool isHoldingItemInWorkshop = false;
            JobManager jm = FindFirstObjectByType<JobManager>();
            if (jm != null && jm.currentActiveItem != null)
            {
                ItemPickupController pickup = jm.currentActiveItem.GetComponent<ItemPickupController>();
                if (pickup != null && pickup.isPickedUp) 
                {
                    isHoldingItemInWorkshop = true;
                }
            }

            if (!isHoldingItemInWorkshop)
            {
                ExitWorkshopMode();
            }
            else
            {
                Debug.Log("Cannot exit: Put the item back on the table first (Press [Space])");
            }
        }
    }

    private void EnterWorkshopMode()
    {
        IsInWorkshopMode = true;
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        if (playerCamera != null) playerCamera.gameObject.SetActive(false);
        if (workbenchCamera != null) workbenchCamera.gameObject.SetActive(true);

        RefreshCursorState();
        Debug.Log("Entered Workshop Mode. FPC Locked. Cursor Freed.");
    }

    private void ExitWorkshopMode()
    {
    IsInWorkshopMode = false;

    if (partsBinPanel != null && partsBinPanel.activeSelf)
    {
        partsBinPanel.SetActive(false);
    }
    
    // --- PHASE 16.3: SAFEGUARD TOOL CURSOR ---
    // Force unequip any active tools so the giant UI cursor doesn't follow the player around!
    ToolManager tm = FindFirstObjectByType<ToolManager>();
    if (tm != null && tm.isToolModeActive)
    {
        tm.UnequipTool();
    }

    if (workbenchCamera != null) workbenchCamera.gameObject.SetActive(false);
    if (playerCamera != null) playerCamera.gameObject.SetActive(true);
        if (interactPromptUI != null) interactPromptUI.SetActive(isLookingAtWorkbench);

        RefreshCursorState();
        Debug.Log("Exited Workshop Mode. FPC Restored.");
    }

    public void RefreshCursorState()
    {
        bool isAnyUIPanelOpen =
            (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
            (partsBinPanel != null && partsBinPanel.activeInHierarchy) ||
            (summaryPanel != null && summaryPanel.activeInHierarchy) ||
            (shopPanel != null && shopPanel.activeInHierarchy);

        bool shouldFreeCursor = IsInWorkshopMode || isAnyUIPanelOpen;

        if (fpc != null)
        {
            fpc.canMove = !shouldFreeCursor;
            fpc.LockCursor(!shouldFreeCursor);
        }
        else
        {
            Cursor.lockState = shouldFreeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = shouldFreeCursor;
        }
    }
}