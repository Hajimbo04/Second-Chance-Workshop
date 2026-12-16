using UnityEngine; 
using System.Collections;

public class WorkshopViewManager : MonoBehaviour 
{ 
    [Header("View Controls")]
    public KeyCode enterComputerKey = KeyCode.E;
    public KeyCode exitComputerKey = KeyCode.E;
    public KeyCode enterWorkbenchKey = KeyCode.E;
    public KeyCode exitWorkbenchKey = KeyCode.E;

    [Header("Component References")] 
    public FirstPersonController fpc; 
    public Camera playerCamera; 
    public Camera workbenchCamera; 
    public Camera computerCamera;
    public GameObject interactPromptUI;
    public ViewTransitionAudioBridge transitionAudio;

    [Header("UI Overlay Panels (Bug Fixes)")]
    public GameObject clipboardPanel;
    public GameObject partsBinPanel;
    public GameObject summaryPanel;
    public GameObject shopPanel;
    public GameObject winPopupPanel;
    public GameObject losePopupPanel; 

    [Header("Workbench State")]
    public bool isItemOnTable = true;
    public bool IsInWorkshopMode { get; private set; }
    [HideInInspector] public bool isPlayerInWorkbenchZone = false;
    private bool isLookingAtWorkbench = false;
    private Vector3 benchCamTargetPos;
    private Quaternion benchCamTargetRot;

    [Header("Computer State (F8)")]
    public bool IsInComputerMode { get; private set; }
    public int LastComputerExitFrame { get; private set; } = -1;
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
        
        if (workbenchCamera != null) 
        {
            benchCamTargetPos = workbenchCamera.transform.position;
            benchCamTargetRot = workbenchCamera.transform.rotation;
            workbenchCamera.gameObject.SetActive(false);
        }

        if (computerCamera != null)
        {
            compCamTargetPos = computerCamera.transform.position;
            compCamTargetRot = computerCamera.transform.rotation;
            computerCamera.gameObject.SetActive(false);
        }
        
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        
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
        if (winPopupPanel == null)
        {
            WinPopupUI winUI = FindFirstObjectByType<WinPopupUI>();
            if (winUI != null) winPopupPanel = winUI.popupPanel != null ? winUI.popupPanel : winUI.gameObject;
        }
        if (losePopupPanel == null)
        {
            LosePopupUI loseUI = FindFirstObjectByType<LosePopupUI>();
            if (loseUI != null) losePopupPanel = loseUI.popupPanel != null ? loseUI.popupPanel : loseUI.gameObject;
        }
        
        StartCoroutine(DelayedCursorRefresh());
    }

    private IEnumerator DelayedCursorRefresh()
    {
        yield return null;
        RefreshCursorState();
    }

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
        // nothing to toggle here 
    }

    void Update()
    {
        if (IsInComputerMode && !isTransitioning && (Input.GetKeyDown(exitComputerKey) || Input.GetKeyDown(KeyCode.Escape)))
        {
            ComputerOSController os = FindFirstObjectByType<ComputerOSController>();
            if (os != null) os.CloseAndExitComputer();
            else ExitComputerMode();
            return;
        }

        bool isTutorialOpen =
            (TutorialPopupUI.Instance != null && TutorialPopupUI.Instance.IsOpen) ||
            (WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning);

        if (isTransitioning || isTutorialOpen ||
           (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
           (summaryPanel != null && summaryPanel.activeInHierarchy) ||
           (shopPanel != null && shopPanel.activeInHierarchy))
        {
            return;
        }
        
        if (isLookingAtWorkbench && isPlayerInWorkbenchZone && !IsInWorkshopMode && !IsInComputerMode && Input.GetKeyDown(enterWorkbenchKey))
        {
            EnterWorkshopMode();
        }
        else if (IsInWorkshopMode && Input.GetKeyDown(exitWorkbenchKey))
        {
            bool isHoldingItemInWorkshop = false;
            ItemPickupController[] allPickups = FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None);
            foreach (ItemPickupController pickup in allPickups)
            {
                if (pickup != null && pickup.isPickedUp)
                {
                    isHoldingItemInWorkshop = true;
                    break;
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
        
        if (isLookingAtComputer && isPlayerInComputerZone && !IsInComputerMode && !IsInWorkshopMode && Input.GetKeyDown(enterComputerKey))
        {
            EnterComputerMode();
        }
        else if (IsInComputerMode && Input.GetKeyDown(exitComputerKey))
        {
            ExitComputerMode();
        }
    }

    private void EnterWorkshopMode()
    {
        IsInWorkshopMode = true;
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        StartCoroutine(TransitionCamera(workbenchCamera, playerCamera.transform.position, playerCamera.transform.rotation, benchCamTargetPos, benchCamTargetRot, true));
        Debug.Log("Entering Workshop Mode...");
    }

    private void ExitWorkshopMode()
    {
        IsInWorkshopMode = false;
        if (partsBinPanel != null && partsBinPanel.activeSelf) partsBinPanel.SetActive(false);

        DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
        if (drawer != null && drawer.IsOpen)
        {
            drawer.CloseDrawer();
        }
        
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive) tm.UnequipTool();
        if (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HasHeldTool)
        {
            WorkbenchToolController.Instance.PutDownCurrentTool(instant: true);
        }
        
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        StartCoroutine(TransitionCamera(workbenchCamera, benchCamTargetPos, benchCamTargetRot, playerCamera.transform.position, playerCamera.transform.rotation, false));
        Debug.Log("Exiting Workshop Mode...");
    }

    private void EnterComputerMode()
    {
        IsInComputerMode = true;
        if (interactPromptUI != null) interactPromptUI.SetActive(false);
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        StartCoroutine(TransitionCamera(computerCamera, playerCamera.transform.position, playerCamera.transform.rotation, compCamTargetPos, compCamTargetRot, true));
        Debug.Log("Entering Computer OS...");
    }

    public void ExitComputerMode()
    {
        if (!IsInComputerMode) return;
        IsInComputerMode = false;
        LastComputerExitFrame = Time.frameCount;
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        StartCoroutine(TransitionCamera(computerCamera, compCamTargetPos, compCamTargetRot, playerCamera.transform.position, playerCamera.transform.rotation, false));
        Debug.Log("Exiting Computer OS...");
    }

    private IEnumerator TransitionCamera(Camera transitionCam, Vector3 startPos, Quaternion startRot, Vector3 endPos, Quaternion endRot, bool isEntering)
    {
        isTransitioning = true;
        RefreshCursorState(); 
        
        transitionCam.transform.position = startPos;
        transitionCam.transform.rotation = startRot;
        
        playerCamera.gameObject.SetActive(false);
        transitionCam.gameObject.SetActive(true);

        if (isEntering && fpc != null)
        {
            fpc.SetPlayerMeshVisible(false);
        }

        float t = 0;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * transitionSpeed;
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
            (shopPanel != null && shopPanel.activeInHierarchy) ||
            (winPopupPanel != null && winPopupPanel.activeInHierarchy) ||
            (losePopupPanel != null && losePopupPanel.activeInHierarchy) ||
            (TutorialPopupUI.Instance != null && TutorialPopupUI.Instance.IsOpen);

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