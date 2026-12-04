using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages exterior street delivery markers (V2-H07 / V2-H08 / V2-L09).
/// Each day, randomly enables 4 candidate ShopDeliveryPoints from the scene and assigns
/// them 1-to-1 to the 4 job shops (Toaster, Radio, Walkman, Toy Box) with matching colors.
/// </summary>
public class DailyDeliveryManager : MonoBehaviour
{
    public static DailyDeliveryManager Instance { get; private set; }

    [System.Serializable]
    public struct ShopMarkerDefinition
    {
        public DeliveryShopType shopType;
        public string shopDisplayName;
        public string itemName;
        public Color markerColor;
    }

    [Header("Candidate Street Markers")]
    [Tooltip("Assign 4 or more ShopDeliveryPoint markers along the street. Auto-discovers all scene markers if empty.")]
    public List<ShopDeliveryPoint> candidatePoints = new List<ShopDeliveryPoint>();

    [Header("Shop Definitions (Auto-synced with JobManager if available)")]
    public List<ShopMarkerDefinition> shopDefinitions = new List<ShopMarkerDefinition>()
    {
        new ShopMarkerDefinition { shopType = DeliveryShopType.CornerKitchen, shopDisplayName = "Corner Kitchen & Home", itemName = "Toaster", markerColor = new Color(1f, 0.549f, 0f, 1f) },
        new ShopMarkerDefinition { shopType = DeliveryShopType.RetroSound, shopDisplayName = "Retro Sound & Hi-Fi", itemName = "Radio", markerColor = new Color(0.180f, 0.525f, 1f, 1f) },
        new ShopMarkerDefinition { shopType = DeliveryShopType.PocketAudio, shopDisplayName = "Pocket Audio Depot", itemName = "Walkman", markerColor = new Color(0.659f, 0.333f, 0.969f, 1f) },
        new ShopMarkerDefinition { shopType = DeliveryShopType.SunnyToyCorner, shopDisplayName = "Sunny Toy Corner", itemName = "Toy Box", markerColor = new Color(0.133f, 0.773f, 0.369f, 1f) }
    };

    [Header("Settings")]
    [Tooltip("Randomize active markers immediately on Start so markers are ready before pressing Start Day.")]
    public bool assignOnStart = true;
    [Tooltip("Re-randomize the 4 active markers whenever a new shift/day starts.")]
    public bool reassignOnEachShiftStart = true;

    public static event Action OnDailyDeliveryPointsAssigned;

    private readonly Dictionary<DeliveryShopType, ShopDeliveryPoint> activePointByShop = new Dictionary<DeliveryShopType, ShopDeliveryPoint>();
    private int lastAssignedDay = -1;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnEnable()
    {
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
    }

    private void Start()
    {
        DiscoverCandidatePoints();
        SyncDefinitionsFromJobManager();

        if (assignOnStart && lastAssignedDay < 0)
        {
            AssignDailyDeliveryPoints();
        }
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        if (!reassignOnEachShiftStart) return;
        int day = config != null ? config.dayNumber : -1;
        // Avoid re-shuffling twice on the very first day if assignOnStart already ran
        if (day > 0 && day == lastAssignedDay) return;
        lastAssignedDay = day;
        AssignDailyDeliveryPoints();
    }

