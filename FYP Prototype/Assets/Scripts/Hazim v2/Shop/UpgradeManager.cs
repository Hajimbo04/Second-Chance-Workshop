using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central workshop upgrade manager (L-26 / V2-L17).
/// Supports Inspector-assigned UpgradeData ScriptableObjects or falls back to the locked
/// §4.3 / §11 defaults automatically. Persists purchased upgrades via SaveManager.
/// </summary>
[DefaultExecutionOrder(40)]
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Header("Catalog (Optional — auto-populates §4.3 defaults if empty)")]
    public List<UpgradeData> upgradeCatalog = new List<UpgradeData>();

    [Header("References (Auto-found if null)")]
    public SaveManager saveManager;

    [Header("Runtime Purchased IDs (Read-Only Inspector Debug)")]
    [SerializeField] private List<string> purchasedIdsInspector = new List<string>();

    private readonly HashSet<string> purchasedIds = new HashSet<string>();

    public static event Action<UpgradeData> OnUpgradePurchased;
    public static event Action OnUpgradesChanged;

    public IReadOnlyList<UpgradeData> Catalog
    {
        get
        {
            EnsureCatalogInitialized();
            return upgradeCatalog;
        }
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        EnsureCatalogInitialized();
    }

    private void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        SyncFromSaveManager();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void EnsureCatalogInitialized()
    {
        if (upgradeCatalog != null && upgradeCatalog.Count > 0)
        {
            upgradeCatalog.RemoveAll(u => u == null);
            if (upgradeCatalog.Count > 0) return;
        }

        upgradeCatalog = new List<UpgradeData>
        {
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.FastScrewdriver1, "Fast Screwdriver I",
                "Unscrewing & tightening speed x1.25.", 2, 60, 1.25f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.FastCleaning, "Fast Cleaning",
                "Cleaning cloth scrub speed & brush size +35%.", 3, 80, 1.35f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.BiggerHands, "Bigger Hands",
                "Carry +1 extra tool in your hand stack.", 3, 90, 1f, flatBonus: 1f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.WalkSpeed, "Walk Speed",
                "Player walking speed +10% for faster deliveries.", 4, 100, 1.10f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.FastScrewdriver2, "Fast Screwdriver II",
                "Unscrewing & tightening speed x1.50.", 5, 140, 1.50f, prereq: UpgradeType.FastScrewdriver1),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.BetterLuck, "Better Luck",
                "Locker rarity weights shift toward better donors (+50% luck).", 5, 130, 1.50f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.DeadlineExtender, "Deadline Extender",
                "Adds +15 seconds to every future shift timer.", 6, 160, 1f, flatBonus: 15f),
            UpgradeData.CreateRuntimeDefault(
                UpgradeType.Haggler, "Haggler",
                "Reduces PC parts shop prices by 10%.", 6, 150, 0.90f)
        };
    }

    public UpgradeData GetUpgradeData(UpgradeType type)
    {
        EnsureCatalogInitialized();
        foreach (UpgradeData data in upgradeCatalog)
        {
            if (data != null && data.upgradeType == type) return data;
        }
        return null;
    }

    public bool HasUpgrade(UpgradeType type)
    {
        if (type == UpgradeType.None) return false;
        UpgradeData data = GetUpgradeData(type);
        if (data != null && purchasedIds.Contains(data.GetSaveId())) return true;
        return purchasedIds.Contains(type.ToString());
    }

    public bool HasUpgrade(string saveId)
    {
        return !string.IsNullOrEmpty(saveId) && purchasedIds.Contains(saveId);
    }

    public bool CanPurchase(UpgradeData data, out string reason)
    {
        reason = "";
        if (data == null)
        {
            reason = "Invalid upgrade.";
            return false;
        }

        if (HasUpgrade(data.GetSaveId()) || HasUpgrade(data.upgradeType))
        {
            reason = "Owned";
            return false;
        }

        if (data.prerequisite != UpgradeType.None && !HasUpgrade(data.prerequisite))
        {
            UpgradeData prereqData = GetUpgradeData(data.prerequisite);
            string prereqName = prereqData != null ? prereqData.displayName : data.prerequisite.ToString();
            reason = $"Requires {prereqName}";
            return false;
        }

        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        int playerLevel = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerLevel : 1;
        int playerCash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;

        if (playerLevel < data.requiredLevel)
        {
            reason = $"Requires Level {data.requiredLevel}";
            return false;
        }

        if (playerCash < data.cashCost)
        {
            reason = $"Need ${data.cashCost}";
            return false;
        }

        return true;
    }

    public bool TryPurchase(UpgradeType type)
    {
        return TryPurchase(GetUpgradeData(type));
    }

    public bool TryPurchase(UpgradeData data)
    {
        if (!CanPurchase(data, out string reason))
        {
            Debug.Log($"[Upgrades] Cannot buy '{(data != null ? data.displayName : "null")}': {reason}");
            return false;
        }

        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager != null && saveManager.currentData != null)
        {
            saveManager.AddCash(-data.cashCost);
        }

        string id = data.GetSaveId();
        purchasedIds.Add(id);
        SyncInspectorList();

        if (saveManager != null)
        {
            saveManager.SaveGame();
        }

        Debug.Log($"[Upgrades] Purchased '{data.displayName}' for ${data.cashCost}!");
        OnUpgradePurchased?.Invoke(data);
        OnUpgradesChanged?.Invoke();
        return true;
    }

    // ---- Effect Query Helpers (Single Entry Point for Gameplay Systems) ----

    public float GetMultiplier(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.FastScrewdriver1:
            case UpgradeType.FastScrewdriver2:
                return GetScrewdriverSpeedMultiplier();
            case UpgradeType.FastCleaning:
                return GetCleaningSpeedMultiplier();
            case UpgradeType.WalkSpeed:
                return GetWalkSpeedMultiplier();
            case UpgradeType.BetterLuck:
                return GetLockerLuckMultiplier();
            case UpgradeType.Haggler:
                return GetShopPriceMultiplier();
            default:
                if (!HasUpgrade(type)) return 1f;
                UpgradeData d = GetUpgradeData(type);
                return d != null && d.multiplierValue > 0f ? d.multiplierValue : 1f;
        }
    }

    public float GetScrewdriverSpeedMultiplier()
    {
        if (HasUpgrade(UpgradeType.FastScrewdriver2))
        {
            UpgradeData d2 = GetUpgradeData(UpgradeType.FastScrewdriver2);
            return d2 != null ? Mathf.Max(1f, d2.multiplierValue) : 1.5f;
        }
        if (HasUpgrade(UpgradeType.FastScrewdriver1))
        {
            UpgradeData d1 = GetUpgradeData(UpgradeType.FastScrewdriver1);
            return d1 != null ? Mathf.Max(1f, d1.multiplierValue) : 1.25f;
        }
        return 1f;
    }

    public float GetCleaningSpeedMultiplier()
    {
        if (!HasUpgrade(UpgradeType.FastCleaning)) return 1f;
        UpgradeData d = GetUpgradeData(UpgradeType.FastCleaning);
        return d != null ? Mathf.Max(1f, d.multiplierValue) : 1.35f;
    }

    public int GetHandStackBonus()
    {
        if (!HasUpgrade(UpgradeType.BiggerHands)) return 0;
        UpgradeData d = GetUpgradeData(UpgradeType.BiggerHands);
        return d != null ? Mathf.Max(0, Mathf.RoundToInt(d.flatBonusValue)) : 1;
    }

    public float GetWalkSpeedMultiplier()
    {
        if (!HasUpgrade(UpgradeType.WalkSpeed)) return 1f;
        UpgradeData d = GetUpgradeData(UpgradeType.WalkSpeed);
        return d != null ? Mathf.Max(1f, d.multiplierValue) : 1.10f;
    }

    public float GetLockerLuckMultiplier()
    {
        if (!HasUpgrade(UpgradeType.BetterLuck)) return 1f;
        UpgradeData d = GetUpgradeData(UpgradeType.BetterLuck);
        return d != null ? Mathf.Max(1f, d.multiplierValue) : 1.50f;
    }

    public float GetBonusShiftSeconds()
    {
        if (!HasUpgrade(UpgradeType.DeadlineExtender)) return 0f;
        UpgradeData d = GetUpgradeData(UpgradeType.DeadlineExtender);
        return d != null ? Mathf.Max(0f, d.flatBonusValue) : 15f;
    }

    public float GetShopPriceMultiplier()
    {
        if (!HasUpgrade(UpgradeType.Haggler)) return 1f;
        UpgradeData d = GetUpgradeData(UpgradeType.Haggler);
        return d != null ? Mathf.Clamp(d.multiplierValue, 0.1f, 1f) : 0.90f;
    }

    // ---- SaveManager Persistence Bridge ----

    public List<string> ExportPurchasedIds()
    {
        return new List<string>(purchasedIds);
    }

    public void LoadPurchasedIds(List<string> savedIds)
    {
        purchasedIds.Clear();
        if (savedIds != null)
        {
            foreach (string id in savedIds)
            {
                if (!string.IsNullOrEmpty(id)) purchasedIds.Add(id);
            }
        }
        SyncInspectorList();
        OnUpgradesChanged?.Invoke();
    }

    public void SyncFromSaveManager()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager != null && saveManager.currentData != null && saveManager.currentData.purchasedUpgradeIds != null)
        {
            LoadPurchasedIds(saveManager.currentData.purchasedUpgradeIds);
        }
    }

    private void SyncInspectorList()
    {
        purchasedIdsInspector.Clear();
        purchasedIdsInspector.AddRange(purchasedIds);
    }
}
