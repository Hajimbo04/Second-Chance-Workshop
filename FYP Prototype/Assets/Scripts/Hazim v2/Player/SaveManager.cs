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
public struct SavedDonorItem
{
    public string prefabKey;
    public string zoneId;
    public string componentStates;
}

[System.Serializable]
public struct SavedCustomerItemState
{
    public bool hasPosition;
    public Vector3 position;
    public Quaternion rotation;
    public float startingDirtLevel;
    public float cleanProgress;
    public bool isClean;
    public bool hasNoiseSeed;
    public float noiseSeed;
}

[System.Serializable]
public class WorkshopSaveData
{
    public int playerLevel = 1;
    public int currentXP = 0;
    public int totalEcoPoints = 0;
    public int playerCash = 0;
    public List<int> unlockedToolIDs = new List<int>() { 1 };
    public List<string> currentJobQueueNames = new List<string>();
    public List<SavedPartCount> savedInventory = new List<SavedPartCount>();
    public List<string> savedShelfItemNames = new List<string>();
    public List<string> savedShelfZoneIds = new List<string>();
    public List<SavedCustomerItemState> savedShelfItemStates = new List<SavedCustomerItemState>();
    public List<SavedDonorItem> savedShelfDonors = new List<SavedDonorItem>();
    public float savedEWasteKg = 0f;
    public float savedCarbonKg = 0f;
    public float savedLifespanYears = 0f;
    public int savedPartsReused = 0;
    public int savedPartsTrashed = 0;
    public int currentDay = 1;
    public int dayStartCash = 0;
    public bool hasDayStartCashSnapshot = false;
    public int bestDay = 0;
    public bool level1Complete = false;
    public bool electricBoxFixed = false;
    public bool pcFixed = false;
    public List<string> purchasedUpgradeIds = new List<string>();
    public List<string> claimedEcoMilestoneIds = new List<string>();
    public List<string> unlockedDecorIds = new List<string>();
    public List<string> enabledDecorIds = new List<string>();
}

