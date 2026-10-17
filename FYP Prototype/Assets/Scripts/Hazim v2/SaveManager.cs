using UnityEngine;
using System.Collections.Generic;
using System.IO;
using TMPro;

[System.Serializable]
public struct SavedPartCount
{
    public string partID;
    public int amount;
}

[System.Serializable]
public class WorkshopSaveData
{
    public int playerLevel = 1;
    public int currentXP = 0;
    public int totalEcoPoints = 0;
    public int playerCash = 0; // PHASE 12.2: Cash Economy
    public List<int> unlockedToolIDs = new List<int>() { 1 }; // Tool 1 (Sponge) unlocked by default
    public List<string> currentJobQueueNames = new List<string>();

    // PHASE 13.2: Advanced Inventory & Physical Storage
    public List<SavedPartCount> savedInventory = new List<SavedPartCount>();
    public List<string> savedShelfItemNames = new List<string>();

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
            accreditationHudText.text = $"Workshop Level: {currentData.playerLevel} ({currentData.currentXP}/{GetRequiredXPForNextLevel()} XP)\n{toolStatus}\nCash: ${currentData.playerCash}";
        }
    }

    // --- PHASE 9.1 & 13.2: SAVE & LOAD LOGIC ---

    public void SaveGame()
    {
        CheckToolUnlocks();

        if (summaryController != null) currentData.totalEcoPoints = summaryController.totalEcoPoints;

        if (ecoLedger != null)
        {
            currentData.savedEWasteKg = ecoLedger.totalEWastePreventedKg;
            currentData.savedCarbonKg = ecoLedger.totalCarbonSavedKg;
            currentData.savedPartsReused = ecoLedger.partsReusedCount;
            currentData.savedPartsTrashed = ecoLedger.partsTrashedCount;
        }

        if (jobManager != null)
        {
            currentData.currentJobQueueNames.Clear();
            List<ItemData> activeJobs = jobManager.GetCurrentJobs();
            foreach (ItemData job in activeJobs)
            {
                if (job != null) currentData.currentJobQueueNames.Add(job.itemName);
            }
        }

        // PHASE 13.2: Serialize Parts Bin Dictionary into a List of Structs (JsonUtility limitation workaround)
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null)
        {
            currentData.savedInventory.Clear();
            foreach (var kvp in partsBin.inventoryCounts)
            {
                currentData.savedInventory.Add(new SavedPartCount { partID = kvp.Key, amount = kvp.Value });
            }
        }

        // PHASE 13.2: Track what Customer Items are physically sitting on 3D Workshop Shelves
        currentData.savedShelfItemNames.Clear();
        WorkshopDropZone[] dropZones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
        foreach (WorkshopDropZone zone in dropZones)
        {
            if (!zone.isWorkbenchZone && !zone.isTrashBin && zone.IsOccupied && zone.currentItem != null)
            {
                ItemDataHandler handler = zone.currentItem.GetComponent<ItemDataHandler>();
                if (handler != null && handler.loadedData != null && zone.currentItem.isCustomerItem)
                {
                    currentData.savedShelfItemNames.Add(handler.loadedData.itemName);
                }
            }
        }

        string json = JsonUtility.ToJson(currentData, true);
        File.WriteAllText(saveFilePath, json);

        UpdateAccreditationHUD();
        Debug.Log($"[SaveManager] Game Saved to: {saveFilePath}");
    }

    public void LoadGame()
    {
        if (!File.Exists(saveFilePath))
        {
            Debug.Log("[SaveManager] No existing save file found. Starting fresh Level 1 session.");
            CheckToolUnlocks();
            SaveGame();
            return;
        }

        try
        {
            string json = File.ReadAllText(saveFilePath);
            currentData = JsonUtility.FromJson<WorkshopSaveData>(json);
            CheckToolUnlocks();

            if (summaryController != null) summaryController.totalEcoPoints = currentData.totalEcoPoints;

            if (ecoLedger != null)
            {
                ecoLedger.totalEWastePreventedKg = currentData.savedEWasteKg;
                ecoLedger.totalCarbonSavedKg = currentData.savedCarbonKg;
                ecoLedger.partsReusedCount = currentData.savedPartsReused;
                ecoLedger.partsTrashedCount = currentData.savedPartsTrashed;
                ecoLedger.UpdateLedgerUI();
            }

            if (jobManager != null && currentData.currentJobQueueNames != null)
            {
                List<ItemData> restoredJobs = new List<ItemData>();
                foreach (string jobName in currentData.currentJobQueueNames)
                {
                    ItemData matchedJob = jobManager.jobDatabase.Find(j => j != null && j.itemName == jobName);
                    if (matchedJob != null) restoredJobs.Add(matchedJob);
                }
                if (restoredJobs.Count > 0)
                {
                    List<ItemData> currentQueue = jobManager.GetCurrentJobs();
                    currentQueue.Clear();
                    currentQueue.AddRange(restoredJobs);
                }
            }

            // PHASE 13.2: Restore Parts Bin Inventory
            PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
            if (partsBin != null && currentData.savedInventory != null)
            {
                foreach (SavedPartCount savedPart in currentData.savedInventory)
                {
                    if (partsBin.inventoryCounts.ContainsKey(savedPart.partID))
                    {
                        partsBin.inventoryCounts[savedPart.partID] = savedPart.amount;
                    }
                }
                partsBin.UpdateButtonVisuals(); // Refresh UI text dynamically
            }

            // PHASE 13.2: Physically Restore Customer Items to Shelves
            if (jobManager != null && currentData.savedShelfItemNames != null && currentData.savedShelfItemNames.Count > 0)
            {
                WorkshopDropZone[] dropZones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
                int itemIndex = 0;
                
                foreach (WorkshopDropZone zone in dropZones)
                {
                    if (!zone.isWorkbenchZone && !zone.isTrashBin && !zone.IsOccupied && itemIndex < currentData.savedShelfItemNames.Count)
                    {
                        string itemNameToSpawn = currentData.savedShelfItemNames[itemIndex];
                        ItemData jobData = jobManager.jobDatabase.Find(j => j != null && j.itemName == itemNameToSpawn);
                        
                        if (jobData != null && jobManager.itemPrefab != null)
                        {
                            Transform spawnPoint = zone.dropPoint != null ? zone.dropPoint : zone.transform;
                            GameObject restoredItem = Instantiate(jobManager.itemPrefab, spawnPoint.position, spawnPoint.rotation);
                            restoredItem.transform.SetParent(spawnPoint);
                            
                            ItemDataHandler dataHandler = restoredItem.GetComponent<ItemDataHandler>();
                            if (dataHandler != null) 
                            {
                                dataHandler.loadedData = jobData;
                                dataHandler.ApplyDataToItem();
                            } 
                            
                            ItemPickupController pickupCtrl = restoredItem.GetComponent<ItemPickupController>();
                            if (pickupCtrl != null)
                            {
                                pickupCtrl.isCustomerItem = true; 
                                pickupCtrl.UpdateBaseTablePosition(spawnPoint.position, spawnPoint.rotation);
                                pickupCtrl.viewManager = jobManager.viewManager;
                                pickupCtrl.inspectionPoint = jobManager.sceneInspectionPoint;
                                pickupCtrl.tableCollider = jobManager.workbenchTableCollider;
                                zone.SetOccupied(pickupCtrl);
                            }
                        }
                        itemIndex++;
                    }
                }
                Debug.Log($"[SaveManager] Restored {itemIndex} physical items onto workshop shelves!");
            }

            UpdateAccreditationHUD();
            Debug.Log($"[SaveManager] Save Loaded! Level: {currentData.playerLevel} | Cash: ${currentData.playerCash} | Eco-Points: {currentData.totalEcoPoints} EP");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to load save file: {e.Message}");
        }
    }

    public void DeleteSaveFile()
    {
        if (File.Exists(saveFilePath)) File.Delete(saveFilePath);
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
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null)
        {
            var keys = new List<string>(partsBin.inventoryCounts.Keys);
            foreach (string key in keys) partsBin.inventoryCounts[key] = 0;
            partsBin.UpdateButtonVisuals();
        }

        UpdateAccreditationHUD();
        Debug.Log("[SaveManager] Save file deleted! Reset to Level 1, $0 Cash, and Empty Inventory.");
    }

    private void OnApplicationQuit()
    {
        SaveGame();
    }
}