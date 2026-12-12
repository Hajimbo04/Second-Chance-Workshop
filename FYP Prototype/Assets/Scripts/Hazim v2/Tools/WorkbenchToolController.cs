using System;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// Manages picking up, holding, animating, and putting down physical 3D tools
/// (4 screwdrivers, cleaning cloth, spray paint can) on the workbench surface.
/// Runs before ItemPickupController (-10) so pressing Space puts down the held tool first,
/// then puts down the inspected appliance on the next press.
/// </summary>
[DefaultExecutionOrder(-20)]
public class WorkbenchToolController : MonoBehaviour
{
    public static WorkbenchToolController Instance { get; private set; }

    [Header("Controls")]
    [Tooltip("Keybind to put down the currently held 3D workbench tool (Space puts down tool first, then appliance).")]
    public KeyCode putDownToolKey = KeyCode.Space;

    [Header("References (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    public ToolManager toolManager;
    public SaveManager saveManager;

    [Header("Optional Feedback UI")]
    [Tooltip("Optional TMP_Text to briefly display held tool name or 'Spray Paint locked (Level 2)' messages.")]
    public TMP_Text feedbackText;
    [Tooltip("If false, hides routine 'Equipped: ...' messages (redundant with Module 2 Dynamic Control Strip) while keeping lock warnings.")]
    public bool showEquipFeedback = false;
    public float feedbackDisplaySeconds = 2.5f;

    public WorkbenchPhysicalTool HeldTool => heldTool;
    public bool HasHeldTool => heldTool != null;
    public ScrewdriverType ActiveScrewdriverType =>
        (heldTool != null && heldTool.toolKind == WorkbenchToolKind.Screwdriver)
            ? heldTool.screwdriverType
            : ScrewdriverType.None;

    public int LastToolPickedUpFrame { get; private set; } = -1;
    public int LastToolPutDownFrame { get; private set; } = -1;

    public static event Action<WorkbenchPhysicalTool> OnToolPickedUp;
    public static event Action<WorkbenchPhysicalTool> OnToolPutDown;
    public static event Action<WorkbenchPhysicalTool, string> OnToolLockedFeedback;

    private WorkbenchPhysicalTool heldTool;
    private float feedbackTimer = 0f;
    private bool wasInWorkshopMode = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }
    }

    private void OnEnable()
    {
        SaveManager.OnWorkshopLevelUp += HandleLevelUp;
    }

    private void OnDisable()
    {
        SaveManager.OnWorkshopLevelUp -= HandleLevelUp;
        PutDownCurrentTool(instant: true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (feedbackText != null)
        {
            feedbackText.text = "";
            feedbackText.gameObject.SetActive(false);
        }
        RefreshAllToolLockVisuals();
    }

    private void HandleLevelUp(int newLevel, string tier)
    {
        RefreshAllToolLockVisuals();
    }

    public void RefreshAllToolLockVisuals()
    {
        foreach (WorkbenchPhysicalTool tool in FindObjectsByType<WorkbenchPhysicalTool>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tool != null) tool.RefreshLockVisual(saveManager);
        }
    }

    public bool HasPhysicalScrewdriver(ScrewdriverType required)
    {
        return heldTool != null &&
               heldTool.toolKind == WorkbenchToolKind.Screwdriver &&
               required != ScrewdriverType.None &&
               heldTool.screwdriverType == required;
    }

    private Camera GetWorkbenchCamera()
    {
        if (viewManager != null && viewManager.workbenchCamera != null && viewManager.workbenchCamera.isActiveAndEnabled)
            return viewManager.workbenchCamera;
        return Camera.main;
    }

