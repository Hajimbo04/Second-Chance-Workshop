using UnityEngine; 
using System.Collections;

public class WorkshopViewManager : MonoBehaviour 
{ 
    [Header("Component References")] 
    public FirstPersonController fpc; 
    public Camera playerCamera; 
    public Camera workbenchCamera; 
    public Camera computerCamera; // F8: New PC Camera
    public GameObject interactPromptUI;

    [Header("UI Overlay Panels (Bug Fixes)")]
    public GameObject clipboardPanel;
    public GameObject partsBinPanel;
    public GameObject summaryPanel;
    public GameObject shopPanel; 

    [Header("Workbench State")]
    public bool isItemOnTable = true;
    public bool IsInWorkshopMode { get; private set; }
    [HideInInspector] public bool isPlayerInWorkbenchZone = false;
    private bool isLookingAtWorkbench = false;
    private Vector3 benchCamTargetPos;
    private Quaternion benchCamTargetRot;

    [Header("Computer State (F8)")]
    public bool IsInComputerMode { get; private set; }
    [HideInInspector] public bool isPlayerInComputerZone = false;
    private bool isLookingAtComputer = false;
    private Vector3 compCamTargetPos;
    private Quaternion compCamTargetRot;

    [Header("Transition Settings")]
    public float transitionSpeed = 3f;
    private bool isTransitioning = false;
    public bool IsTransitioning => isTransitioning;

    void Start()
    {
        IsInWorkshopMode = false;
        IsInComputerMode = false;
        
        if (fpc == null) fpc = FindFirstObjectByType<FirstPersonController>();
        if (playerCamera == null && fpc != null) playerCamera = fpc.playerCamera;
        
        // Save Workbench Camera Position
        if (workbenchCamera != null) 
        {
            benchCamTargetPos = workbenchCamera.transform.position;
            benchCamTargetRot = workbenchCamera.transform.rotation;
            workbenchCamera.gameObject.SetActive(false);
        }

        // Save Computer Camera Position
        if (computerCamera != null)
        {
            compCamTargetPos = computerCamera.transform.position;
            compCamTargetRot = computerCamera.transform.rotation;
            computerCamera.gameObject.SetActive(false);
        }
        
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        
        // Auto-assign UI Panels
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
        
        StartCoroutine(DelayedCursorRefresh());
    }

    private IEnumerator DelayedCursorRefresh()
    {
        yield return null;
        RefreshCursorState();
    }

    // --- ZONE & LOOK SETTERS ---
    public void SetPlayerInZone(bool inZone)
    {
        isPlayerInWorkbenchZone = inZone;
        UpdateInteractPrompt();
    }

    public void SetPlayerInComputerZone(bool inZone)
    {
        isPlayerInComputerZone = inZone;
        UpdateInteractPrompt();
    }

    public void SetLookingAtWorkbench(bool isLooking)
    {
        isLookingAtWorkbench = isLooking;
        UpdateInteractPrompt();
    }

    public void SetLookingAtComputer(bool isLooking)
    {
        isLookingAtComputer = isLooking;
        UpdateInteractPrompt();
    }

    private void UpdateInteractPrompt()
    {
        // Prompt visibility is now owned by FPCRaycaster (single prompt object), so nothing to toggle here.
    }

