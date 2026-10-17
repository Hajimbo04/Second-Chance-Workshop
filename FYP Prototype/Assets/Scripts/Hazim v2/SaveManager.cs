using UnityEngine;
using System.Collections.Generic;
using System.IO;
using TMPro;

[System.Serializable]
public class WorkshopSaveData
{
    public int playerLevel = 1;
    public int currentXP = 0;
    public int totalEcoPoints = 0;
    public int playerCash = 0; // PHASE 12.2: Cash Economy
    public List<int> unlockedToolIDs = new List<int>() { 1 }; // Tool 1 (Sponge) unlocked by default
    public List<string> currentJobQueueNames = new List<string>();

    // Bonus persistence for Eco-Ledger metrics
    public float savedEWasteKg = 0f;
    public float savedCarbonKg = 0f;
    public int savedPartsReused = 0;
    public int savedPartsTrashed = 0;
}

[DefaultExecutionOrder(50)] // Runs slightly after other scripts' Start() so it can safely overwrite loaded data
public class SaveManager : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;
    public EcoLedgerManager ecoLedger;
    public RepairSummaryUIController summaryController;

    [Header("Optional Accreditation HUD (Phase 9.2)")]
    [Tooltip("Optional TextMeshPro object on your HUD to display current Workshop Level & XP.")]
    public TMP_Text accreditationHudText;

    [Header("Progression Settings (Phase 9.2)")]
    [Tooltip("How much XP is required per level (e.g., 100 XP = Level up after 1st repair!).")]
    public int xpPerLevel = 100;

    [Header("Current Loaded Save Data (Visible in Inspector)")]
    public WorkshopSaveData currentData = new WorkshopSaveData();

    private string saveFilePath;

    void Awake()
    {
        saveFilePath = Path.Combine(Application.persistentDataPath, "workshop_save.json");
    }

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (summaryController == null) summaryController = FindFirstObjectByType<RepairSummaryUIController>();

        LoadGame();
        UpdateAccreditationHUD();
    }

    void Update()
    {
        // Debug Hotkeys for quick testing!
        if (Input.GetKeyDown(KeyCode.F5))
        {
            SaveGame();
        }
        if (Input.GetKeyDown(KeyCode.F9))
        {
            DeleteSaveFile();
        }
    }

    // --- PHASE 9.2: WORKSHOP ACCREDITATION & LEVELING LOGIC ---

    public bool IsToolUnlocked(int toolID)
    {
        // Tool 2 (Spray Paint) requires Level 2 or explicit presence in unlockedToolIDs
        if (toolID == 2 && currentData.playerLevel < 2)
        {
            return false;
        }

        if (currentData.unlockedToolIDs == null)
        {
            currentData.unlockedToolIDs = new List<int>() { 1 };
        }

        return currentData.unlockedToolIDs.Contains(toolID);
    }

    public bool AddXP(int xpToAdd)
    {
        bool leveledUp = false;
        currentData.currentXP += xpToAdd;

        // Check if XP crosses the threshold for the next level
        while (currentData.currentXP >= GetRequiredXPForNextLevel())
        {
            currentData.currentXP -= GetRequiredXPForNextLevel();
            currentData.playerLevel++;
            leveledUp = true;
            Debug.Log($"[Workshop Accreditation] LEVEL UP! Reached Workshop Level {currentData.playerLevel}!");
        }

        CheckToolUnlocks();
        UpdateAccreditationHUD();
        return leveledUp;
    }

    public int GetRequiredXPForNextLevel()
    {
        return Mathf.Max(50, currentData.playerLevel * xpPerLevel);
    }

    private void CheckToolUnlocks()
    {
        if (currentData.unlockedToolIDs == null)
        {
            currentData.unlockedToolIDs = new List<int>();
        }

        if (!currentData.unlockedToolIDs.Contains(1))
        {
            currentData.unlockedToolIDs.Add(1);
        }

        // Unlock Tool 2 (Spray Paint) upon reaching Level 2!
        if (currentData.playerLevel >= 2 && !currentData.unlockedToolIDs.Contains(2))
        {
            currentData.unlockedToolIDs.Add(2);
            Debug.Log("[Workshop Accreditation] Accredited for Level 2! Tool '2' (Spray Paint) is now UNLOCKED!");
        }
    }

    public void UpdateAccreditationHUD()
    {
        if (accreditationHudText != null)
        {
            string toolStatus = IsToolUnlocked(2) ? "Spray Paint: UNLOCKED" : "Spray Paint: LOCKED (Req. Lvl 2)";
            accreditationHudText.text = $"Workshop Level: {currentData.playerLevel} ({currentData.currentXP}/{GetRequiredXPForNextLevel()} XP)\n{toolStatus}";
        }
    }

    // --- PHASE 9.1: SAVE & LOAD LOGIC ---

    public void SaveGame()
    {
        CheckToolUnlocks();

        // 1. Pull latest Eco-Points from RepairSummaryUIController
        if (summaryController != null)
        {
            currentData.totalEcoPoints = summaryController.totalEcoPoints;
        }

        // 2. Pull latest Sustainability Metrics from EcoLedgerManager
        if (ecoLedger != null)
        {
            currentData.savedEWasteKg = ecoLedger.totalEWastePreventedKg;
            currentData.savedCarbonKg = ecoLedger.totalCarbonSavedKg;
            currentData.savedPartsReused = ecoLedger.partsReusedCount;
            currentData.savedPartsTrashed = ecoLedger.partsTrashedCount;
        }

        // 3. Pull current Job Queue names from JobManager
        if (jobManager != null)
        {
            currentData.currentJobQueueNames.Clear();
            List<ItemData> activeJobs = jobManager.GetCurrentJobs();
            foreach (ItemData job in activeJobs)
            {
                if (job != null)
                {
                    currentData.currentJobQueueNames.Add(job.itemName);
                }
            }
        }

        // 4. Serialize to JSON and write to disk
        string json = JsonUtility.ToJson(currentData, true);
        File.WriteAllText(saveFilePath, json);

        UpdateAccreditationHUD();
        Debug.Log($"[SaveManager] Game Saved to: {saveFilePath}");
    }

    public void LoadGame()
    {
        if (!File.Exists(saveFilePath))
        {
            Debug.Log("[SaveManager] No existing save file found. Starting fresh Level 1 session and creating initial save.");
            CheckToolUnlocks();
            SaveGame();
            return;
        }

        try
        {
            string json = File.ReadAllText(saveFilePath);
            currentData = JsonUtility.FromJson<WorkshopSaveData>(json);
            CheckToolUnlocks();

            // 1. Restore Eco-Points
            if (summaryController != null)
            {
                summaryController.totalEcoPoints = currentData.totalEcoPoints;
            }

            // 2. Restore Eco-Ledger Metrics & Refresh HUD
            if (ecoLedger != null)
            {
                ecoLedger.totalEWastePreventedKg = currentData.savedEWasteKg;
                ecoLedger.totalCarbonSavedKg = currentData.savedCarbonKg;
                ecoLedger.partsReusedCount = currentData.savedPartsReused;
                ecoLedger.partsTrashedCount = currentData.savedPartsTrashed;
                ecoLedger.UpdateLedgerUI();
            }

            // 3. Restore Job Queue from saved names
            if (jobManager != null && currentData.currentJobQueueNames != null && currentData.currentJobQueueNames.Count > 0)
            {
                List<ItemData> restoredJobs = new List<ItemData>();
                foreach (string jobName in currentData.currentJobQueueNames)
                {
                    ItemData matchedJob = jobManager.jobDatabase.Find(j => j != null && j.itemName == jobName);
                    if (matchedJob != null)
                    {
                        restoredJobs.Add(matchedJob);
                    }
                }

                if (restoredJobs.Count > 0)
                {
                    List<ItemData> currentQueue = jobManager.GetCurrentJobs();
                    currentQueue.Clear();
                    currentQueue.AddRange(restoredJobs);
                }
            }

            UpdateAccreditationHUD();
            Debug.Log($"[SaveManager] Save Loaded! Level: {currentData.playerLevel} ({currentData.currentXP} XP) | Eco-Points: {currentData.totalEcoPoints} EP");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to load save file: {e.Message}");
        }
    }

    public void DeleteSaveFile()
    {
        if (File.Exists(saveFilePath))
        {
            File.Delete(saveFilePath);
        }

        // Immediately reset runtime state back to Level 1 for instant testing!
        currentData = new WorkshopSaveData();
        if (summaryController != null) summaryController.totalEcoPoints = 0;
        if (ecoLedger != null)
        {
            ecoLedger.totalEWastePreventedKg = 0f;
            ecoLedger.totalCarbonSavedKg = 0f;
            ecoLedger.partsReusedCount = 0;
            ecoLedger.partsTrashedCount = 0;
            ecoLedger.UpdateLedgerUI();
        }
        UpdateAccreditationHUD();
        Debug.Log("[SaveManager] Save file deleted and runtime data reset to Level 1! Tool 2 is now LOCKED.");
    }

    private void OnApplicationQuit()
    {
        SaveGame();
    }
}