    private void Update()
    {
        UpdateFeedbackTimer();

        bool inWorkshop = viewManager != null && viewManager.IsInWorkshopMode && !viewManager.IsTransitioning;
        if (!inWorkshop)
        {
            if (wasInWorkshopMode && heldTool != null)
            {
                PutDownCurrentTool(instant: true);
            }
            wasInWorkshopMode = false;
            return;
        }
        wasInWorkshopMode = true;

        if (WorkbenchTutorialDevice.Instance != null)
        {
            if (WorkbenchTutorialDevice.Instance.LastActionFrame == Time.frameCount)
                return;

            if (WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning)
            {
                if (Input.GetMouseButtonDown(0) &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    TryClickWorkbenchTool(closeTutorialOnHit: true);
                }
                return;
            }
        }

        // Priority 1: Spacebar puts down held 3D tool BEFORE ItemPickupController puts down the inspected appliance
        if (heldTool != null && Input.GetKeyDown(putDownToolKey))
        {
            PutDownCurrentTool(instant: false);
            return;
        }

        // Priority 2: Left-click a physical 3D tool sitting on the workbench surface
        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            TryClickWorkbenchTool();
        }
    }

    private void LateUpdate()
    {
        if (heldTool == null) return;

        // Freeze the 3D Spray Paint Can at its last cursor position while the color picker row is open
        if (heldTool.toolKind == WorkbenchToolKind.SprayPaint &&
            PaintColorWheelUI.Instance != null &&
            PaintColorWheelUI.Instance.IsOpen)
        {
            return;
        }

        Camera cam = GetWorkbenchCamera();
        if (cam == null) return;

        // If holding a screwdriver and actively screwing/unscrewing a bolt, snap & spin on the bolt head!
        if (heldTool.toolKind == WorkbenchToolKind.Screwdriver)
        {
            DisassemblyController activeDisasm = FindActivelyHoldingDisassembly();
            if (activeDisasm != null && activeDisasm.ActiveHoldBolt != null)
            {
                heldTool.UpdateBoltScrewingPose(
                    activeDisasm.ActiveHoldBolt.transform,
                    activeDisasm.GetActiveBoltUnscrewDirection(),
                    activeDisasm.EffectiveScrewRotationSpeed,
                    activeDisasm.isReassemblingBolts);
                return;
            }
        }

        // Otherwise smoothly follow the mouse cursor in 3D space
        heldTool.UpdateCursorFollow(cam);
    }

    private void TryClickWorkbenchTool(bool closeTutorialOnHit = false)
    {
        Camera cam = GetWorkbenchCamera();
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (hits == null || hits.Length == 0) return;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            WorkbenchPhysicalTool clickedTool = hit.collider.GetComponentInParent<WorkbenchPhysicalTool>();
            if (clickedTool != null && clickedTool != heldTool)
            {
                if (closeTutorialOnHit && WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning)
                {
                    WorkbenchTutorialDevice.Instance.Close();
                }
                TryPickUpTool(clickedTool);
                return;
            }
        }
    }

    public bool TryPickUpTool(WorkbenchPhysicalTool tool)
    {
        if (tool == null) return false;

        // Level 2 XP gate for Spray Paint (hazim_answer.md #7)
        if (tool.toolKind == WorkbenchToolKind.SprayPaint)
        {
            if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
            if (saveManager != null && !saveManager.IsToolUnlocked(2))
            {
                string lockMsg = "Spray Paint is locked! Reach Workshop Level 2 (XP) to unlock.";
                ShowFeedback(lockMsg);
                Debug.Log($"[Workbench Tools] {lockMsg}");
                tool.onLockedClick?.Invoke();
                OnToolLockedFeedback?.Invoke(tool, lockMsg);
                LastToolPickedUpFrame = Time.frameCount;
                return false;
            }
        }

        // Swap out any previously held tool cleanly
        if (heldTool != null && heldTool != tool)
        {
            PutDownCurrentTool(instant: false, suppressFrameStamp: true);
        }

        heldTool = tool;
        heldTool.OnPickedUp();
        LastToolPickedUpFrame = Time.frameCount;

        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();

        if (tool.toolKind == WorkbenchToolKind.Screwdriver)
        {
            if (toolManager != null && toolManager.isToolModeActive)
            {
                toolManager.UnequipTool(notifyPhysicalController: false);
            }
            if (PlayerToolInventory.Instance != null)
            {
                PlayerToolInventory.Instance.UnequipScrewdriver();
            }
        }
        else if (tool.toolKind == WorkbenchToolKind.CleaningCloth)
        {
            if (toolManager != null) toolManager.EquipPhysicalTool(1);
        }
        else if (tool.toolKind == WorkbenchToolKind.SprayPaint)
        {
            if (toolManager != null) toolManager.EquipPhysicalTool(2);
        }

        if (showEquipFeedback)
        {
            ShowFeedback($"Equipped: {tool.GetDisplayName()} (Press [{putDownToolKey}] to put down)");
        }
        Debug.Log($"[Workbench Tools] Picked up 3D tool: {tool.GetDisplayName()}");
        OnToolPickedUp?.Invoke(tool);
        return true;
    }

    public void PutDownCurrentTool(bool instant = false, bool suppressFrameStamp = false)
    {
        if (heldTool == null) return;

        WorkbenchPhysicalTool released = heldTool;
        heldTool = null;

        if (!suppressFrameStamp)
        {
            LastToolPutDownFrame = Time.frameCount;
        }

        if (toolManager != null && toolManager.isToolModeActive &&
            (released.toolKind == WorkbenchToolKind.CleaningCloth || released.toolKind == WorkbenchToolKind.SprayPaint))
        {
            toolManager.UnequipTool(notifyPhysicalController: false);
        }

        released.ReturnToDock(instant);
        OnToolPutDown?.Invoke(released);
    }

    /// <summary>
    /// Called when SurfaceCleaning or SurfacePainting auto-unequips ToolManager at 100% completion.
    /// </summary>
    public void NotifyToolManagerUnequipped()
    {
        if (heldTool != null && (heldTool.toolKind == WorkbenchToolKind.CleaningCloth || heldTool.toolKind == WorkbenchToolKind.SprayPaint))
        {
            PutDownCurrentTool(instant: false, suppressFrameStamp: true);
        }
    }

    private DisassemblyController FindActivelyHoldingDisassembly()
    {
        if (toolManager != null && toolManager.itemController != null)
        {
            DisassemblyController dc = toolManager.itemController.GetComponent<DisassemblyController>();
            if (dc != null && dc.IsHoldingBolt) return dc;
        }

        foreach (DisassemblyController dc in FindObjectsByType<DisassemblyController>(FindObjectsSortMode.None))
        {
            if (dc != null && dc.IsHoldingBolt) return dc;
        }
        return null;
    }

    public void ShowFeedback(string message)
    {
        if (feedbackText == null) return;
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);
        feedbackTimer = feedbackDisplaySeconds;
    }

    private void UpdateFeedbackTimer()
    {
        if (feedbackTimer <= 0f) return;
        feedbackTimer -= Time.unscaledDeltaTime;
        if (feedbackTimer <= 0f && feedbackText != null)
        {
            feedbackText.text = "";
            feedbackText.gameObject.SetActive(false);
        }
    }
}
