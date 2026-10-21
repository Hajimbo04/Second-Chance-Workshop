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
    [Tooltip("UI Button to deliver the finished item. Appears when ItemState == Completed and item is on the table.")]
    public Button deliverJobButton;
    [Tooltip("Fallback hotkey to deliver a completed job on the table.")]
    public KeyCode deliverJobHotkey = KeyCode.Return;

    [Header("Summary UI References")]
    public GameObject summaryPanel;
    public TMP_Text itemNameText;
    public TMP_Text repairQualityText;
    public TMP_Text timeTakenText;
    public TMP_Text ecoPointsText;
    public TMP_Text cashEarnedText;
    public Button completeButton;

    [Header("Progression Settings")]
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
    
    // Feature 6: Tracks the item dropped on the physical delivery tray
    private GameObject pendingDeliveryItem;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        
        if (summaryPanel != null) summaryPanel.SetActive(false);
        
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
        
        // BUG FIX: Prevent the Update loop from hiding the UI when the workbench is empty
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
        
        if (summaryPanel != null) summaryPanel.SetActive(false);
        if (deliverJobButton != null) deliverJobButton.gameObject.SetActive(false);
        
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
        
        if (deliverJobButton != null && deliverJobButton.gameObject.activeSelf != isReadyToDeliver)
        {
            deliverJobButton.gameObject.SetActive(isReadyToDeliver);
        }
        
        if (isReadyToDeliver)
        {
            if (!hasLoggedReadyToDeliver)
            {
                hasLoggedReadyToDeliver = true;
                Debug.Log($"[Job Delivery] Item ready! Click 'Complete & Deliver Job' (or press [{deliverJobHotkey}]).");
            }
            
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
        if (deliverJobButton != null) deliverJobButton.gameObject.SetActive(false);
        
        bool isSprayPaintUnlocked = (saveManager == null) || saveManager.IsToolUnlocked(2);
        ShowSummaryScreen(isSprayPaintUnlocked);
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
        float duration = Time.time - jobStartTime;
        int minutes = Mathf.FloorToInt(duration / 60f);
        int seconds = Mathf.FloorToInt(duration % 60f);
        
        float cleanScore = (trackedCleaning != null) ? trackedCleaning.cleanProgress : 1f;
        float paintScore = usedSprayPaint ? ((trackedPainting != null) ? trackedPainting.paintProgress : 1f) : cleanScore;
        
        float qualityPercent = Mathf.Clamp(((cleanScore + paintScore) / 2f) * 100f, 0f, 100f);
        
        string grade = "A+ (Master Restorer)";
        if (qualityPercent < 95f) grade = "A (Excellent)";
        if (qualityPercent < 80f) grade = "B (Good)";
        
        int basePoints = 100;
        int speedBonus = Mathf.Clamp(60 - Mathf.FloorToInt(duration / 2f), 10, 50);
        
        lastEarnedEcoPoints = basePoints + speedBonus + 50;
        totalEcoPoints += lastEarnedEcoPoints;
        
        int cashEarned = 50 + Mathf.FloorToInt(qualityPercent * 0.5f);
        bool leveledUp = false;
        int currentLevel = 1;
        
        if (saveManager != null)
        {
            saveManager.currentData.playerCash += cashEarned;
            leveledUp = saveManager.AddXP(xpRewardPerRepair);
            currentLevel = saveManager.currentData.playerLevel;
        }
        
        if (ecoLedger != null)
        {
            ecoLedger.TriggerFinalApplianceSave(trackedItem);
        }
        
        if (itemNameText != null) itemNameText.text = leveledUp ? $"LEVEL UP! Workshop Level {currentLevel}!" : "Restoration Complete!";
        if (repairQualityText != null) repairQualityText.text = $"Repair Quality: {qualityPercent:F0}% — {grade}";
        if (timeTakenText != null) timeTakenText.text = $"Time Taken: {minutes:00}:{seconds:00}";
        if (cashEarnedText != null) cashEarnedText.text = $"Cash Earned: ${cashEarned}";
        
        if (ecoPointsText != null)
        {
            string xpLine = $"+{lastEarnedEcoPoints} EP | +{xpRewardPerRepair} XP (Level {currentLevel})";
            if (leveledUp && currentLevel == 2) xpLine += "\nUNLOCKED: Tool '2' (Spray Paint)!";
            ecoPointsText.text = xpLine;
        }
        
        if (summaryPanel != null) summaryPanel.SetActive(true);
        if (viewManager != null) viewManager.RefreshCursorState();
        
        Debug.Log($"[Repair Summary] Job Delivered! Earned ${cashEarned}, +{lastEarnedEcoPoints} EP & +{xpRewardPerRepair} XP.");
    }

    private void OnCompleteJobClicked()
    {
        if (summaryPanel != null) summaryPanel.SetActive(false);
        if (deliverJobButton != null) deliverJobButton.gameObject.SetActive(false);
        
        // Handle F6 physical item destruction on the tray
        if (pendingDeliveryItem != null)
        {
            WorkshopDropZone zone = pendingDeliveryItem.GetComponentInParent<WorkshopDropZone>();
            if (zone != null) zone.ClearOccupancy();
            Destroy(pendingDeliveryItem);
            pendingDeliveryItem = null;
        }
        // Handle legacy workbench item destruction
        else if (jobManager != null && jobManager.currentActiveItem != null)
        {
            WorkshopDropZone zone = jobManager.currentActiveItem.GetComponentInParent<WorkshopDropZone>();
            if (zone != null) zone.ClearOccupancy();
            Destroy(jobManager.currentActiveItem);
            jobManager.currentActiveItem = null;
        }
        
        if (jobManager != null) jobManager.currentActiveItem = null;
        if (saveManager != null) saveManager.SaveGame();
        if (viewManager != null) viewManager.RefreshCursorState();
        
        hasShownSummaryForCurrentItem = false;
        Debug.Log("[Repair Summary] Delivery Complete! Ready for next job.");
    }
}