    private void DiscoverCandidatePoints()
    {
        if (candidatePoints == null) candidatePoints = new List<ShopDeliveryPoint>();
        candidatePoints.RemoveAll(p => p == null);

        if (candidatePoints.Count == 0)
        {
            ShopDeliveryPoint[] found = FindObjectsByType<ShopDeliveryPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ShopDeliveryPoint pt in found)
            {
                if (pt != null && !candidatePoints.Contains(pt))
                {
                    candidatePoints.Add(pt);
                }
            }
        }
    }

    private void SyncDefinitionsFromJobManager()
    {
        JobManager jm = FindFirstObjectByType<JobManager>();
        if (jm == null || jm.jobDatabase == null || jm.jobDatabase.Count == 0) return;

        var seen = new HashSet<DeliveryShopType>();
        var synced = new List<ShopMarkerDefinition>();

        foreach (ItemData item in jm.jobDatabase)
        {
            if (item == null || item.destinationShop == DeliveryShopType.None) continue;
            if (!seen.Add(item.destinationShop)) continue;

            synced.Add(new ShopMarkerDefinition
            {
                shopType = item.destinationShop,
                shopDisplayName = item.GetDestinationShopDisplayName(),
                itemName = item.itemName,
                markerColor = item.markerColor
            });
        }

        if (synced.Count > 0)
        {
            shopDefinitions = synced;
        }
    }

    /// <summary>
    /// Randomly enables 4 candidate markers (one per shop) and tints/labels each one.
    /// </summary>
    public void AssignDailyDeliveryPoints()
    {
        DiscoverCandidatePoints();
        SyncDefinitionsFromJobManager();
        activePointByShop.Clear();

        if (candidatePoints.Count == 0 || shopDefinitions == null || shopDefinitions.Count == 0)
        {
            Debug.LogWarning("[DailyDeliveryManager] No ShopDeliveryPoint candidates found in scene.");
            return;
        }

        // First disable all randomizable markers; keep pinned markers if any
        List<ShopDeliveryPoint> randomPool = new List<ShopDeliveryPoint>();
        HashSet<DeliveryShopType> pinnedShops = new HashSet<DeliveryShopType>();

        foreach (ShopDeliveryPoint pt in candidatePoints)
        {
            if (pt == null) continue;
            if (!pt.allowRandomDailyAssignment && pt.assignedShop != DeliveryShopType.None)
            {
                pt.SetActiveForDay(true);
                activePointByShop[pt.assignedShop] = pt;
                pinnedShops.Add(pt.assignedShop);
            }
            else
            {
                pt.SetActiveForDay(false);
                randomPool.Add(pt);
            }
        }

        // Fisher-Yates shuffle the candidate pool
        for (int i = randomPool.Count - 1; i > 0; i--)
        {
            int r = UnityEngine.Random.Range(0, i + 1);
            ShopDeliveryPoint tmp = randomPool[i];
            randomPool[i] = randomPool[r];
            randomPool[r] = tmp;
        }

        int poolIndex = 0;
        foreach (ShopMarkerDefinition def in shopDefinitions)
        {
            if (def.shopType == DeliveryShopType.None || pinnedShops.Contains(def.shopType))
                continue;

            if (poolIndex >= randomPool.Count)
            {
                Debug.LogWarning($"[DailyDeliveryManager] Not enough ShopDeliveryPoint markers in scene for '{def.shopDisplayName}'. Add at least {shopDefinitions.Count} markers.");
                break;
            }

            ShopDeliveryPoint chosen = randomPool[poolIndex++];
            chosen.ConfigureForDay(true, def.shopType, def.shopDisplayName, def.itemName, def.markerColor);
            activePointByShop[def.shopType] = chosen;
        }

        if (ShiftTimerManager.Instance != null && ShiftTimerManager.Instance.CurrentConfig != null)
        {
            lastAssignedDay = ShiftTimerManager.Instance.CurrentConfig.dayNumber;
        }

        Debug.Log($"[DailyDeliveryManager] Assigned {activePointByShop.Count} random delivery marker(s) for today.");
        OnDailyDeliveryPointsAssigned?.Invoke();
    }

    public ShopDeliveryPoint GetActivePointForShop(DeliveryShopType shop)
    {
        return activePointByShop.TryGetValue(shop, out ShopDeliveryPoint pt) ? pt : null;
    }

    public ShopDeliveryPoint GetPointContainingPlayer()
    {
        foreach (var kvp in activePointByShop)
        {
            if (kvp.Value != null && kvp.Value.isActiveToday && kvp.Value.IsPlayerInside)
            {
                return kvp.Value;
            }
        }
        return null;
    }
}
