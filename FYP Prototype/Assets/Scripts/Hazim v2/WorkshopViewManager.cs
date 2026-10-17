using UnityEngine;

public class WorkshopViewManager : MonoBehaviour
{
    [Header("Component References")]
    public FirstPersonController fpc;
    public Camera playerCamera;
    public Camera workbenchCamera;
    public GameObject interactPromptUI;

    [Header("UI Overlay Panels (Phase 10.1 - Bug #1 Fix)")]
    [Tooltip("Auto-populated at Start if left empty. Used to keep cursor unlocked whenever any UI is open.")]
    public GameObject clipboardPanel;
    public GameObject partsBinPanel;
    public GameObject summaryPanel;
    public GameObject shopPanel; // Reserved for Phase 12.2 Shop UI

    [Header("Phase 2 State Check")]
    public bool isItemOnTable = true;
    public bool IsInWorkshopMode { get; private set; }
    private bool isLookingAtWorkbench = false;

    void Start()
    {
        IsInWorkshopMode = false;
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
        // Prevent pressing 'E' to toggle the workbench while the Clipboard or Summary overlay is open
        if ((clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
            (summaryPanel != null && summaryPanel.activeInHierarchy))
        {
            return;
        }

        if (isLookingAtWorkbench && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterWorkshopMode();
        }
        else if (IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            // --- BUG FIX: Bulletproof Exit Check ---
            // Explicitly check if an item is floating in inspection mode!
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

        // Close the Parts Bin panel if the player exits the workbench while it is open
        if (partsBinPanel != null && partsBinPanel.activeSelf)
        {
            partsBinPanel.SetActive(false);
        }

        if (workbenchCamera != null) workbenchCamera.gameObject.SetActive(false);
        if (playerCamera != null) playerCamera.gameObject.SetActive(true);
        if (interactPromptUI != null) interactPromptUI.SetActive(isLookingAtWorkbench);

        RefreshCursorState();
        Debug.Log("Exited Workshop Mode. FPC Restored.");
    }

    /// <summary>
    /// Phase 10.1 (Fixes Bug #1): Centralizes cursor and FPC movement lock logic.
    /// Ensures the mouse cursor stays unlocked and visible if the player is in Workshop Mode
    /// OR if any UI panel (Clipboard, Parts Bin, Summary, Shop) is currently open.
    /// </summary>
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
            // Only allow walking & mouse-look when NOT in Workshop Mode and NO UI panel is open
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