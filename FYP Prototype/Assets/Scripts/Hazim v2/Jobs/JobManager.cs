using System;
using UnityEngine;
using System.Collections.Generic;

public class JobManager : MonoBehaviour
{
    [Header("PCG Job Data (From Algorithm Team)")]
    [Tooltip("Drag your different ItemData ScriptableObjects here.")]
    public List<ItemData> jobDatabase;
    private List<ItemData> currentJobs = new List<ItemData>();

    [Header("Job Dirt Randomization")]
    [Tooltip("Randomizes startingDirtLevel on a runtime copy of each ItemData so job items vary without modifying the asset files.")]
    public bool randomizeJobDirt = true;
    public Vector2 jobDirtRange = new Vector2(0.3f, 1.0f);

    [Header("Upcycling Challenge Quests")]
    [Tooltip("When enabled, jobs can roll as highlighted [UPCYCLE CHALLENGE] orders for bonus rewards.")]
    public bool enableUpcycleChallenges = true;
    [Range(0f, 1f)]
    public float upcycleChallengeChance = 0.35f;
    [Tooltip("Ensures at least 1 of the 3 job board slots is always an Upcycling Challenge.")]
    public bool guaranteeOneUpcycleOnBoard = true;
    public float upcyclePayoutMultiplier = 1.5f;
    public int upcycleBonusEcoPoints = 30;

    [Header("Spawning Setup")]
    [Tooltip("Drag your TestItem_Cube PREFAB here, not the one in the scene.")]
    public GameObject itemPrefab;
    
    [Tooltip("The drop zone configured as the Customer Inbox Tray.")]
    public WorkshopDropZone customerInboxZone;

    [Header("Scene References for Spawned Item")]
    [Tooltip("Drag the InspectionPoint (child of your Workbench Camera) here.")]
    public Transform sceneInspectionPoint;
    [Tooltip("Drag your Workbench Table (with the BoxCollider) here.")]
    public Collider workbenchTableCollider;

    [HideInInspector]
    public GameObject currentActiveItem;

    [HideInInspector]
    public GameObject currentDonorItem;

    [Header("System References")]
    public WorkshopViewManager viewManager;

    [Header("Abort Job Penalty (A17)")]
    public int abortCashPenalty = 50;
    public int abortEcoPenalty = 20;

    [Header("Feature 28: Active Job Indicator & Limit")]
    [Tooltip("Optional HUD or world-space UI text displaying the currently active job name and status.")]
    public TMPro.TMP_Text activeJobIndicatorText;
    
    // Tracks the accepted ItemData for the single active customer job
    private ItemData currentActiveJobData;
    public ItemData CurrentActiveJobData => currentActiveJobData;

    // Anti-repeat tracking for customer dialogues per item shop type
    private readonly Dictionary<DeliveryShopType, int> lastDialogueIndexByShop = new Dictionary<DeliveryShopType, int>();

