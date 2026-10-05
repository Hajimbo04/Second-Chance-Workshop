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

    [Header("Delivery Trigger (Phase 10.3 - Bug #8 Fix)")]
    [Tooltip("Optional UI Button on the Workbench HUD to deliver the finished item. Only appears when ItemState == Completed and item is on the table.")]
    public Button deliverJobButton;
    [Tooltip("Fallback hotkey to deliver a completed job on the table (works even if you haven't created a UI Button yet!).")]
    public KeyCode deliverJobHotkey = KeyCode.Return;

    [Header("Summary UI References")]
    [Tooltip("The main Summary Screen UI Panel (kept hidden until the player delivers a completed repair).")]
    public GameObject summaryPanel;
    public TMP_Text itemNameText;
    public TMP_Text repairQualityText;
    public TMP_Text timeTakenText;
    public TMP_Text ecoPointsText;
    public Button completeButton;

    [Header("Progression & Accreditation Settings (Phase 9.2)")]
    [Tooltip("How much XP is granted at the end of each successful repair.")]
    public int xpRewardPerRepair = 100;
    public int totalEcoPoints = 0;
    public int lastEarnedEcoPoints = 0;

    private GameObject trackedItem;
    private ItemStateManager trackedState;
    private ItemPickupController trackedPickup;
    private SurfaceCleaning trackedCleaning;
    private SurfacePainting trackedPainting;

    private float jobStartTime;
    private bool hasLoggedReadyToDeliver = false;
    private bool hasShownSummaryForCurrentItem = false;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (deliverJobButton != null)
        {
            deliverJobButton.gameObject.SetActive(false);
            deliverJobButton.onClick.AddListener(TriggerCompleteAndDeliverJob);
        }

        if (completeButton != null)
        {
            completeButton.onClick.AddListener(OnCompleteJobClicked);
        }
    }

    void Update()
    {
        if (jobManager == null) return;

        // 1. Detect when a new item is spawned on the workbench
        if (jobManager.currentActiveItem != trackedItem)
        {
            BindToNewItem(jobManager.currentActiveItem);
        }

        // 2. Monitor the active item for ItemState.Completed + placement on table + explicit delivery trigger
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

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (deliverJobButton != null)
        {
            deliverJobButton.gameObject.SetActive(false);
        }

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
        if (trackedState == null) return;

        // PHASE 10.3 (Fixes Bug #8): An item is ONLY ready for delivery when all bolts have been screwed back in (ItemState.Completed)
        // AND the player has placed the item back down on the workbench table!
        bool isFullyReassembled = trackedState.currentState == ItemState.Completed;
        bool isPlacedOnTable = (trackedPickup == null) || !trackedPickup.isPickedUp;
        bool isReadyToDeliver = isFullyReassembled && isPlacedOnTable;

        // Show or hide the "Complete & Deliver Job" UI button dynamically
        if (deliverJobButton != null && deliverJobButton.gameObject.activeSelf != isReadyToDeliver)
        {
            deliverJobButton.gameObject.SetActive(isReadyToDeliver);
        }

        if (isReadyToDeliver)
        {
            if (!hasLoggedReadyToDeliver)
            {
                hasLoggedReadyToDeliver = true;
                Debug.Log($"[Job Delivery] Item is fully reassembled and on the table! Click 'Complete & Deliver Job' (or press [{deliverJobHotkey}]) to finish and claim rewards.");
            }

            // Allow pressing the Delivery Hotkey (Enter/Return) in case the UI Button hasn't been placed in the Canvas yet
            if (Input.GetKeyDown(deliverJobHotkey))
            {
                TriggerCompleteAndDeliverJob();
            }
        }
        else
        {
            hasLoggedReadyToDeliver = false;
        }
    }

    /// <summary>
    /// Public method called by the "Complete & Deliver Job" UI Button (or Return key).
    /// Strictly requires ItemState.Completed so unbolted items can never be delivered early!
    /// </summary>
    public void TriggerCompleteAndDeliverJob()
    {
        if (hasShownSummaryForCurrentItem || trackedState == null) return;

        if (trackedState.currentState != ItemState.Completed)
        {
            Debug.LogWarning("[Job Delivery] Cannot deliver job yet! You must finish repairing and screw all bolts back in first.");
            return;
        }

        if (trackedPickup != null && trackedPickup.isPickedUp)
        {
            Debug.LogWarning("[Job Delivery] Please put the finished item back down on the workbench table (Press [Space]) before delivering!");
            return;
        }

        hasShownSummaryForCurrentItem = true;

        if (deliverJobButton != null)
        {
            deliverJobButton.gameObject.SetActive(false);
        }

        bool isSprayPaintUnlocked = (saveManager == null) || saveManager.IsToolUnlocked(2);
        ShowSummaryScreen(isSprayPaintUnlocked);
    }

    public void ShowSummaryScreen(bool usedSprayPaint = true)
    {
        float duration = Time.time - jobStartTime;
        int minutes = Mathf.FloorToInt(duration / 60f);
        int seconds = Mathf.FloorToInt(duration % 60f);

        // Calculate Repair Quality
        float cleanScore = (trackedCleaning != null) ? trackedCleaning.cleanProgress : 1f;
        float paintScore = usedSprayPaint ? ((trackedPainting != null) ? trackedPainting.paintProgress : 1f) : cleanScore;
        float qualityPercent = Mathf.Clamp(((cleanScore + paintScore) / 2f) * 100f, 0f, 100f);

        string grade = "A+ (Master Restorer)";
        if (qualityPercent < 95f) grade = "A (Excellent)";
        if (qualityPercent < 80f) grade = "B (Good)";

        // Calculate Eco-Points (Base 100 + Speed Bonus up to 50 + Sustainability Bonus)
        int basePoints = 100;
        int speedBonus = Mathf.Clamp(60 - Mathf.FloorToInt(duration / 2f), 10, 50);
        int sustainabilityBonus = 50;
        lastEarnedEcoPoints = basePoints + speedBonus + sustainabilityBonus;
        totalEcoPoints += lastEarnedEcoPoints;

        // PHASE 9.2: Grant XP and check for Level Up!
        bool leveledUp = false;
        int currentLevel = 1;
        if (saveManager != null)
        {
            leveledUp = saveManager.AddXP(xpRewardPerRepair);
            currentLevel = saveManager.currentData.playerLevel;
            saveManager.SaveGame();
        }

        // Populate UI Texts
        if (itemNameText != null)
        {
            itemNameText.text = leveledUp
                ? $"LEVEL UP! Workshop Level {currentLevel}!"
                : "Restoration Complete!";
        }

        if (repairQualityText != null)
        {
            repairQualityText.text = $"Repair Quality: {qualityPercent:F0}% — {grade}";
        }

        if (timeTakenText != null)
        {
            timeTakenText.text = $"Time Taken: {minutes:00}:{seconds:00}";
        }

        if (ecoPointsText != null)
        {
            string xpLine = $"+{lastEarnedEcoPoints} EP | +{xpRewardPerRepair} XP (Level {currentLevel})";
            if (leveledUp && currentLevel == 2)
            {
                xpLine += "\nUNLOCKED: Tool '2' (Spray Paint)!";
            }
            ecoPointsText.text = xpLine;
        }

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(true);
        }

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Debug.Log($"[Repair Summary] Job Delivered in {minutes:00}:{seconds:00}! Earned +{lastEarnedEcoPoints} EP & +{xpRewardPerRepair} XP.");
    }

    private void OnCompleteJobClicked()
    {
        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (deliverJobButton != null)
        {
            deliverJobButton.gameObject.SetActive(false);
        }

        // Clear the finished item from the workbench so the player can accept the next job
        if (jobManager != null && jobManager.currentActiveItem != null)
        {
            Destroy(jobManager.currentActiveItem);
            jobManager.currentActiveItem = null;
        }

        if (saveManager != null)
        {
            saveManager.SaveGame();
        }

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }

        Debug.Log("[Repair Summary] Workbench cleared! Press [Tab] to accept your next repair job.");
    }
}