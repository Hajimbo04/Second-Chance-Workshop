using UnityEngine; 
using System.Collections;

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

    [Header("State Check")]
    public bool isItemOnTable = true;
    public bool IsInWorkshopMode { get; private set; }
    private bool isLookingAtWorkbench = false;
    
    [HideInInspector] public bool isPlayerInWorkbenchZone = false;
    private bool isTransitioning = false;
    public float transitionSpeed = 3f;
    private Vector3 benchCamTargetPos;
    private Quaternion benchCamTargetRot;

    void Start()
    {
        IsInWorkshopMode = false;
        if (fpc == null) fpc = FindFirstObjectByType<FirstPersonController>();
        if (playerCamera == null && fpc != null) playerCamera = fpc.playerCamera;
        if (workbenchCamera != null) 
        {
            benchCamTargetPos = workbenchCamera.transform.position;
            benchCamTargetRot = workbenchCamera.transform.rotation;
            workbenchCamera.gameObject.SetActive(false);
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

    public void SetLookingAtWorkbench(bool isLooking)
    {
        isLookingAtWorkbench = isLooking;
        UpdateInteractPrompt();
    }

    private void UpdateInteractPrompt()
    {
        if (!IsInWorkshopMode && interactPromptUI != null)
        {
            interactPromptUI.SetActive(isLookingAtWorkbench && isPlayerInWorkbenchZone);
        }
    }

    void Update()
    {
        if (isTransitioning || 
           (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
           (summaryPanel != null && summaryPanel.activeInHierarchy) ||
           (shopPanel != null && shopPanel.activeInHierarchy))
        {
            return;
        }
        if (isLookingAtWorkbench && isPlayerInWorkbenchZone && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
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
        StartCoroutine(TransitionToWorkbench());
        Debug.Log("Entering Workshop Mode...");
    }

    private void ExitWorkshopMode()
    {
        IsInWorkshopMode = false;
        if (partsBinPanel != null && partsBinPanel.activeSelf)
        {
            partsBinPanel.SetActive(false);
        }
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive)
        {
            tm.UnequipTool();
        }
        StartCoroutine(TransitionToPlayer());
        Debug.Log("Exiting Workshop Mode...");
    }

    private IEnumerator TransitionToWorkbench()
    {
        isTransitioning = true;
        RefreshCursorState();
        workbenchCamera.transform.position = playerCamera.transform.position;
        workbenchCamera.transform.rotation = playerCamera.transform.rotation;
        playerCamera.gameObject.SetActive(false);
        workbenchCamera.gameObject.SetActive(true);
        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime * transitionSpeed;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            workbenchCamera.transform.position = Vector3.Lerp(playerCamera.transform.position, benchCamTargetPos, smoothT);
            workbenchCamera.transform.rotation = Quaternion.Lerp(playerCamera.transform.rotation, benchCamTargetRot, smoothT);
            yield return null;
        }
        workbenchCamera.transform.position = benchCamTargetPos;
        workbenchCamera.transform.rotation = benchCamTargetRot;
        isTransitioning = false;
        RefreshCursorState();
    }

    private IEnumerator TransitionToPlayer()
    {
        isTransitioning = true;
        RefreshCursorState();
        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime * transitionSpeed;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            workbenchCamera.transform.position = Vector3.Lerp(benchCamTargetPos, playerCamera.transform.position, smoothT);
            workbenchCamera.transform.rotation = Quaternion.Lerp(benchCamTargetRot, playerCamera.transform.rotation, smoothT);
            yield return null;
        }
        workbenchCamera.gameObject.SetActive(false);
        playerCamera.gameObject.SetActive(true);
        UpdateInteractPrompt();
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

        bool shouldFreeCursor = IsInWorkshopMode || isAnyUIPanelOpen;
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