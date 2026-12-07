using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RepairSummaryUIController : MonoBehaviour 
{ 
    [Header("System References")] 
    public JobManager jobManager; 
    public EcoLedgerManager ecoLedger; 
    public SaveManager saveManager; 
    public WorkshopViewManager viewManager;

    [Header("Delivery Trigger")]
    [Tooltip("Allow keyboard hotkey to deliver a completed job on the table. (Disabled for F44 tray-only delivery).")]
    public bool enableDeliveryHotkey = false;
    public KeyCode deliverJobHotkey = KeyCode.None;

    [Header("Summary UI References")]
    public GameObject summaryPanel;
    [Tooltip("Optional UISlidePanel animation script on summaryPanel.")]
    public UISlidePanel slidePanel;
    public TMP_Text itemNameText;
    public TMP_Text repairQualityText;
    [Tooltip("Deprecated/Unused: Time taken text removed per bug a50.")] public TMP_Text timeTakenText;
    public TMP_Text ecoPointsText;
    public TMP_Text cashEarnedText;
    public Button completeButton;

    [Header("Progression Settings")]
    public int xpRewardPerRepair = 100;
    public int totalEcoPoints = 0;
    public int lastEarnedEcoPoints = 0;

    [Header("Feature 37: Incomplete Job Penalties")]
    [Tooltip("Financial deduction applied when delivering an incomplete job.")]
    public int incompleteJobCashPenalty = 25;
    [Tooltip("Eco-Point deduction applied when delivering an incomplete job.")]
    public int incompleteJobEcoPenalty = 50;

    [Header("Shift Timer Link Settings")]
    [Tooltip("If true, the summary screen is delayed until the shift countdown timer reaches 0.")]
    public bool showSummaryOnlyOnShiftEnd = true;

    // Delivery & Grading state tracked for ShiftTimerManager
    public bool HasDeliveredJobOnTray { get; private set; } = false;
    public bool IsGradeF { get; private set; } = false;
    public string RecordedGrade { get; private set; } = "";
    public float RecordedQualityPercent { get; private set; } = 0f;
    private bool hasPreparedSummary = false;

    private GameObject trackedItem;
    private ItemStateManager trackedState;
    private ItemPickupController trackedPickup;
    private SurfaceCleaning trackedCleaning;
    private SurfacePainting trackedPainting;
    private float jobStartTime;
    private bool hasLoggedReadyToDeliver = false;
    private bool hasShownSummaryForCurrentItem = false;
    
    private GameObject pendingDeliveryItem;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (slidePanel == null && summaryPanel != null) slidePanel = summaryPanel.GetComponent<UISlidePanel>();
        
        if (slidePanel != null) slidePanel.gameObject.SetActive(false);
        else if (summaryPanel != null) summaryPanel.SetActive(false);
        if (timeTakenText != null) timeTakenText.gameObject.SetActive(false);
        
        if (completeButton != null)
        {
            completeButton.onClick.AddListener(OnCompleteJobClicked);
        }
    }

    void Update()
    {
        if (jobManager == null) return;
        
        if (hasShownSummaryForCurrentItem) return;

        if (jobManager.currentActiveItem != trackedItem)
        {
            BindToNewItem(jobManager.currentActiveItem);
        }
        
        if (trackedItem != null && !hasShownSummaryForCurrentItem)
        {
            CheckForDeliveryReadiness();
        }
    }

    private void BindToNewItem(GameObject newItem)
    {
        trackedItem = newItem;
        hasLoggedReadyToDeliver = false;
        hasShownSummaryForCurrentItem = false;
        
        if (slidePanel != null) slidePanel.gameObject.SetActive(false);
        else if (summaryPanel != null) summaryPanel.SetActive(false);
        if (timeTakenText != null) timeTakenText.gameObject.SetActive(false);
        
        if (trackedItem != null)
        {
            jobStartTime = Time.time;
            trackedState = trackedItem.GetComponent<ItemStateManager>();
            trackedPickup = trackedItem.GetComponent<ItemPickupController>();
            trackedCleaning = trackedItem.GetComponent<SurfaceCleaning>();
            trackedPainting = trackedItem.GetComponent<SurfacePainting>();
        }
        else
        {
            trackedState = null;
            trackedPickup = null;
            trackedCleaning = null;
            trackedPainting = null;
        }
    }

    private void CheckForDeliveryReadiness()
    {
        if (trackedState == null || trackedPickup == null) return;
        
        bool isFullyReassembled = trackedState.currentState == ItemState.Completed;
        bool isPlacedOnTable = !trackedPickup.isPickedUp;
        bool isReadyToDeliver = isFullyReassembled && isPlacedOnTable && trackedPickup.isCustomerItem;
        
        if (isReadyToDeliver)
        {
            if (!hasLoggedReadyToDeliver)
            {
                hasLoggedReadyToDeliver = true;
                Debug.Log("[Job Delivery] Item ready! Drop it on the delivery tray to complete the job.");
            }
            
            if (enableDeliveryHotkey && deliverJobHotkey != KeyCode.None && Input.GetKeyDown(deliverJobHotkey))
            {
                TriggerCompleteAndDeliverJob();
            }
        }
        else
        {
            hasLoggedReadyToDeliver = false;
        }
    }

    public void TriggerCompleteAndDeliverJob()
    {
        if (hasShownSummaryForCurrentItem || trackedState == null) return;
        
        if (trackedState.currentState != ItemState.Completed)
        {
            Debug.LogWarning("[Job Delivery] Cannot deliver yet! Screw all bolts back in first.");
            return;
        }
        
        if (trackedPickup != null && trackedPickup.isPickedUp)
        {
            Debug.LogWarning("[Job Delivery] Put the item back on the table first before delivering!");
            return;
        }
        
        hasShownSummaryForCurrentItem = true;
        
        bool isSprayPaintUnlocked = (saveManager == null) || saveManager.IsToolUnlocked(2);
        ShowSummaryScreen(isSprayPaintUnlocked);
    }

    /// <summary>
    /// Evaluates and completes an exterior delivery at a ShopDeliveryPoint (Level 2).
    /// Allows delivering partially repaired items with proportionally reduced cash, XP, and eco rewards.
    /// </summary>
    public bool EvaluateExteriorDelivery(
        GameObject deliveredItem,
        ItemData itemData,
        out int cashEarned,
        out int xpEarned,
        out float qualityPercent,
        out string grade,
        out bool leveledUp)
    {
        cashEarned = 0;
        xpEarned = 0;
        qualityPercent = 0f;
        grade = "F";
        leveledUp = false;

        if (deliveredItem == null) return false;

        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        ItemStateManager state = deliveredItem.GetComponent<ItemStateManager>();
        SurfaceCleaning cleaning = deliveredItem.GetComponent<SurfaceCleaning>();
        SurfacePainting painting = deliveredItem.GetComponent<SurfacePainting>();

        bool partsInstalled = state == null || state.AreAllInternalPartsInstalled();
        bool coverAttached = state == null || state.IsCoverAttached();
        bool boltsSecured = state == null || state.AreAllBoltsSecured();
        float cleanScore = cleaning != null ? Mathf.Clamp01(cleaning.cleanProgress) : 1f;
        bool isSprayUnlocked = saveManager != null && saveManager.IsToolUnlocked(2);
        float paintScore = painting != null ? Mathf.Clamp01(painting.paintProgress) : 1f;

        // Weighted quality score so partial repairs scale smoothly rather than hard-failing
        float assemblyScore = (partsInstalled ? 0.45f : 0f) + (coverAttached ? 0.15f : 0f) + (boltsSecured ? 0.15f : 0f);
        float surfaceScore = isSprayUnlocked
            ? (cleanScore * 0.15f + paintScore * 0.10f)
            : (cleanScore * 0.25f);

        qualityPercent = Mathf.Clamp((assemblyScore + surfaceScore) * 100f, 0f, 100f);
        float qualityMultiplier = qualityPercent / 100f;

        bool isPartial = !partsInstalled || !coverAttached || !boltsSecured;
        if (isPartial)
        {
            grade = qualityPercent >= 50f ? "C (Partial Repair)" : "D (Incomplete Repair)";
        }
        else if (qualityPercent >= 95f) grade = "A+";
        else if (qualityPercent >= 85f) grade = "A";
        else if (qualityPercent >= 70f) grade = "B";
        else if (qualityPercent >= 50f) grade = "C";
        else grade = "D";

        int basePay = itemData != null ? Mathf.Max(10, itemData.basePayout) : 65;
        int baseXP = itemData != null ? Mathf.Max(10, itemData.baseXPReward) : xpRewardPerRepair;

        // Deduct cash & XP proportionally when partially repaired
        float partialPenaltyFactor = isPartial ? 0.6f : 1f;
        cashEarned = Mathf.Max(5, Mathf.RoundToInt(basePay * qualityMultiplier * partialPenaltyFactor));
        xpEarned = qualityPercent > 5f ? Mathf.Max(10, Mathf.RoundToInt(baseXP * qualityMultiplier * partialPenaltyFactor)) : 0;

        lastEarnedEcoPoints = Mathf.RoundToInt((itemData != null ? itemData.ecoPointsReward : 50) * qualityMultiplier);

        // Evaluate Upcycling Challenge Quest bonus (1.5x Cash, 1.5x XP, +Bonus Eco-Points)
        bool upcycleCompleted = EvaluateUpcycleChallenge(itemData, state, painting, partsInstalled, isPartial, qualityPercent);
        if (itemData != null)
        {
            itemData.lastUpcycleCompleted = upcycleCompleted;
        }
        if (upcycleCompleted && itemData != null)
        {
            float mult = Mathf.Max(1f, itemData.upcycleRewardMultiplier);
            cashEarned = Mathf.RoundToInt(cashEarned * mult);
            xpEarned = Mathf.RoundToInt(xpEarned * mult);
            lastEarnedEcoPoints += Mathf.Max(0, itemData.upcycleBonusEcoPoints);
            Debug.Log($"[Upcycle Challenge] COMPLETED ({itemData.upcycleChallenge})! Applied {mult:F1}x Cash & XP and +{itemData.upcycleBonusEcoPoints} EP.");
        }

        totalEcoPoints += lastEarnedEcoPoints;

        if (saveManager != null)
        {
            saveManager.AddCash(cashEarned);
            if (xpEarned > 0)
            {
                leveledUp = saveManager.AddXP(xpEarned);
            }
            saveManager.currentData.totalEcoPoints = totalEcoPoints;
            saveManager.UpdateAccreditationHUD();
        }

        if (ecoLedger != null)
        {
            ecoLedger.TriggerFinalApplianceSave(deliveredItem, Mathf.Max(0.25f, qualityMultiplier));
        }

        RecordedGrade = grade;
        RecordedQualityPercent = qualityPercent;
        IsGradeF = false;

        // Cleanup delivered item, detached parts, and active job state
        DisassemblyController disasm = deliveredItem.GetComponent<DisassemblyController>();
        if (disasm != null) disasm.SweepDetachedParts();

        ItemPickupController pickup = deliveredItem.GetComponent<ItemPickupController>();
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (pickup != null && (zone.currentItem == pickup || zone.customerItem == pickup))
            {
                zone.ClearOccupancy(pickup);
            }
        }

        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && (tm.itemController == null || tm.itemController.gameObject == deliveredItem))
        {
            tm.UnequipTool();
            tm.itemController = null;
            tm.stateManager = null;
        }

        Destroy(deliveredItem);

        if (jobManager != null) jobManager.ClearActiveJob();
        if (ShiftTimerManager.Instance != null) ShiftTimerManager.Instance.RecordJobDelivered();
        if (saveManager != null) saveManager.SaveGame();

        hasShownSummaryForCurrentItem = false;
        Debug.Log($"[Exterior Delivery] Delivered '{(itemData != null ? itemData.itemName : "Item")}' | Quality: {qualityPercent:F0}% ({grade}) | +${cashEarned} | +{xpEarned} XP");
        return true;
    }

    private bool EvaluateUpcycleChallenge(
        ItemData itemData,
        ItemStateManager state,
        SurfacePainting painting,
        bool partsInstalled,
        bool isPartial,
        float qualityPercent)
    {
        if (itemData == null || !itemData.IsUpcycleChallenge) return false;

        switch (itemData.upcycleChallenge)
        {
            case UpcycleChallengeType.CustomPaintColor:
                if (painting == null) return false;
                bool enoughPaint = painting.isPainted || painting.paintProgress >= 0.85f;
                if (!enoughPaint) return false;
                Color applied = painting.hasSprayedColor ? painting.lastSprayedColor : painting.paintColor;
                float colorDist = Vector3.Distance(
                    new Vector3(applied.r, applied.g, applied.b),
                    new Vector3(itemData.targetPaintColor.r, itemData.targetPaintColor.g, itemData.targetPaintColor.b));
                return colorDist <= 0.25f;

            case UpcycleChallengeType.SalvagePartOnly:
                return partsInstalled && state != null && state.usedSalvagedDonorPart;

            case UpcycleChallengeType.ShowroomQuality:
                return !isPartial && qualityPercent >= 95f;

            default:
                return false;
        }
    }

    public void TriggerPhysicalDelivery(GameObject deliveredItem)
    {
        if (hasShownSummaryForCurrentItem) return;
        
        BindToNewItem(deliveredItem);
        pendingDeliveryItem = deliveredItem;
        hasShownSummaryForCurrentItem = true;
        
        bool isSprayPaintUnlocked = (saveManager == null) || saveManager.IsToolUnlocked(2);
        ShowSummaryScreen(isSprayPaintUnlocked);
    }

    public void ShowSummaryScreen(bool usedSprayPaint = true)
    {
        hasPreparedSummary = true;
        float duration = Time.time - jobStartTime;
        int minutes = Mathf.FloorToInt(duration / 60f);
        int seconds = Mathf.FloorToInt(duration % 60f);

        // F37: Detect truly unfinished jobs
        // An item is incomplete if:
        // 1) Internal parts were not all installed/replaced
        // 2) Back cover/panel is missing or not attached
        // 3) Bolts/screws are missing or not fully secured
        bool arePartsInstalled = (trackedState != null) ? trackedState.AreAllInternalPartsInstalled() : true;
        bool isCoverAttached = (trackedState != null) ? trackedState.IsCoverAttached() : true;
        bool areBoltsSecured = (trackedState != null) ? trackedState.AreAllBoltsSecured() : true;

        bool isIncompleteJob = !arePartsInstalled || !isCoverAttached || !areBoltsSecured;

        float cleanProgress = (trackedCleaning != null) ? trackedCleaning.cleanProgress : 1f;
        float cleanScore = Mathf.Clamp01(cleanProgress);

        bool isSprayUnlocked = (saveManager != null) ? saveManager.IsToolUnlocked(2) : true;
        float paintProgress = (trackedPainting != null) ? trackedPainting.paintProgress : 1f;
        float paintScore = Mathf.Clamp01(paintProgress);

        float qualityPercent;
        string grade;
        int cashEarned;
        int xpEarned = 0;
        bool leveledUp = false;
        int currentLevel = (saveManager != null) ? saveManager.currentData.playerLevel : 1;

        if (isIncompleteJob)
        {
            // F37: F (Failed / Incomplete Job)
            qualityPercent = 0f;
            grade = "F (Failed / Incomplete Job)";

            System.Collections.Generic.List<string> failureReasons = new System.Collections.Generic.List<string>();
            if (!arePartsInstalled) failureReasons.Add("Broken/Missing Circuit Board");
            if (!isCoverAttached) failureReasons.Add("Back Cover Off");
            if (!areBoltsSecured) failureReasons.Add("Missing / Loose Screws");

            if (failureReasons.Count > 0)
            {
                grade += $" [{string.Join(", ", failureReasons)}]";
            }

            // Deduct financial and eco penalties, 0 XP
            lastEarnedEcoPoints = -incompleteJobEcoPenalty;
            totalEcoPoints = Mathf.Max(0, totalEcoPoints - incompleteJobEcoPenalty);
            cashEarned = -incompleteJobCashPenalty;
            xpEarned = 0;

            if (saveManager != null)
            {
                saveManager.currentData.playerCash = Mathf.Max(0, saveManager.currentData.playerCash - incompleteJobCashPenalty);
                saveManager.currentData.totalEcoPoints = Mathf.Max(0, saveManager.currentData.totalEcoPoints - incompleteJobEcoPenalty);
                saveManager.UpdateAccreditationHUD();
            }

            if (itemNameText != null) itemNameText.text = "Job Incomplete / Aborted!";
            if (repairQualityText != null) repairQualityText.text = $"Repair Quality: 0%\n{grade}";
            // Bug a50: Time taken removed from repair summary UI panel
            if (cashEarnedText != null) cashEarnedText.text = $"Penalty Fee: -${incompleteJobCashPenalty}";

            if (ecoPointsText != null)
            {
                ecoPointsText.text = $"-{incompleteJobEcoPenalty} EP | +0 XP (Level {currentLevel})\nCustomer Penalty Applied!";
            }

            Debug.LogWarning($"[Repair Summary] Incomplete Job Delivered! Grade: {grade}. Penalty: -${incompleteJobCashPenalty}, -{incompleteJobEcoPenalty} EP, 0 XP.");
        }
        else
        {
            // Standard completed job evaluation (F34)
            float internalScore = 1f;

            if (isSprayUnlocked)
            {
                // 50% internal, 25% cleaning, 25% painting
                qualityPercent = (internalScore * 0.50f + cleanScore * 0.25f + paintScore * 0.25f) * 100f;
            }
            else
            {
                // Spray paint locked: 50% internal, 50% cleaning
                qualityPercent = (internalScore * 0.50f + cleanScore * 0.50f) * 100f;
            }
            qualityPercent = Mathf.Clamp(qualityPercent, 0f, 100f);

            // Track skipped aspects for feedback notes
            System.Collections.Generic.List<string> penalties = new System.Collections.Generic.List<string>();
            if (cleanScore < 0.85f) penalties.Add(cleanScore < 0.15f ? "Uncleaned" : "Partially Cleaned");
            if (isSprayUnlocked && paintScore < 0.85f) penalties.Add(paintScore < 0.15f ? "Unpainted" : "Partially Painted");

            if (qualityPercent >= 95f) grade = "A+ (Master Restorer)";
            else if (qualityPercent >= 85f) grade = "A (Excellent)";
            else if (qualityPercent >= 70f) grade = "B (Good)";
            else if (qualityPercent >= 50f) grade = "C (Fair)";
            else grade = "D (Poor)";

            if (penalties.Count > 0)
            {
                grade += $" [{string.Join(", ", penalties)}]";
            }

            // Base reward scaling with quality
            float qualityMultiplier = qualityPercent / 100f;
            int basePoints = Mathf.RoundToInt(100 * qualityMultiplier);
            int speedBonus = Mathf.Clamp(60 - Mathf.FloorToInt(duration / 2f), 5, 50);
            
            lastEarnedEcoPoints = basePoints + speedBonus + Mathf.RoundToInt(50 * qualityMultiplier);
            totalEcoPoints += lastEarnedEcoPoints;
            
            ItemDataHandler dh = trackedItem != null ? trackedItem.GetComponent<ItemDataHandler>() : null;
            int basePay = (dh != null && dh.loadedData != null) ? Mathf.Max(10, dh.loadedData.basePayout) : 100;
            int baseXP = (dh != null && dh.loadedData != null) ? Mathf.Max(10, dh.loadedData.baseXPReward) : xpRewardPerRepair;

            cashEarned = Mathf.Max(10, Mathf.RoundToInt(basePay * qualityMultiplier));
            
            if (saveManager != null)
            {
                saveManager.AddCash(cashEarned);
                xpEarned = Mathf.Max(20, Mathf.RoundToInt(baseXP * qualityMultiplier));
                leveledUp = saveManager.AddXP(xpEarned);
                currentLevel = saveManager.currentData.playerLevel;
                saveManager.currentData.totalEcoPoints = totalEcoPoints;
                saveManager.UpdateAccreditationHUD();
            }
            
            if (ecoLedger != null)
            {
                ecoLedger.TriggerFinalApplianceSave(trackedItem, qualityMultiplier);
            }
            
            if (itemNameText != null) itemNameText.text = leveledUp ? $"LEVEL UP! Workshop Level {currentLevel}!" : "Restoration Complete!";
            if (repairQualityText != null) repairQualityText.text = $"Repair Quality: {qualityPercent:F0}%\n{grade}";
            // Bug a50: Time taken removed from repair summary UI panel
            if (cashEarnedText != null) cashEarnedText.text = $"Cash Earned: ${cashEarned}";
            
            if (ecoPointsText != null)
            {
                string xpLine = $"+{lastEarnedEcoPoints} EP | +{xpEarned} XP (Level {currentLevel})";
                if (leveledUp && currentLevel == 2) xpLine += "\nUNLOCKED: Tool '2' (Spray Paint)!";
                ecoPointsText.text = xpLine;
            }

            Debug.Log($"[Repair Summary] Job Delivered! Quality: {qualityPercent:F0}% ({grade}). Earned ${cashEarned}, +{lastEarnedEcoPoints} EP.");
        }
        
        // Record final status for ShiftTimerManager
        HasDeliveredJobOnTray = true;
        IsGradeF = isIncompleteJob;
        RecordedGrade = grade;
        RecordedQualityPercent = qualityPercent;

        // If configured to show only when shift ends, delay opening the panel until timer reaches 0
        if (!showSummaryOnlyOnShiftEnd)
        {
            OpenSummaryPanel();
        }
        else
        {
            Debug.Log("[Repair Summary] Job evaluated and recorded! Summary panel will display at shift conclusion (Timer 0:00).");
        }
    }

    /// <summary>
    /// Displays the Summary panel visually. Can be called when shift ends.
    /// </summary>
    public void OpenSummaryPanel()
    {
        if (summaryPanel != null) summaryPanel.SetActive(true);
        if (slidePanel != null)
        {
            slidePanel.gameObject.SetActive(true);
            slidePanel.Show();
        }
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void OnCompleteJobClicked()
    {
        if (slidePanel != null)
        {
            slidePanel.Hide(FinalizeJobCompletion);
        }
        else
        {
            if (summaryPanel != null) summaryPanel.SetActive(false);
            FinalizeJobCompletion();
        }
    }

    private void FinalizeJobCompletion()
    {
        if (slidePanel != null) slidePanel.gameObject.SetActive(false);
        else if (summaryPanel != null) summaryPanel.SetActive(false);
        if (timeTakenText != null) timeTakenText.gameObject.SetActive(false);
        
        // F37: Clean up detached parts (loose bolts, removed covers on tables/trays)
        GameObject itemToClean = pendingDeliveryItem != null ? pendingDeliveryItem : (jobManager != null ? jobManager.currentActiveItem : null);
        if (itemToClean != null)
        {
            DisassemblyController disasm = itemToClean.GetComponent<DisassemblyController>();
            if (disasm != null)
            {
                disasm.SweepDetachedParts();
            }
        }

        if (pendingDeliveryItem != null)
        {
            ItemPickupController pickup = pendingDeliveryItem.GetComponent<ItemPickupController>();
            WorkshopDropZone zone = pendingDeliveryItem.GetComponentInParent<WorkshopDropZone>();
            if (zone != null) zone.ClearOccupancy(pickup);
            Destroy(pendingDeliveryItem);
            pendingDeliveryItem = null;
        }
        else if (jobManager != null && jobManager.currentActiveItem != null)
        {
            ItemPickupController pickup = jobManager.currentActiveItem.GetComponent<ItemPickupController>();
            WorkshopDropZone zone = jobManager.currentActiveItem.GetComponentInParent<WorkshopDropZone>();
            if (zone != null) zone.ClearOccupancy(pickup);
            Destroy(jobManager.currentActiveItem);
            jobManager.currentActiveItem = null;
        }

        // F37: Ensure all workshop drop zones are cleanly dereferenced of active customer item
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (zone.currentItem != null && (zone.currentItem == null || zone.currentItem.gameObject == null || zone.currentItem.isCustomerItem))
            {
                if (zone.currentItem == null || zone.currentItem.gameObject == null || zone.currentItem.gameObject == itemToClean)
                {
                    zone.ClearOccupancy(zone.currentItem);
                }
            }
            if (zone.customerItem != null && (zone.customerItem == null || zone.customerItem.gameObject == null || zone.customerItem.gameObject == itemToClean))
            {
                zone.ClearOccupancy(zone.customerItem);
            }
        }

        // F37: Ensure ToolManager references are safely reset
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && (tm.itemController == null || tm.itemController.gameObject == itemToClean))
        {
            tm.UnequipTool();
            tm.itemController = null;
            tm.stateManager = null;
        }
        
                if (jobManager != null)
        {
            jobManager.ClearActiveJob();
        }
        if (saveManager != null) saveManager.SaveGame();
        if (viewManager != null) viewManager.RefreshCursorState();
        
        hasShownSummaryForCurrentItem = false;
        Debug.Log("[Repair Summary] Delivery Complete! Ready for next job.");
    }
}