    void Update()
    {
        // QoL: E exits computer view even while an app panel (job board / shop) is open
        if (IsInComputerMode && !isTransitioning && Input.GetKeyDown(KeyCode.E))
        {
            ComputerOSController os = FindFirstObjectByType<ComputerOSController>();
            if (os != null) os.CloseAndExitComputer();
            else ExitComputerMode();
            return;
        }

        // Block interaction if panels are open OR if camera is currently animating
        if (isTransitioning || 
           (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
           (summaryPanel != null && summaryPanel.activeInHierarchy) ||
           (shopPanel != null && shopPanel.activeInHierarchy))
        {
            return;
        }
        
        // Handle Workbench Interaction
        if (isLookingAtWorkbench && isPlayerInWorkbenchZone && !IsInWorkshopMode && !IsInComputerMode && Input.GetKeyDown(KeyCode.E))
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
        
        // Handle Computer Interaction (F8)
        if (isLookingAtComputer && isPlayerInComputerZone && !IsInComputerMode && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterComputerMode();
        }
        else if (IsInComputerMode && Input.GetKeyDown(KeyCode.E))
        {
            ExitComputerMode();
        }
    }

    // --- WORKBENCH LOGIC ---
    private void EnterWorkshopMode()
    {
        IsInWorkshopMode = true;
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        StartCoroutine(TransitionCamera(workbenchCamera, playerCamera.transform.position, playerCamera.transform.rotation, benchCamTargetPos, benchCamTargetRot, true));
        Debug.Log("Entering Workshop Mode...");
    }

    private void ExitWorkshopMode()
    {
        IsInWorkshopMode = false;
        if (partsBinPanel != null && partsBinPanel.activeSelf) partsBinPanel.SetActive(false);
        
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive) tm.UnequipTool();
        
        StartCoroutine(TransitionCamera(workbenchCamera, benchCamTargetPos, benchCamTargetRot, playerCamera.transform.position, playerCamera.transform.rotation, false));
        Debug.Log("Exiting Workshop Mode...");
    }

    // --- COMPUTER LOGIC (F8) ---
    private void EnterComputerMode()
    {
        IsInComputerMode = true;
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        StartCoroutine(TransitionCamera(computerCamera, playerCamera.transform.position, playerCamera.transform.rotation, compCamTargetPos, compCamTargetRot, true));
        Debug.Log("Entering Computer OS...");
    }

    public void ExitComputerMode()
    {
        if (!IsInComputerMode) return;
        IsInComputerMode = false;
        StartCoroutine(TransitionCamera(computerCamera, compCamTargetPos, compCamTargetRot, playerCamera.transform.position, playerCamera.transform.rotation, false));
        Debug.Log("Exiting Computer OS...");
    }

    // --- UNIFIED CAMERA TRANSITION ---
    private IEnumerator TransitionCamera(Camera transitionCam, Vector3 startPos, Quaternion startRot, Vector3 endPos, Quaternion endRot, bool isEntering)
    {
        isTransitioning = true;
        RefreshCursorState(); 
        
        transitionCam.transform.position = startPos;
        transitionCam.transform.rotation = startRot;
        
        playerCamera.gameObject.SetActive(false);
        transitionCam.gameObject.SetActive(true);

        // Bug A37: Disable player mesh renderer when entering workbench or computer view
        if (isEntering && fpc != null)
        {
            fpc.SetPlayerMeshVisible(false);
        }

        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime * transitionSpeed;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            
            transitionCam.transform.position = Vector3.Lerp(startPos, endPos, smoothT);
            transitionCam.transform.rotation = Quaternion.Lerp(startRot, endRot, smoothT);
            
            yield return null;
        }

        transitionCam.transform.position = endPos;
        transitionCam.transform.rotation = endRot;
        
        if (!isEntering)
        {
            transitionCam.gameObject.SetActive(false);
            playerCamera.gameObject.SetActive(true);
            UpdateInteractPrompt();

            // Bug A37: Re-enable player mesh renderer when exiting workbench or computer view back to FPC
            if (fpc != null)
            {
                fpc.SetPlayerMeshVisible(true);
            }
        }
        
        isTransitioning = false;
        RefreshCursorState(); 
    }

    public void RefreshCursorState()
    {
        bool isAnyUIPanelOpen =
            (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
            (partsBinPanel != null && partsBinPanel.activeInHierarchy) ||
            (summaryPanel != null && summaryPanel.activeInHierarchy) ||
            (shopPanel != null && shopPanel.activeInHierarchy);

        // F8: Unlock cursor if in Computer Mode
        bool shouldFreeCursor = IsInWorkshopMode || IsInComputerMode || isAnyUIPanelOpen;
        
        if (fpc != null)
        {
            fpc.canMove = !shouldFreeCursor && !isTransitioning; 
            fpc.LockCursor(!shouldFreeCursor);
        }
        else
        {
            Cursor.lockState = shouldFreeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = shouldFreeCursor;
        }
    }
}