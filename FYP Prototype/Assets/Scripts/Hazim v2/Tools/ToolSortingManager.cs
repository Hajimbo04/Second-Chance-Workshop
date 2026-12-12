using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central manager for the tool organization and packing challenge (Phase 1).
/// Tracks total tools sorted across all ToolPlacementZones, checks quotas against shift rules,
/// and awards eco/efficiency bonuses upon completion.
/// </summary>
public class ToolSortingManager : MonoBehaviour
{
    public static ToolSortingManager Instance { get; private set; }

    [System.Serializable]
    public class DaySortingQuota
    {
        public int dayNumber = 1;
        public int requiredToolsToOrganize = 15;
        public int organizationBonusCash = 30;
        public int organizationBonusEcoPoints = 50;
    }

    [Header("Sorting Completion Eco Reward")]
    [Tooltip("When enabled, awards a fixed Eco Points bonus (default +5 EP) after sorting all screwdrivers.")]
    public bool useFixedSortingEcoReward = true;
    [Tooltip("Eco Points awarded upon completing the screwdriver sorting task.")]
    public int sortingCompletionEcoPoints = 5;

    [Header("Day Sorting Quotas")]
    [Tooltip("When enabled, automatically syncs the required quota to the actual number of SortableTools present in the scene.")]
    public bool syncQuotaToSceneTools = true;
    public List<DaySortingQuota> dayQuotas = new List<DaySortingQuota>()
    {
        new DaySortingQuota { dayNumber = 1, requiredToolsToOrganize = 15, organizationBonusCash = 30, organizationBonusEcoPoints = 5 },
        new DaySortingQuota { dayNumber = 2, requiredToolsToOrganize = 30, organizationBonusCash = 50, organizationBonusEcoPoints = 5 },
        new DaySortingQuota { dayNumber = 3, requiredToolsToOrganize = 50, organizationBonusCash = 80, organizationBonusEcoPoints = 5 }
    };

    [Header("Current Progress (Read Only)")]
    [SerializeField] private int toolsSortedCount = 0;
    [SerializeField] private int currentRequiredQuota = 15;
    [SerializeField] private bool hasAwardedBonusToday = false;
    private bool hasExplicitDailyQuota = false;

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public SaveManager saveManager;
    public EcoLedgerManager ecoLedger;

    public int ToolsSorted => toolsSortedCount;
    public int ToolsRequired => currentRequiredQuota;
    private bool debugSortingCompleted;
    public float Progress => debugSortingCompleted ? 1f : currentRequiredQuota > 0 ? Mathf.Clamp01((float)toolsSortedCount / currentRequiredQuota) : 1f;
    public bool IsQuotaMet => debugSortingCompleted || toolsSortedCount >= currentRequiredQuota;
    public bool HasCompletedSorting => hasAwardedBonusToday;

    public static event Action<int, int, float> OnSortingProgressChanged; // (sorted, required, normalizedProgress)
    public static event Action<int> OnSortingQuotaAchieved;                // (bonusCashAwarded)
    public static event Action<int> OnSortingEcoRewardAwarded;             // (bonusEcoPointsAwarded)

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();

