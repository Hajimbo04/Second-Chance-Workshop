using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RepairSummaryUIController : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;
    public EcoLedgerManager ecoLedger;
    public SaveManager saveManager;

    [Header("Summary UI References")]
    [Tooltip("The main Summary Screen UI Panel (kept hidden until a repair finishes).")]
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
    private bool hasEnteredFinishing = false;
    private bool isRestorationFinished = false;
    private bool hasShownSummaryForCurrentItem = false;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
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

        // 2. Monitor the active item for full restoration + placement back on the table
        if (trackedItem != null && !hasShownSummaryForCurrentItem)
        {
            CheckForCompletion();
        }
    }

    private void BindToNewItem(GameObject newItem)
    {
        trackedItem = newItem;
        hasEnteredFinishing = false;
        isRestorationFinished = false;
        hasShownSummaryForCurrentItem = false;

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (trackedItem != null)
        {
            jobStartTime = Time.time; // Start the repair stopwatch!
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

    private void CheckForCompletion()
    {
        if (trackedState == null) return;

        // Track when the item enters the Finishing (Spray Paint) phase (which happens right after Cleaning reaches 100%)
        if (trackedState.currentState == ItemState.Finishing)
        {
            hasEnteredFinishing = true;
        }

        // Check if Spray Paint (Tool 2) is unlocked yet
        bool isSprayPaintUnlocked = (saveManager == null) || saveManager.IsToolUnlocked(2);

        if (!isRestorationFinished)
        {
            if (!isSprayPaintUnlocked)
            {
                // LEVEL 1 MODE: Spray Paint is locked! Job finishes as soon as Cleaning completes (enters Finishing state).
                if (hasEnteredFinishing || (trackedCleaning != null && trackedCleaning.isClean))
                {
                    isRestorationFinished = true;
                }
            }
            else
            {
                // LEVEL 2+ MODE: Spray Paint is unlocked! Require full painting completion.
                if (trackedPainting != null && trackedPainting.isPainted)
                {
                    isRestorationFinished = true;
                }
                else if (hasEnteredFinishing && 
                        (trackedState.currentState == ItemState.Inspection || trackedState.currentState == ItemState.Reassembly))
                {
                    isRestorationFinished = true;
                }
            }
        }

        // Trigger the Summary Screen once the restored item is placed back down on the table!
        if (isRestorationFinished)
        {
            bool isPlacedOnTable = (trackedPickup == null) || !trackedPickup.isPickedUp;
            if (isPlacedOnTable)
            {
                hasShownSummaryForCurrentItem = true;
                ShowSummaryScreen(isSprayPaintUnlocked);
            }
        }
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
            // Also award the final Eco-Ledger appliance weight if completing at Level 1 without Spray Paint
            if (!usedSprayPaint && ecoLedger != null)
            {
                ecoLedger.totalEWastePreventedKg += ecoLedger.baseItemWeightKg;
                ecoLedger.totalCarbonSavedKg += ecoLedger.baseItemWeightKg * ecoLedger.carbonMultiplierPerKg;
                ecoLedger.UpdateLedgerUI();
            }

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

        // Unlock mouse cursor so the player can click the Complete button
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Debug.Log($"[Repair Summary] Job Completed in {minutes:00}:{seconds:00}! Earned +{lastEarnedEcoPoints} EP & +{xpRewardPerRepair} XP.");
    }

    private void OnCompleteJobClicked()
    {
        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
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

        Debug.Log("[Repair Summary] Workbench cleared! Press [Tab] to accept your next repair job.");
    }
}