    public static event Action<ItemData> OnJobAccepted;
    public static event Action OnJobCleared;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        GenerateNewJobs();
        UpdateActiveJobIndicator();
    }

    private ItemData CreateJobEntry(ItemData template)
    {
        if (template == null) return null;
        ItemData instance = Instantiate(template);
        instance.name = template.name;
        if (randomizeJobDirt)
        {
            float minDirt = Mathf.Clamp01(Mathf.Min(jobDirtRange.x, jobDirtRange.y));
            float maxDirt = Mathf.Clamp01(Mathf.Max(jobDirtRange.x, jobDirtRange.y));
            instance.startingDirtLevel = UnityEngine.Random.Range(minDirt, maxDirt);
        }

        AssignRandomCustomerDialogue(instance);
        AssignUpcycleChallenge(instance, force: false);
        return instance;
    }

    private void AssignUpcycleChallenge(ItemData jobInstance, bool force)
    {
        if (jobInstance == null) return;

        jobInstance.upcycleChallenge = UpcycleChallengeType.None;
        jobInstance.targetPaintColorName = "";
        jobInstance.targetPaintColor = Color.white;
        jobInstance.upcycleRewardMultiplier = Mathf.Max(1f, upcyclePayoutMultiplier);
        jobInstance.upcycleBonusEcoPoints = Mathf.Max(0, upcycleBonusEcoPoints);
        jobInstance.lastUpcycleCompleted = false;

        if (!enableUpcycleChallenges) return;
        if (!force && UnityEngine.Random.value > upcycleChallengeChance) return;

        SaveManager save = FindFirstObjectByType<SaveManager>();
        bool sprayUnlocked = save != null && save.IsToolUnlocked(2);
        bool salvageUnlocked = save == null || save.currentData == null || save.currentData.playerLevel >= 2;

        List<UpcycleChallengeType> eligible = new List<UpcycleChallengeType>
        {
            UpcycleChallengeType.ShowroomQuality
        };
        if (sprayUnlocked) eligible.Add(UpcycleChallengeType.CustomPaintColor);
        if (salvageUnlocked) eligible.Add(UpcycleChallengeType.SalvagePartOnly);

        UpcycleChallengeType picked = eligible[UnityEngine.Random.Range(0, eligible.Count)];
        jobInstance.upcycleChallenge = picked;

        if (picked == UpcycleChallengeType.CustomPaintColor)
        {
            var swatches = ItemData.GetDefaultUpcyclePaintSwatches();
            var swatch = swatches[UnityEngine.Random.Range(0, swatches.Length)];
            jobInstance.targetPaintColorName = swatch.name;
            jobInstance.targetPaintColor = swatch.color;
        }
    }

    private void EnsureGuaranteedUpcycleOnBoard()
    {
        if (!enableUpcycleChallenges || !guaranteeOneUpcycleOnBoard || currentJobs == null || currentJobs.Count == 0)
            return;

        for (int i = 0; i < currentJobs.Count; i++)
        {
            if (currentJobs[i] != null && currentJobs[i].IsUpcycleChallenge)
                return;
        }

        int slotIndex = UnityEngine.Random.Range(0, currentJobs.Count);
        if (currentJobs[slotIndex] != null)
        {
            AssignUpcycleChallenge(currentJobs[slotIndex], force: true);
        }
    }

    private void AssignRandomCustomerDialogue(ItemData jobInstance)
    {
        if (jobInstance == null) return;

        List<CustomerDialogueEntry> pool = jobInstance.GetDialoguePool();
        if (pool == null || pool.Count == 0)
        {
            jobInstance.activeCustomerName = string.Empty;
            jobInstance.activeCustomerDialogue = jobInstance.itemDescription;
            return;
        }

        int pickedIndex = UnityEngine.Random.Range(0, pool.Count);
        if (pool.Count > 1 && lastDialogueIndexByShop.TryGetValue(jobInstance.destinationShop, out int lastIndex) && pickedIndex == lastIndex)
        {
            pickedIndex = (pickedIndex + UnityEngine.Random.Range(1, pool.Count)) % pool.Count;
        }

        lastDialogueIndexByShop[jobInstance.destinationShop] = pickedIndex;
        CustomerDialogueEntry selected = pool[pickedIndex];
        jobInstance.activeCustomerName = selected.customerName;
        jobInstance.activeCustomerDialogue = selected.dialogueLine;
    }

    private bool IsJobOnBoard(ItemData candidate)
    {
        if (candidate == null) return false;
        return currentJobs.Exists(j => j != null && j.itemName == candidate.itemName);
    }

    public void GenerateNewJobs()
    {
        currentJobs.Clear();
        
        if (jobDatabase == null || jobDatabase.Count == 0)
        {
            Debug.LogWarning("[Job Manager] Job Database is empty! Cannot generate jobs.");
            return;
        }

        List<ItemData> shuffledJobs = jobDatabase.FindAll(j => j != null);
        
        for (int i = shuffledJobs.Count - 1; i > 0; i--)
        {
            int randomIndex = UnityEngine.Random.Range(0, i + 1);
            ItemData temp = shuffledJobs[i];
            shuffledJobs[i] = shuffledJobs[randomIndex];
            shuffledJobs[randomIndex] = temp;
        }

        int jobsToPick = Mathf.Min(3, shuffledJobs.Count);
        for (int i = 0; i < jobsToPick; i++)
        {
            currentJobs.Add(CreateJobEntry(shuffledJobs[i]));
        }

        EnsureGuaranteedUpcycleOnBoard();
        Debug.Log($"[Job Manager] Generated {currentJobs.Count} randomized jobs for the Job Board.");
    }

    public void FillJobSlots(int target = 3)
    {
        if (jobDatabase == null) return;
        List<ItemData> candidates = jobDatabase.FindAll(j => j != null && !IsJobOnBoard(j));
        while (currentJobs.Count < target && candidates.Count > 0)
        {
            int r = UnityEngine.Random.Range(0, candidates.Count);
            currentJobs.Add(CreateJobEntry(candidates[r]));
            candidates.RemoveAt(r);
        }
        EnsureGuaranteedUpcycleOnBoard();
    }

    public List<ItemData> GetCurrentJobs()
    {
        return currentJobs;
    }

    private void ReplaceJobAt(int index)
    {
        ItemData accepted = currentJobs[index];
        List<ItemData> candidates = jobDatabase.FindAll(j => j != null && !IsJobOnBoard(j));
        if (candidates.Count == 0) candidates = jobDatabase.FindAll(j => j != null && (accepted == null || j.itemName != accepted.itemName));
        if (candidates.Count == 0)
        {
            currentJobs.RemoveAt(index);
            return;
        }
        currentJobs[index] = CreateJobEntry(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
        EnsureGuaranteedUpcycleOnBoard();
        Debug.Log($"[Job Manager] Board refreshed: slot {index} is now {currentJobs[index].itemName}.");
    }

    public bool HasAbortableJob()
    {
        return HasActiveCustomerJob();
    }

    /// <summary>
    /// Checks if a customer job is currently active or present anywhere in the workshop.
    /// (F28: Enforces a strict 1 active customer job limit).
    /// </summary>
    public bool HasActiveCustomerJob()
    {
        if (currentActiveItem != null) return true;

        // Verify across carried items or workshop drop zones
        PlayerCarryController carry = FindFirstObjectByType<PlayerCarryController>();
        if (carry != null && carry.HeldItem != null && carry.HeldItem.isCustomerItem) return true;

        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (zone.currentItem != null && zone.currentItem.isCustomerItem) return true;
            if (zone.customerItem != null && zone.customerItem.isCustomerItem) return true;
        }

        return false;
    }

    public void SetActiveJobData(ItemData jobData)
    {
        currentActiveJobData = jobData;
        UpdateActiveJobIndicator();
    }

    public void ClearActiveJob()
    {
        currentActiveItem = null;
        currentActiveJobData = null;
        UpdateActiveJobIndicator();
        OnJobCleared?.Invoke();
    }

    public void UpdateActiveJobIndicator()
    {
        bool hasJob = HasActiveCustomerJob();
        string jobName = currentActiveJobData != null 
            ? currentActiveJobData.itemName 
            : (currentActiveItem != null ? currentActiveItem.name.Replace("(Clone)", "").Trim() : "None");

        if (activeJobIndicatorText != null)
        {
            if (hasJob)
            {
                if (currentActiveJobData != null)
                {
                    string hex = currentActiveJobData.GetMarkerColorHex();
                    string shopName = currentActiveJobData.GetDestinationShopDisplayName();
                    string upcycleLine = currentActiveJobData.IsUpcycleChallenge
                        ? $"\n<color=#FFD166>★ UPCYCLE: {currentActiveJobData.GetUpcycleChallengeSummary()}</color>"
                        : "";
                    activeJobIndicatorText.text = $"ACTIVE JOB: {jobName} (${currentActiveJobData.basePayout}) -> <color=#{hex}>{shopName}</color>{upcycleLine}";
                }
                else
                {
                    activeJobIndicatorText.text = $"ACTIVE JOB: {jobName}";
                }
            }
            else
            {
                activeJobIndicatorText.text = "ACTIVE JOB: None (Visit PC)";
            }
        }
    }

    public void AbortJob()
    {
        if (!HasActiveCustomerJob() && currentActiveItem == null)
        {
            Debug.Log("[Job Manager] No active job to abort.");
            return;
        }

        GameObject itemToAbort = currentActiveItem;
        if (itemToAbort == null)
        {
            PlayerCarryController carry = FindFirstObjectByType<PlayerCarryController>();
            if (carry != null && carry.HeldItem != null && carry.HeldItem.isCustomerItem)
            {
                itemToAbort = carry.HeldItem.gameObject;
            }
        }

        if (itemToAbort == null)
        {
            foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
            {
                if (zone.customerItem != null && zone.customerItem.isCustomerItem)
                {
                    itemToAbort = zone.customerItem.gameObject;
                    break;
                }
                if (zone.currentItem != null && zone.currentItem.isCustomerItem)
                {
                    itemToAbort = zone.currentItem.gameObject;
                    break;
                }
            }
        }

        if (itemToAbort != null)
        {
            DisassemblyController disasm = itemToAbort.GetComponent<DisassemblyController>();
            if (disasm != null)
            {
                disasm.SweepDetachedParts();
            }

            ItemPickupController pickup = itemToAbort.GetComponent<ItemPickupController>();
            foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
            {
                if (pickup != null && (zone.currentItem == pickup || zone.customerItem == pickup))
                {
                    zone.ClearOccupancy(pickup);
                }
            }
            Destroy(itemToAbort);
        }

        ClearActiveJob();

        SaveManager save = FindFirstObjectByType<SaveManager>();
        if (save != null)
        {
            save.currentData.playerCash = Mathf.Max(0, save.currentData.playerCash - abortCashPenalty);
            if (save.summaryController != null)
            {
                save.summaryController.totalEcoPoints = Mathf.Max(0, save.summaryController.totalEcoPoints - abortEcoPenalty);
            }
            save.currentData.totalEcoPoints = Mathf.Max(0, save.currentData.totalEcoPoints - abortEcoPenalty);
            save.UpdateAccreditationHUD();
            save.SaveGame();
        }
        if (viewManager != null) viewManager.RefreshCursorState();
        Debug.Log($"[Job Manager] Job aborted. Penalty: -${abortCashPenalty}, -{abortEcoPenalty} Eco-Points.");
    }

    public void AcceptJob(int index)
    {
        if (index < 0 || index >= currentJobs.Count || currentJobs[index] == null) return;

        // F28: Strict limit to 1 active customer job until finished or aborted
        if (HasActiveCustomerJob())
        {
            Debug.LogWarning("[Job Manager] Job limit reached! You already have an active customer job in the workshop. Finish or abort it first.");
            return;
        }

        if (customerInboxZone != null && customerInboxZone.IsOccupied)
        {
            Debug.LogWarning("[Job Manager] Inbox is full! Move the current item off the tray first.");
            return;
        }
        Transform spawnPoint = customerInboxZone != null ? customerInboxZone.dropPoint : this.transform;
        GameObject prefabToSpawn = currentJobs[index].itemPrefab != null ? currentJobs[index].itemPrefab : itemPrefab;
        if (prefabToSpawn == null)
        {
            Debug.LogWarning("[Job Manager] No prefab on ItemData or JobManager default itemPrefab!");
            return;
        }
        currentActiveItem = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);
        currentActiveItem.transform.SetParent(spawnPoint);
        ItemDataHandler dataHandler = currentActiveItem.GetComponent<ItemDataHandler>();
        if (dataHandler != null) 
        {
            dataHandler.loadedData = currentJobs[index];
            dataHandler.ApplyDataToItem();
        } 
        ReplaceableComponent[] components = currentActiveItem.GetComponentsInChildren<ReplaceableComponent>(true);
        foreach (ReplaceableComponent comp in components)
        {
            comp.InitializeState(ReplaceableComponent.ComponentState.Damaged);
        }

        ItemPickupController pickupCtrl = currentActiveItem.GetComponent<ItemPickupController>();
        if (pickupCtrl != null)
        {
            pickupCtrl.isCustomerItem = true; 
            pickupCtrl.UpdateBaseTablePosition(spawnPoint.position, spawnPoint.rotation);
            pickupCtrl.viewManager = viewManager;
            pickupCtrl.inspectionPoint = sceneInspectionPoint;
            pickupCtrl.tableCollider = workbenchTableCollider;

            if (customerInboxZone != null)
            {
                customerInboxZone.SetOccupied(pickupCtrl);
            }
        }
        ItemData acceptedJob = currentJobs[index];
        SetActiveJobData(acceptedJob);
        OnJobAccepted?.Invoke(acceptedJob);
        Debug.Log($"[Job Manager] Job Accepted: {acceptedJob.itemName} (Deliver to {acceptedJob.GetDestinationShopDisplayName()}, ${acceptedJob.basePayout}). Spawned on Customer Inbox Tray!");
        ReplaceJobAt(index);
    }
}