        InitializeDayQuota();
        SyncQuotaToSceneTools();
    }

    private void OnEnable()
    {
        ToolPlacementZone.OnToolPlacedInZone += HandleToolPlaced;
        ToolPlacementZone.OnToolRemovedFromZone += HandleToolRemoved;
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
    }

    private void OnDisable()
    {
        ToolPlacementZone.OnToolPlacedInZone -= HandleToolPlaced;
        ToolPlacementZone.OnToolRemovedFromZone -= HandleToolRemoved;
        ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        hasAwardedBonusToday = false;
        debugSortingCompleted = false;
        if (!hasExplicitDailyQuota)
        {
            InitializeDayQuota();
            SyncQuotaToSceneTools();
        }
        else
        {
            RecalculateGlobalSortedCount();
        }
    }

    /// <summary>
    /// Called by ToolSpawnManager when a daily batch of tools (e.g. 4-10) is rolled/spawned,
    /// locking the day's sorting quota to the exact spawned count without flashing hardcoded dayQuotas.
    /// </summary>
    public void SetExpectedDailyToolCount(int count)
    {
        hasExplicitDailyQuota = count > 0;
        currentRequiredQuota = Mathf.Max(0, count);
        RecalculateGlobalSortedCount();
    }

    public void InitializeDayQuota()
    {
        int dayNum = (timerManager != null && timerManager.CurrentConfig != null)
            ? timerManager.CurrentConfig.dayNumber
            : (saveManager != null ? saveManager.CurrentDay : 1);

        DaySortingQuota quota = dayQuotas.Find(q => q.dayNumber == dayNum);
        if (quota != null)
        {
            currentRequiredQuota = quota.requiredToolsToOrganize;
        }
        else
        {
            currentRequiredQuota = Mathf.Min(54, 15 + ((dayNum - 1) * 15));
        }

        Debug.Log($"[Tool Sorting] Day {dayNum} Quota set: {currentRequiredQuota} tools must be organized.");
    }

    private void HandleToolPlaced(ToolPlacementZone zone, SortableTool tool)
    {
        RecalculateGlobalSortedCount();
    }

    private void HandleToolRemoved(ToolPlacementZone zone, SortableTool tool)
    {
        RecalculateGlobalSortedCount();
    }

    private static bool IsValidSceneTool(SortableTool tool)
    {
        return tool != null && !tool.gameObject.name.Contains("Ghost");
    }

    private int CountLiveSceneTools()
    {
        SortableTool[] tools = FindObjectsByType<SortableTool>(FindObjectsSortMode.None);
        int count = 0;
        for (int i = 0; i < tools.Length; i++)
        {
            if (IsValidSceneTool(tools[i])) count++;
        }
        int storedCount = PlayerToolInventory.Instance != null ? PlayerToolInventory.Instance.StoredCount : 0;
        return count + storedCount;
    }

    /// <summary>
    /// Checks whether all SortableTools in the scene have been neatly placed into placement zones.
    /// Returns true if every tool is in a zone, or false if any tool remains loose on the ground or carried.
    /// </summary>
    public bool AreAllToolsSorted(out int unsortedCount, out int totalCount)
    {
        SortableTool[] tools = FindObjectsByType<SortableTool>(FindObjectsSortMode.None);
        int storedCount = PlayerToolInventory.Instance != null ? PlayerToolInventory.Instance.StoredCount : 0;
        int validSceneCount = 0;
        unsortedCount = 0;

        foreach (SortableTool tool in tools)
        {
            if (!IsValidSceneTool(tool)) continue;
            validSceneCount++;
            if (!tool.IsPlacedInZone)
            {
                unsortedCount++;
            }
        }

        totalCount = validSceneCount + storedCount;
        return totalCount > 0 && unsortedCount == 0;
    }

    /// <summary>
    /// Updates currentRequiredQuota to match the actual number of SortableTools currently available in the level.
    /// </summary>
    public void SyncQuotaToSceneTools()
    {
        if (syncQuotaToSceneTools && !hasExplicitDailyQuota)
        {
            int liveTotal = CountLiveSceneTools();
            if (liveTotal > 0)
            {
                currentRequiredQuota = liveTotal;
            }
            else if (FindFirstObjectByType<ToolSpawnManager>() != null)
            {
                // Waiting for ToolSpawnManager to spawn this shift's batch; avoid showing stale 15/30 quotas
                currentRequiredQuota = 0;
            }
        }

        RecalculateGlobalSortedCount();
    }

    /// <summary>
    /// Scans all placement zones in the workshop to get the verified count of sorted tools.
    /// </summary>
    public void RecalculateGlobalSortedCount()
    {
        if (syncQuotaToSceneTools && !hasExplicitDailyQuota)
        {
            int liveTotal = CountLiveSceneTools();
            if (liveTotal > 0)
            {
                currentRequiredQuota = liveTotal;
            }
        }

        ToolPlacementZone[] zones = FindObjectsByType<ToolPlacementZone>(FindObjectsSortMode.None);
        int total = PlayerToolInventory.Instance != null ? PlayerToolInventory.Instance.StoredCount : 0;
        foreach (ToolPlacementZone z in zones)
        {
            if (z != null) total += z.PlacedCount;
        }

        toolsSortedCount = total;
        float progress = Progress;

        OnSortingProgressChanged?.Invoke(debugSortingCompleted ? Mathf.Max(toolsSortedCount, currentRequiredQuota) : toolsSortedCount, currentRequiredQuota, progress);

        if (currentRequiredQuota > 0 && toolsSortedCount > 0 && IsQuotaMet && !hasAwardedBonusToday)
        {
            AwardSortingBonus();
        }
    }

    /// <summary>Debug-only objective completion; does not move or delete physical tools.</summary>
    public void DebugCompleteSorting()
    {
        if (!Application.isPlaying) return;
        if (timerManager == null) timerManager = ShiftTimerManager.Instance;
        if (timerManager == null || timerManager.CurrentState != ShiftTimerManager.ShiftState.Active)
        {
            Debug.LogWarning("[Tool Sorting Debug] Start the shift first.", this);
            return;
        }
        debugSortingCompleted = true;
        if (!hasAwardedBonusToday) AwardSortingBonus();
        OnSortingProgressChanged?.Invoke(Mathf.Max(toolsSortedCount, currentRequiredQuota), currentRequiredQuota, 1f);
        Debug.Log("[Tool Sorting Debug] Sorting task complete. Physical tools remain available. Resets on the next shift/retry.", this);
    }

    private void AwardSortingBonus()
    {
        hasAwardedBonusToday = true;

        int dayNum = (timerManager != null && timerManager.CurrentConfig != null) ? timerManager.CurrentConfig.dayNumber : 1;
        DaySortingQuota quota = dayQuotas.Find(q => q.dayNumber == dayNum);

        int bonusCash = quota != null ? quota.organizationBonusCash : 30;
        int bonusEco = useFixedSortingEcoReward
            ? Mathf.Max(0, sortingCompletionEcoPoints)
            : (quota != null ? quota.organizationBonusEcoPoints : 5);

        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager != null)
        {
            if (bonusCash > 0) saveManager.AddCash(bonusCash);
            if (bonusEco > 0) saveManager.AddEcoPoints(bonusEco);
        }

        if (ecoLedger != null)
        {
            ecoLedger.UpdateLedgerUI();
        }

        Debug.Log($"[Tool Sorting] WORKBENCH ORGANIZED! Awarded Organization Bonus: +${bonusCash}, +{bonusEco} EP!");
        OnSortingEcoRewardAwarded?.Invoke(bonusEco);
        OnSortingQuotaAchieved?.Invoke(bonusCash);
    }
}

