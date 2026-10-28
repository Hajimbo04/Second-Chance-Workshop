using UnityEngine; 
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

public class WorkshopViewManager : MonoBehaviour 
{ 
    [Header("Click & Raycast Debugger (Press F3 in Play Mode)")]
    [Tooltip("Shows a live HUD box and logs to the Console every UI element and 3D collider under your mouse cursor.")]
    public bool showClickDebugger = true;
    public KeyCode toggleDebuggerKey = KeyCode.F3;
    private string lastClickDebugSummary = "(No click recorded yet)";
    private GUIStyle debugBoxStyle;
    private GUIStyle debugTextStyle; 
    [Header("Component References")] 
    public FirstPersonController fpc; 
    public Camera playerCamera; 
    public Camera workbenchCamera; 
    public Camera computerCamera;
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
        // Prompt visibility is now owned by FPCRaycaster (single prompt object), so nothing to toggle here.
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleDebuggerKey))
        {
            showClickDebugger = !showClickDebugger;
            Debug.Log($"[Click Debugger] Toggled {(showClickDebugger ? "ON" : "OFF")} (Press {toggleDebuggerKey} to toggle).");
        }

        if (showClickDebugger && IsInWorkshopMode)
        {
            UpdateClickDebugger();
        }

        if (IsInComputerMode && !isTransitioning && Input.GetKeyDown(KeyCode.E))
        {
            ComputerOSController os = FindFirstObjectByType<ComputerOSController>();
            if (os != null) os.CloseAndExitComputer();
            else ExitComputerMode();
            return;
        }

        if (isTransitioning || 
           (clipboardPanel != null && clipboardPanel.activeInHierarchy) ||
           (summaryPanel != null && summaryPanel.activeInHierarchy) ||
           (shopPanel != null && shopPanel.activeInHierarchy))
        {
            return;
        }
        
        if (isLookingAtWorkbench && isPlayerInWorkbenchZone && !IsInWorkshopMode && !IsInComputerMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterWorkshopMode();
        }
        else if (IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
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
        
        if (isLookingAtComputer && isPlayerInComputerZone && !IsInComputerMode && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterComputerMode();
        }
        else if (IsInComputerMode && Input.GetKeyDown(KeyCode.E))
        {
            ExitComputerMode();
        }
    }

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

    private void UpdateClickDebugger()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        if (hits.Length > 0)
        {
            Debug.DrawLine(ray.origin, hits[0].point, Color.green, 0f, false);
        }
        else
        {
            Debug.DrawRay(ray.origin, ray.direction * 10f, Color.red, 0f, false);
        }

        if (Input.GetMouseButtonDown(0))
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"<b>[Click Debugger] Left-Click at Screen {Input.mousePosition}</b>");

            // Check UI hits
            if (EventSystem.current != null)
            {
                PointerEventData ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                List<RaycastResult> uiResults = new List<RaycastResult>();
                EventSystem.current.RaycastAll(ped, uiResults);
                if (uiResults.Count > 0)
                {
                    sb.AppendLine($"  <color=#FF9900>UI Blocking ({uiResults.Count} hit):</color> Top = '{uiResults[0].gameObject.name}' (Canvas: {uiResults[0].module})");
                }
                else
                {
                    sb.AppendLine("  UI Blocking: None");
                }
            }

            // Check 3D Physics hits
            if (hits.Length == 0)
            {
                sb.AppendLine("  <color=#FF5555>3D Colliders Hit: NONE</color>");
            }
            else
            {
                sb.AppendLine($"  3D Colliders Hit ({hits.Length} sorted closest -> farthest):");
                for (int i = 0; i < Mathf.Min(hits.Length, 8); i++)
                {
                    Collider c = hits[i].collider;
                    if (c == null) continue;
                    string parentName = c.transform.parent != null ? c.transform.parent.name : "ROOT";
                    string layerName = LayerMask.LayerToName(c.gameObject.layer);
                    sb.AppendLine($"    #{i + 1}: <b>{c.gameObject.name}</b> (Parent: {parentName} | Tag: {c.tag} | Layer: {layerName} | Trigger: {c.isTrigger} | Dist: {hits[i].distance:F3}m | Type: {c.GetType().Name})");
                }
            }

            lastClickDebugSummary = sb.ToString();
            Debug.Log(lastClickDebugSummary);
        }
    }

    private void OnGUI()
    {
        if (!showClickDebugger || !IsInWorkshopMode) return;

        if (debugBoxStyle == null)
        {
            debugBoxStyle = new GUIStyle(GUI.skin.box);
            Texture2D bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.82f));
            bg.Apply();
            debugBoxStyle.normal.background = bg;
        }
        if (debugTextStyle == null)
        {
            debugTextStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = 12,
                wordWrap = true
            };
            debugTextStyle.normal.textColor = Color.white;
        }

        StringBuilder live = new StringBuilder();
        live.AppendLine($"<b>WORKBENCH CLICK DEBUGGER (Press [{toggleDebuggerKey}] to hide)</b>");

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            PointerEventData ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
            List<RaycastResult> uiResults = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, uiResults);
            string topUi = uiResults.Count > 0 ? uiResults[0].gameObject.name : "Unknown UI";
            live.AppendLine($"<color=#FF9900>CURSOR OVER UI: '{topUi}' (Blocks 3D clicks!)</color>");
        }
        else
        {
            live.AppendLine("<color=#66FF66>UI Clear (3D Raycast Active)</color>");
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            live.AppendLine($"<b>Live Cursor 3D Hits ({hits.Length}):</b>");
            if (hits.Length == 0)
            {
                live.AppendLine("  <color=#FF6666>(Nothing under cursor)</color>");
            }
            else
            {
                for (int i = 0; i < Mathf.Min(hits.Length, 6); i++)
                {
                    Collider c = hits[i].collider;
                    if (c == null) continue;
                    string parentName = c.transform.parent != null ? c.transform.parent.name : "ROOT";
                    string layerName = LayerMask.LayerToName(c.gameObject.layer);
                    string color = i == 0 ? "#00FFFF" : "#CCCCCC";
                    live.AppendLine($"  <color={color}>#{i + 1}: {c.gameObject.name} (Parent: {parentName} | Tag: {c.tag} | Layer: {layerName} | Dist: {hits[i].distance:F2}m)</color>");
                }
            }
        }

        live.AppendLine();
        live.AppendLine(lastClickDebugSummary);

        Rect boxRect = new Rect(12f, 12f, 640f, 290f);
        GUI.Box(boxRect, GUIContent.none, debugBoxStyle);
        GUI.Label(new Rect(boxRect.x + 10f, boxRect.y + 8f, boxRect.width - 20f, boxRect.height - 16f), live.ToString(), debugTextStyle);
    }
}