[DefaultExecutionOrder(50)]
public class SaveManager : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;
    public EcoLedgerManager ecoLedger;
    public RepairSummaryUIController summaryController;

    [Header("Optional Accreditation HUD")]
    [Tooltip("Optional TextMeshPro object on your HUD to display current Workshop Level & XP.")]
    public TMP_Text accreditationHudText;

    [Header("Progression Settings")]
    [Tooltip("How much XP is required per level (e.g., 100 XP = Level up after 1st repair!).")]
    public int xpPerLevel = 75;

    [Header("Current Loaded Save Data")]
    public WorkshopSaveData currentData = new WorkshopSaveData();
    [Header("Debug Save Controls")]
    public KeyCode saveShortcutKey = KeyCode.F5;
    [Tooltip("Disabled by default to avoid conflicting with F9 PC debug completion. Assign a key only when intentionally testing save deletion.")]
    public KeyCode deleteSaveShortcutKey = KeyCode.None;
    private string saveFilePath;
    private int activeSlot = 0;
    public int ActiveSlot => activeSlot;
    private string dayStartSnapshotJson;
    private static string pendingRetryJson;
    private static int pendingRetrySlot;

    public static event System.Action<int, string> OnWorkshopLevelUp;
    public static event System.Action<int, int, int> OnXPChanged;
    public static event System.Action<int> OnXPAdded;
    public static event System.Action<int> OnCashChanged;
    public static event System.Action<int> OnEcoPointsChanged;

    public bool TrySpendEcoPoints(int amount)
    {
        if (amount < 0) return false;
        if (currentData == null) return false;
        if (currentData.totalEcoPoints < amount) return false;

        currentData.totalEcoPoints -= amount;
        if (summaryController != null)
        {
            summaryController.totalEcoPoints = currentData.totalEcoPoints;
        }
        OnEcoPointsChanged?.Invoke(currentData.totalEcoPoints);
        SaveGame();
        return true;
    }

    public void AddEcoPoints(int amount, bool saveImmediately = true)
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        currentData.totalEcoPoints = Mathf.Max(0, currentData.totalEcoPoints + amount);
        if (summaryController != null)
        {
            summaryController.totalEcoPoints = currentData.totalEcoPoints;
        }
        UpdateAccreditationHUD();
        OnEcoPointsChanged?.Invoke(currentData.totalEcoPoints);
        if (saveImmediately)
        {
            SaveGame();
        }
    }

    public static int GetBestDayAcrossAllSlots(int maxSlots = 3)
    {
        int best = 0;
        for (int s = 0; s <= maxSlots; s++)
        {
            WorkshopSaveData data = GetSlotData(s);
            if (data != null)
            {
                best = Mathf.Max(best, data.bestDay);
                if (data.currentDay > 1) best = Mathf.Max(best, data.currentDay - 1);
            }
        }
        return best;
    }

    public static bool IsLevel1CompleteInSlot(int slot)
    {
        WorkshopSaveData data = GetSlotData(slot);
        if (data == null && slot != 0) data = GetSlotData(0);
        return data != null && (data.level1Complete || data.bestDay >= 1 || data.currentDay >= 2);
    }

    public string CurrentTierName => GetAccreditationTierName(currentData != null ? currentData.playerLevel : 1);

    public static string GetAccreditationTierName(int level)
    {
        if (level <= 1) return "Apprentice";
        if (level == 2) return "Junior Technician";
        if (level == 3) return "Technician";
        if (level == 4) return "Senior Technician";
        if (level == 5) return "Master Repairer";
        return "Grandmaster Repairer";
    }

    void Awake()
    {
        activeSlot = PlayerPrefs.GetInt("SelectedSaveSlot", 0);
        UpdateSaveFilePath(activeSlot);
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (saveShortcutKey != KeyCode.None && Input.GetKeyDown(saveShortcutKey))
        {
            SaveGame();
        }
        if (deleteSaveShortcutKey != KeyCode.None && Input.GetKeyDown(deleteSaveShortcutKey))
        {
            DeleteSaveFile();
        }
#endif
    }
    
    public static string GetSlotPath(int slot)
    {
        return Path.Combine(Application.persistentDataPath, $"workshop_save_slot{slot}.json");
    }

    public static bool HasSaveFile(int slot)
    {
        return File.Exists(GetSlotPath(slot));
    }

    public static WorkshopSaveData GetSlotData(int slot)
    {
        string path = GetSlotPath(slot);
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            return JsonUtility.FromJson<WorkshopSaveData>(json);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SaveManager] Failed to read slot {slot} data: {e.Message}");
            return null;
        }
    }

    public static bool DeleteSlot(int slot)
    {
        string path = GetSlotPath(slot);
        if (File.Exists(path))
        {
            try
            {
                File.Delete(path);
                Debug.Log($"[SaveManager] Successfully deleted save file for Slot {slot}.");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[SaveManager] Failed to delete slot {slot}: {e.Message}");
                return false;
            }
        }
        return false;
    }

    private void UpdateSaveFilePath(int slot)
    {
        activeSlot = slot;
        saveFilePath = GetSlotPath(slot);
    }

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
        if (currentData == null) currentData = new WorkshopSaveData();
        bool leveledUp = false;
        currentData.currentXP = Mathf.Max(0, currentData.currentXP + xpToAdd);
        while (currentData.currentXP >= GetRequiredXPForNextLevel())
        {
            currentData.currentXP -= GetRequiredXPForNextLevel();
            currentData.playerLevel++;
            leveledUp = true;
            string tier = GetAccreditationTierName(currentData.playerLevel);
            Debug.Log($"[Workshop Accreditation] LEVEL UP! Reached Workshop Level {currentData.playerLevel} ({tier})!");
            OnWorkshopLevelUp?.Invoke(currentData.playerLevel, tier);
        }
        CheckToolUnlocks();
        UpdateAccreditationHUD();
        if (xpToAdd > 0) OnXPAdded?.Invoke(xpToAdd);
        OnXPChanged?.Invoke(currentData.currentXP, GetRequiredXPForNextLevel(), currentData.playerLevel);
        return leveledUp;
    }

    public void AddCash(int amount)
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        currentData.playerCash = Mathf.Max(0, currentData.playerCash + amount);
        UpdateAccreditationHUD();
        if (ecoLedger != null) ecoLedger.UpdateCashUI();
        OnCashChanged?.Invoke(currentData.playerCash);
    }

    public void RecordBestDay(int dayNumber)
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        if (dayNumber > currentData.bestDay)
        {
            currentData.bestDay = dayNumber;
        }
    }

    public void MarkLevel1Complete()
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        currentData.level1Complete = true;
        currentData.electricBoxFixed = true;
        currentData.pcFixed = true;
        RecordBestDay(1);
        SaveGame();
    }

    public int GetRequiredXPForNextLevel()
    {
        return Mathf.Max(50, currentData.playerLevel * xpPerLevel);
    }

    public int CurrentDay => currentData != null ? Mathf.Max(1, currentData.currentDay) : 1;

    public void AdvanceDay(int nextDayNumber)
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        currentData.currentDay = nextDayNumber;
        currentData.dayStartCash = currentData.playerCash;
        currentData.hasDayStartCashSnapshot = true;
        SaveGame();
    }

    public void RecordDayStartSnapshot()
    {
        if (currentData == null) currentData = new WorkshopSaveData();
        currentData.dayStartCash = currentData.playerCash;
        currentData.hasDayStartCashSnapshot = true;
        CaptureCurrentState();
        dayStartSnapshotJson = JsonUtility.ToJson(currentData);
    }

    public bool PrepareDayStartSceneRetry()
    {
        if (string.IsNullOrEmpty(dayStartSnapshotJson))
        {
            Debug.LogError("[SaveManager] No day-start snapshot available. Retry cancelled to avoid loading failed-attempt progress.", this);
            return false;
        }
        pendingRetryJson = dayStartSnapshotJson;
        pendingRetrySlot = activeSlot;
        return true;
    }
    public void RestoreDayStartCash()
    {
        if (currentData == null) return;
        currentData.playerCash = currentData.dayStartCash;
        if (ecoLedger != null) ecoLedger.UpdateCashUI();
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
            accreditationHudText.text = $"Workshop Level: {currentData.playerLevel} ({CurrentTierName}) - {currentData.currentXP}/{GetRequiredXPForNextLevel()} XP\n{toolStatus}\nCash: ${currentData.playerCash}";
        }
    }

    private static string GetZoneId(WorkshopDropZone zone)
    {
        string path = zone.name;
        Transform p = zone.transform.parent;
        while (p != null) { path = p.name + "/" + path; p = p.parent; }
        return path;
    }

    private static bool IsShelfZone(WorkshopDropZone zone)
    {
        return !zone.isWorkbenchZone && !zone.isTrashBin && !zone.isInboxTray && !zone.isDeliveryTray && !zone.isInventoryDeposit;
    }

    private void CaptureCurrentState()
    {
        CheckToolUnlocks();
        if (UpgradeManager.Instance != null)
        {
            currentData.purchasedUpgradeIds = UpgradeManager.Instance.ExportPurchasedIds();
        }
        if (summaryController != null)
        {
            summaryController.totalEcoPoints = currentData.totalEcoPoints;
        }
        if (ecoLedger != null)
        {
            currentData.savedEWasteKg = ecoLedger.totalEWastePreventedKg;
            currentData.savedCarbonKg = ecoLedger.totalCarbonSavedKg;
            currentData.savedLifespanYears = ecoLedger.totalLifespanAddedYears;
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
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null)
        {
            currentData.savedInventory.Clear();
            foreach (var kvp in partsBin.inventoryCounts)
            {
                currentData.savedInventory.Add(new SavedPartCount { partID = kvp.Key, amount = kvp.Value });
            }
        }
        currentData.savedShelfItemNames.Clear();
        currentData.savedShelfZoneIds.Clear();
        if (currentData.savedShelfItemStates == null) currentData.savedShelfItemStates = new List<SavedCustomerItemState>();
        currentData.savedShelfItemStates.Clear();
        WorkshopDropZone[] dropZones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
        foreach (WorkshopDropZone zone in dropZones)
        {
            ItemPickupController itemToSave = zone.isWorkbenchZone ? zone.customerItem : zone.currentItem;
            if ((IsShelfZone(zone) || zone.isInboxTray || zone.isWorkbenchZone) && itemToSave != null && itemToSave.isCustomerItem)
            {
                ItemDataHandler handler = itemToSave.GetComponent<ItemDataHandler>();
                if (handler != null && handler.loadedData != null)
                {
                    currentData.savedShelfItemNames.Add(handler.loadedData.itemName);
                    currentData.savedShelfZoneIds.Add(GetZoneId(zone));

                    SurfaceCleaning sc = itemToSave.GetComponent<SurfaceCleaning>();
                    DirtyObject dirty = itemToSave.GetComponent<DirtyObject>();
                    bool useSavedBase = itemToSave.isPickedUp || itemToSave.IsTransitioning;
                    currentData.savedShelfItemStates.Add(new SavedCustomerItemState
                    {
                        hasPosition = zone.isWorkbenchZone,
                        position = useSavedBase ? itemToSave.OriginalTablePosition : itemToSave.transform.position,
                        rotation = useSavedBase ? itemToSave.OriginalTableRotation : itemToSave.transform.rotation,
                        startingDirtLevel = handler.loadedData.startingDirtLevel,
                        cleanProgress = sc != null ? sc.cleanProgress : (1f - handler.loadedData.startingDirtLevel),
                        isClean = sc != null && sc.isClean,
                        hasNoiseSeed = dirty != null && dirty.IsReady,
                        noiseSeed = dirty != null ? dirty.NoiseSeed : 0f
                    });
                }
            }
        }
        currentData.savedShelfDonors.Clear();
        foreach (WorkshopDropZone zone in dropZones)
        {
            ItemPickupController itemToSave = zone.isWorkbenchZone ? zone.donorItem : zone.currentItem;
            if ((!IsShelfZone(zone) && !zone.isWorkbenchZone) || itemToSave == null || itemToSave.isCustomerItem) continue;
            DonorDevice donor = itemToSave.GetComponent<DonorDevice>();
            if (donor == null || string.IsNullOrEmpty(donor.prefabKey)) continue;
            string states = "";
            foreach (ReplaceableComponent comp in donor.GetComponentsInChildren<ReplaceableComponent>(true))
            {
                states += comp.currentState == ReplaceableComponent.ComponentState.Repaired ? 'R' : (comp.currentState == ReplaceableComponent.ComponentState.Harvested ? 'H' : 'D');
            }
            currentData.savedShelfDonors.Add(new SavedDonorItem { prefabKey = donor.prefabKey, zoneId = GetZoneId(zone), componentStates = states });
        }
    }

    public void SaveGame(int overrideSlot = -1)
    {
        int targetSlot = overrideSlot >= 0 ? overrideSlot : activeSlot;
        string targetPath = GetSlotPath(targetSlot);

        CaptureCurrentState();
        string json = JsonUtility.ToJson(currentData, true);
        File.WriteAllText(targetPath, json);
        UpdateAccreditationHUD();
        Debug.Log($"[SaveManager] Game Saved to Slot {targetSlot} at: {targetPath}");
    }

    public void LoadGame()
    {
        bool restoringRetry = !string.IsNullOrEmpty(pendingRetryJson) && pendingRetrySlot == activeSlot;
        if (!restoringRetry && !File.Exists(saveFilePath))
        {
            Debug.Log($"[SaveManager] No existing save file found for Slot {activeSlot}. Starting fresh session.");
            currentData = new WorkshopSaveData();
            CheckToolUnlocks();
            if (ecoLedger != null) ecoLedger.UpdateCashUI();
            WorkshopCustomizationManager freshDecorMgr = FindFirstObjectByType<WorkshopCustomizationManager>();
            if (freshDecorMgr != null) freshDecorMgr.ApplySavedDecorStates();
            SaveGame();
            return;
        }
        try
        {
            string json = restoringRetry ? pendingRetryJson : File.ReadAllText(saveFilePath);
            pendingRetryJson = null;
            currentData = JsonUtility.FromJson<WorkshopSaveData>(json);
            CheckToolUnlocks();
            if (UpgradeManager.Instance != null)
            {
                UpgradeManager.Instance.LoadPurchasedIds(currentData.purchasedUpgradeIds);
            }
            if (summaryController != null) summaryController.totalEcoPoints = currentData.totalEcoPoints;
            if (ecoLedger != null)
            {
                ecoLedger.totalEWastePreventedKg = currentData.savedEWasteKg;
                ecoLedger.totalCarbonSavedKg = currentData.savedCarbonKg;
                ecoLedger.totalLifespanAddedYears = currentData.savedLifespanYears;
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
                    if (matchedJob != null) restoredJobs.Add(jobManager.CreateJobEntry(matchedJob));
                }
                if (restoredJobs.Count > 0)
                {
                    List<ItemData> currentQueue = jobManager.GetCurrentJobs();
                    currentQueue.Clear();
                    currentQueue.AddRange(restoredJobs);
                    jobManager.FillJobSlots();
                }
            }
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
                                partsBin.UpdateButtonVisuals();
                DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
                if (drawer != null) drawer.SyncPhysicalInventory();
            }
            if (jobManager != null && currentData.savedShelfItemNames != null && currentData.savedShelfItemNames.Count > 0)
            {
                WorkshopDropZone[] dropZones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
                int itemIndex = 0;
                int restoredCount = 0;
                bool hasZoneIds = currentData.savedShelfZoneIds != null && currentData.savedShelfZoneIds.Count == currentData.savedShelfItemNames.Count;
                bool hasItemStates = currentData.savedShelfItemStates != null && currentData.savedShelfItemStates.Count == currentData.savedShelfItemNames.Count;

                for (int i = 0; i < currentData.savedShelfItemNames.Count; i++)
                {
                    WorkshopDropZone zone = null;
                    if (hasZoneIds)
                    {
                        foreach (WorkshopDropZone z in dropZones)
                        {
                            bool canPlace = z.isWorkbenchZone ? !z.HasCustomerItem : !z.IsOccupied;
                            if (canPlace && (IsShelfZone(z) || z.isInboxTray || z.isWorkbenchZone) && GetZoneId(z) == currentData.savedShelfZoneIds[i]) { zone = z; break; }
                        }
                    }
                    if (zone == null)
                    {
                        foreach (WorkshopDropZone z in dropZones)
                        {
                            if (!z.IsOccupied && IsShelfZone(z)) { zone = z; break; }
                        }
                    }
                    if (zone == null) continue;

                    string itemNameToSpawn = currentData.savedShelfItemNames[i];
                    ItemData jobData = jobManager.jobDatabase.Find(j => j != null && j.itemName == itemNameToSpawn);
                    GameObject prefabToSpawn = (jobData != null && jobData.itemPrefab != null) ? jobData.itemPrefab : jobManager.itemPrefab;
                    if (jobData == null || prefabToSpawn == null) continue;

                    Transform spawnPoint = zone.dropPoint != null ? zone.dropPoint : zone.transform;
                    Vector3 spawnPos = spawnPoint.position;
                    Quaternion spawnRot = spawnPoint.rotation;
                    if (zone.isWorkbenchZone) spawnPos += new Vector3(-0.2f, 0f, 0f);
                    if (hasItemStates && currentData.savedShelfItemStates[i].hasPosition)
                    {
                        spawnPos = currentData.savedShelfItemStates[i].position;
                        spawnRot = currentData.savedShelfItemStates[i].rotation;
                    }
                    GameObject restoredItem = Instantiate(prefabToSpawn, spawnPos, spawnRot);
                    restoredItem.transform.SetParent(spawnPoint);

                    ItemData runtimeJobData = Instantiate(jobData);
                    runtimeJobData.name = jobData.name;
                    if (hasItemStates)
                    {
                        runtimeJobData.startingDirtLevel = currentData.savedShelfItemStates[i].startingDirtLevel;
                    }

                    ItemDataHandler dataHandler = restoredItem.GetComponent<ItemDataHandler>();
                    if (dataHandler != null)
                    {
                        dataHandler.loadedData = runtimeJobData;
                        dataHandler.ApplyDataToItem();
                    }

                    if (hasItemStates)
                    {
                        SavedCustomerItemState itemState = currentData.savedShelfItemStates[i];
                        DirtyObject dirty = restoredItem.GetComponent<DirtyObject>();
                        if (dirty != null && itemState.hasNoiseSeed)
                        {
                            dirty.Initialize();
                            dirty.SetNoiseSeed(itemState.noiseSeed);
                        }
                        SurfaceCleaning sc = restoredItem.GetComponent<SurfaceCleaning>();
                        if (sc != null)
                        {
                            sc.RestoreSavedCleanState(itemState.startingDirtLevel, itemState.cleanProgress, itemState.isClean);
                        }
                    }

                    ReplaceableComponent[] components = restoredItem.GetComponentsInChildren<ReplaceableComponent>(true);
                    foreach (ReplaceableComponent comp in components)
                    {
                        comp.InitializeState(ReplaceableComponent.ComponentState.Damaged);
                    }

                    ItemPickupController pickupCtrl = restoredItem.GetComponent<ItemPickupController>();
                    if (pickupCtrl != null)
                    {
                        pickupCtrl.isCustomerItem = true;
                        pickupCtrl.UpdateBaseTablePosition(spawnPos, spawnRot);
                        pickupCtrl.viewManager = jobManager.viewManager;
                        pickupCtrl.inspectionPoint = jobManager.sceneInspectionPoint;
                        pickupCtrl.tableCollider = jobManager.workbenchTableCollider;
                        zone.SetOccupied(pickupCtrl);
                                                if (zone.isInboxTray || zone.isWorkbenchZone)
                        {
                            jobManager.currentActiveItem = restoredItem;
                            ItemDataHandler dh = restoredItem.GetComponent<ItemDataHandler>();
                            if (dh != null && dh.loadedData != null)
                            {
                                jobManager.SetActiveJobData(dh.loadedData);
                            }
                            else
                            {
                                jobManager.UpdateActiveJobIndicator();
                            }
                        }
                    }
                    restoredCount++;
                }
                itemIndex = restoredCount;
                Debug.Log($"[SaveManager] Restored {itemIndex} physical items onto workshop shelves/workbench!");
            }
            if (currentData.savedShelfDonors != null && currentData.savedShelfDonors.Count > 0)
            {
                WorkshopDropZone[] donorZones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
                foreach (SavedDonorItem saved in currentData.savedShelfDonors)
                {
                    GameObject donorPrefab = StorageLocker.FindDonorPrefab(saved.prefabKey);
                    if (donorPrefab == null) { Debug.LogWarning($"[SaveManager] Could not find donor prefab '{saved.prefabKey}' to restore."); continue; }

                    WorkshopDropZone zone = null;
                    foreach (WorkshopDropZone z in donorZones)
                    {
                        bool canPlace = z.isWorkbenchZone ? !z.HasDonorItem : !z.IsOccupied;
                        if (canPlace && (IsShelfZone(z) || z.isWorkbenchZone) && GetZoneId(z) == saved.zoneId) { zone = z; break; }
                    }
                    if (zone == null)
                    {
                        foreach (WorkshopDropZone z in donorZones)
                        {
                            if (!z.IsOccupied && IsShelfZone(z)) { zone = z; break; }
                        }
                    }
                    if (zone == null) continue;

                    Transform spawnPoint = zone.dropPoint != null ? zone.dropPoint : zone.transform;
                    Vector3 spawnPos = spawnPoint.position;
                    if (zone.isWorkbenchZone) spawnPos += new Vector3(0.2f, 0f, 0f);
                    GameObject restoredDonor = Instantiate(donorPrefab, spawnPos, spawnPoint.rotation);
                    restoredDonor.transform.SetParent(spawnPoint);

                    DonorDevice donorScript = restoredDonor.GetComponent<DonorDevice>();
                    if (donorScript != null) donorScript.prefabKey = saved.prefabKey;

                    ReplaceableComponent[] comps = restoredDonor.GetComponentsInChildren<ReplaceableComponent>(true);
                    string states = saved.componentStates ?? "";
                    for (int c = 0; c < comps.Length && c < states.Length; c++)
                    {
                        comps[c].InitializeState(states[c] == 'R' ? ReplaceableComponent.ComponentState.Repaired : (states[c] == 'H' ? ReplaceableComponent.ComponentState.Harvested : ReplaceableComponent.ComponentState.Damaged));
                    }

                    ItemPickupController donorPickup = restoredDonor.GetComponent<ItemPickupController>();
                    if (donorPickup != null && jobManager != null)
                    {
                        donorPickup.isCustomerItem = false;
                        donorPickup.UpdateBaseTablePosition(spawnPos, spawnPoint.rotation);
                        donorPickup.viewManager = jobManager.viewManager;
                        donorPickup.inspectionPoint = jobManager.sceneInspectionPoint;
                        donorPickup.tableCollider = jobManager.workbenchTableCollider;
                        zone.SetOccupied(donorPickup);
                        if (zone.isWorkbenchZone) jobManager.currentDonorItem = restoredDonor;
                    }
                }
            }
            if (!currentData.hasDayStartCashSnapshot && currentData.dayStartCash == 0 && currentData.playerCash > 0)
            {
                currentData.dayStartCash = currentData.playerCash;
            }
            WorkshopCustomizationManager decorMgr = FindFirstObjectByType<WorkshopCustomizationManager>();
            if (decorMgr != null) decorMgr.ApplySavedDecorStates();
            UpdateAccreditationHUD();
            Debug.Log($"[SaveManager] Save Loaded from Slot {activeSlot}! Level: {currentData.playerLevel} | Cash: ${currentData.playerCash} | Day: {CurrentDay}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to load save file for Slot {activeSlot}: {e.Message}");
        }
    }

    public void DeleteSaveFile()
    {
        if (File.Exists(saveFilePath)) File.Delete(saveFilePath);
        currentData = new WorkshopSaveData();
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.LoadPurchasedIds(null);
        }
        if (summaryController != null) summaryController.totalEcoPoints = 0;
        if (ecoLedger != null)
        {
            ecoLedger.totalEWastePreventedKg = 0f;
            ecoLedger.totalCarbonSavedKg = 0f;
            ecoLedger.totalLifespanAddedYears = 0f;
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
                DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
                if (drawer != null) drawer.SyncPhysicalInventory();
        }
        WorkshopCustomizationManager resetDecorMgr = FindFirstObjectByType<WorkshopCustomizationManager>();
        if (resetDecorMgr != null) resetDecorMgr.ApplySavedDecorStates();
        UpdateAccreditationHUD();
        Debug.Log($"[SaveManager] Save file deleted for Slot {activeSlot}! Reset to Level 1, $0 Cash, and Empty Inventory.");
    }

    private void OnApplicationQuit()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Main_Menu")
        {
            SaveGame(activeSlot);
        }
    }
}

