using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public enum EcoMilestoneMetric
{
    EWastePreventedKg,
    CarbonSavedKg,
    LifespanAddedYears,
    PartsReusedCount,
    TotalEcoPoints
}

[System.Serializable]
public struct EcoMilestoneDefinition
{
    public string id;
    public string title;
    [Tooltip("Image logo displayed on the Computer OS Eco-Badges shelf when unlocked.")]
    public Sprite badgeLogo;
    public EcoMilestoneMetric metric;
    public float targetValue;
    public int cashReward;
    public int xpReward;
}

public class EcoLedgerManager : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;
    public SaveManager saveManager;
    public TMP_Text eWasteText;
    public TMP_Text carbonSavedText;
    public TMP_Text partsRatioText;
    public TMP_Text lifespanSavedText;
    public TMP_Text cashText;

    [Header("Real-Time Sustainability Metrics")]
    public float totalEWastePreventedKg = 0f;
    public float totalCarbonSavedKg = 0f;
    public float totalLifespanAddedYears = 0f;
    public int partsReusedCount = 0;
    public int partsTrashedCount = 0;

    [Header("Environmental Impact Constants")]
    public float carbonMultiplierPerKg = 4.2f;

    [Header("Eco-Ledger Milestones & Rewards")]
    [Tooltip("Editable milestone thresholds. Auto-populated with 6 default milestones if left empty.")]
    public List<EcoMilestoneDefinition> milestones = new List<EcoMilestoneDefinition>();

    public static event Action OnEcoLedgerUpdated;
    public static event Action OnEcoMilestonesChanged;

    private GameObject trackedItem;
    private ItemStateManager trackedStateManager;
    private DisassemblyController trackedDisassembly;
    private int initialBoltsOnCurrentItem = 0;
    private float brokenPartWeightKg = 0.25f;
    private string brokenPartMaterial = "Electronic Component";

    private bool sawIncompleteInternalParts = false;
    private bool hasCountedBrokenPartExtraction = false;
    private bool hasCountedPartReplacement = false;
    private GameObject lastLoggedDeliveredItem;
    private int lastDisplayedCash = int.MinValue;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        EnsureDefaultMilestones();
        UpdateLedgerUI();
    }

    void Update()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        CheckCashUIChanged();

        if (jobManager == null) return;
        if (jobManager.currentActiveItem != trackedItem)
        {
            BindToNewItem(jobManager.currentActiveItem);
        }
        if (trackedStateManager != null)
        {
            CheckRepairMilestones();
        }
    }

    private void BindToNewItem(GameObject newItem)
    {
        trackedItem = newItem;
        sawIncompleteInternalParts = false;
        hasCountedBrokenPartExtraction = false;
        hasCountedPartReplacement = false;

        if (trackedItem != null)
        {
            trackedStateManager = trackedItem.GetComponent<ItemStateManager>();
            trackedDisassembly = trackedItem.GetComponent<DisassemblyController>();
            initialBoltsOnCurrentItem = trackedDisassembly != null ? Mathf.Max(3, trackedDisassembly.totalBolts > 0 ? trackedDisassembly.totalBolts : trackedDisassembly.remainingParts) : 3;

            ExtractBrokenPartMetadata(trackedItem);
        }
        else
        {
            trackedStateManager = null;
            trackedDisassembly = null;
        }
    }

    private void ExtractBrokenPartMetadata(GameObject item)
    {
        brokenPartWeightKg = 0.25f;
        brokenPartMaterial = "Electronic Component";
        BrokenPartData partData = item.GetComponentInChildren<BrokenPartData>(true);
        if (partData == null) return;

        if (partData.weightKg > 0f) brokenPartWeightKg = partData.weightKg;
        if (!string.IsNullOrEmpty(partData.materialType)) brokenPartMaterial = partData.materialType;
    }

    private void CheckRepairMilestones()
    {
        bool allPartsInstalled = trackedStateManager.AreAllInternalPartsInstalled();

        if (!allPartsInstalled)
        {
            sawIncompleteInternalParts = true;
            // Count broken-part extraction once the cover is off and broken components are harvested/extracted
            if (!hasCountedBrokenPartExtraction && !trackedStateManager.IsCoverAttached())
            {
                bool hasHarvestedOrRemovedPart = false;
                ReplaceableComponent[] comps = trackedItem.GetComponentsInChildren<ReplaceableComponent>(true);
                foreach (ReplaceableComponent comp in comps)
                {
                    if (comp != null && comp.currentState == ReplaceableComponent.ComponentState.Harvested)
                    {
                        hasHarvestedOrRemovedPart = true;
                        break;
                    }
                }

                if (hasHarvestedOrRemovedPart)
                {
                    hasCountedBrokenPartExtraction = true;
                    partsTrashedCount++;
                    totalCarbonSavedKg += brokenPartWeightKg * 0.5f;
                    UpdateLedgerUI();
                }
            }
            return;
        }

        // Only fire internal repair milestones when the item transitioned from broken -> repaired
        if (sawIncompleteInternalParts && !hasCountedPartReplacement)
        {
            if (!hasCountedBrokenPartExtraction)
            {
                hasCountedBrokenPartExtraction = true;
                partsTrashedCount++;
                totalCarbonSavedKg += brokenPartWeightKg * 0.5f;
            }

            hasCountedPartReplacement = true;
            partsReusedCount += initialBoltsOnCurrentItem + 1;
            totalEWastePreventedKg += 0.4f;
            totalCarbonSavedKg += 0.4f * carbonMultiplierPerKg;
            UpdateLedgerUI();
        }
    }

    /// <summary>
    /// Logs the full appliance conservation metrics from ItemData when a customer item is delivered.
    /// Supports partial-repair scaling via qualityMultiplier (0..1).
    /// </summary>
    public void TriggerFinalApplianceSave(GameObject deliveredItem, float qualityMultiplier = 1f)
    {
        if (deliveredItem == null || lastLoggedDeliveredItem == deliveredItem) return;
        lastLoggedDeliveredItem = deliveredItem;

        float scale = Mathf.Clamp(qualityMultiplier, 0.25f, 1f);
        ItemDataHandler dataHandler = deliveredItem.GetComponent<ItemDataHandler>();
        ItemData data = dataHandler != null ? dataHandler.loadedData : null;

        float eWasteKg;
        float carbonKg;
        float lifespanYrs;

        if (data != null && (data.eWasteSavedKg > 0f || data.carbonSavedKg > 0f || data.lifespanAddedYears > 0f))
        {
            eWasteKg = data.eWasteSavedKg * scale;
            carbonKg = (data.carbonSavedKg > 0f ? data.carbonSavedKg : data.eWasteSavedKg * carbonMultiplierPerKg) * scale;
            lifespanYrs = data.lifespanAddedYears * scale;
        }
        else
        {
            // Legacy fallback if ItemData wasn't assigned
            string itemName = deliveredItem.name.ToLowerInvariant();
            if (itemName.Contains("radio")) { eWasteKg = 1.8f; lifespanYrs = 4.0f; }
            else if (itemName.Contains("walkman")) { eWasteKg = 0.6f; lifespanYrs = 3.5f; }
            else if (itemName.Contains("toaster")) { eWasteKg = 2.4f; lifespanYrs = 3.0f; }
            else if (itemName.Contains("toy")) { eWasteKg = 1.2f; lifespanYrs = 2.5f; }
            else { eWasteKg = 1.5f; lifespanYrs = 3.0f; }

            eWasteKg *= scale;
            carbonKg = eWasteKg * carbonMultiplierPerKg;
            lifespanYrs *= scale;
        }

        totalEWastePreventedKg += eWasteKg;
        totalCarbonSavedKg += carbonKg;
        totalLifespanAddedYears += lifespanYrs;

        Debug.Log($"[Eco-Ledger] Delivered '{deliveredItem.name}': +{eWasteKg:F2} kg e-waste, +{carbonKg:F2} kg CO2e, +{lifespanYrs:F1} yrs lifespan.");
        UpdateLedgerUI();
    }

    public void UpdateLedgerUI()
    {
        if (eWasteText != null) eWasteText.text = $"E-Waste Prevented: {totalEWastePreventedKg:F2} kg";
        if (carbonSavedText != null) carbonSavedText.text = $"Carbon Saved: {totalCarbonSavedKg:F2} kg CO2";
        if (partsRatioText != null) partsRatioText.text = $"Parts Reused: {partsReusedCount} | Trashed: {partsTrashedCount}";
        if (lifespanSavedText != null) lifespanSavedText.text = $"Lifespan Added: +{totalLifespanAddedYears:F1} yrs";
        UpdateCashUI();
        OnEcoLedgerUpdated?.Invoke();
    }

    private void CheckCashUIChanged()
    {
        if (cashText == null) return;
        int cash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        if (cash != lastDisplayedCash)
        {
            lastDisplayedCash = cash;
            cashText.text = $"Cash: ${cash}";
        }
    }

    public void UpdateCashUI()
    {
        if (cashText == null) return;
        int cash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        lastDisplayedCash = cash;
        cashText.text = $"Cash: ${cash}";
    }

    public void EnsureDefaultMilestones()
    {
        if (milestones != null && milestones.Count > 0) return;

        milestones = new List<EcoMilestoneDefinition>
        {
            new EcoMilestoneDefinition
            {
                id = "eco_ewaste_3",
                title = "First Landfill Save",
                metric = EcoMilestoneMetric.EWastePreventedKg,
                targetValue = 3.0f,
                cashReward = 40,
                xpReward = 50
            },
            new EcoMilestoneDefinition
            {
                id = "eco_parts_10",
                title = "Salvage Specialist",
                metric = EcoMilestoneMetric.PartsReusedCount,
                targetValue = 10f,
                cashReward = 50,
                xpReward = 60
            },
            new EcoMilestoneDefinition
            {
                id = "eco_carbon_20",
                title = "Carbon Cutter",
                metric = EcoMilestoneMetric.CarbonSavedKg,
                targetValue = 20.0f,
                cashReward = 65,
                xpReward = 80
            },
            new EcoMilestoneDefinition
            {
                id = "eco_lifespan_10",
                title = "Second-Life Crafter",
                metric = EcoMilestoneMetric.LifespanAddedYears,
                targetValue = 10.0f,
                cashReward = 75,
                xpReward = 90
            },
            new EcoMilestoneDefinition
            {
                id = "eco_ewaste_15",
                title = "Circular Champion",
                metric = EcoMilestoneMetric.EWastePreventedKg,
                targetValue = 15.0f,
                cashReward = 120,
                xpReward = 150
            },
            new EcoMilestoneDefinition
            {
                id = "eco_carbon_75",
                title = "Sustainability Master",
                metric = EcoMilestoneMetric.CarbonSavedKg,
                targetValue = 75.0f,
                cashReward = 200,
                xpReward = 250
            }
        };
    }

    public float GetMetricValue(EcoMilestoneMetric metric)
    {
        switch (metric)
        {
            case EcoMilestoneMetric.EWastePreventedKg: return totalEWastePreventedKg;
            case EcoMilestoneMetric.CarbonSavedKg: return totalCarbonSavedKg;
            case EcoMilestoneMetric.LifespanAddedYears: return totalLifespanAddedYears;
            case EcoMilestoneMetric.PartsReusedCount: return partsReusedCount;
            case EcoMilestoneMetric.TotalEcoPoints:
                return (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.totalEcoPoints : 0f;
            default: return 0f;
        }
    }

    public static string FormatMetricProgress(EcoMilestoneMetric metric, float current, float target)
    {
        float clamped = Mathf.Min(current, target);
        switch (metric)
        {
            case EcoMilestoneMetric.EWastePreventedKg: return $"{clamped:F1} / {target:F1} kg E-Waste";
            case EcoMilestoneMetric.CarbonSavedKg: return $"{clamped:F1} / {target:F1} kg CO2";
            case EcoMilestoneMetric.LifespanAddedYears: return $"{clamped:F1} / {target:F1} yrs";
            case EcoMilestoneMetric.PartsReusedCount: return $"{Mathf.FloorToInt(clamped)} / {Mathf.RoundToInt(target)} parts";
            case EcoMilestoneMetric.TotalEcoPoints: return $"{Mathf.FloorToInt(clamped)} / {Mathf.RoundToInt(target)} EP";
            default: return $"{clamped:F1} / {target:F1}";
        }
    }

    public bool IsMilestoneReached(EcoMilestoneDefinition milestone)
    {
        return GetMetricValue(milestone.metric) >= milestone.targetValue;
    }

    public bool IsMilestoneClaimed(string milestoneId)
    {
        if (string.IsNullOrEmpty(milestoneId)) return false;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null || saveManager.currentData.claimedEcoMilestoneIds == null)
            return false;

        return saveManager.currentData.claimedEcoMilestoneIds.Contains(milestoneId);
    }

    public bool HasClaimableMilestone()
    {
        EnsureDefaultMilestones();
        for (int i = 0; i < milestones.Count; i++)
        {
            if (IsMilestoneReached(milestones[i]) && !IsMilestoneClaimed(milestones[i].id))
                return true;
        }
        return false;
    }

    public bool ClaimMilestone(string milestoneId)
    {
        EnsureDefaultMilestones();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null) return false;

        int idx = milestones.FindIndex(m => m.id == milestoneId);
        if (idx < 0) return false;

        EcoMilestoneDefinition m = milestones[idx];
        if (!IsMilestoneReached(m) || IsMilestoneClaimed(m.id)) return false;

        if (saveManager.currentData.claimedEcoMilestoneIds == null)
            saveManager.currentData.claimedEcoMilestoneIds = new List<string>();

        saveManager.currentData.claimedEcoMilestoneIds.Add(m.id);

        if (m.cashReward > 0)
        {
            saveManager.currentData.playerCash += m.cashReward;
        }
        if (m.xpReward > 0)
        {
            saveManager.AddXP(m.xpReward);
        }

        saveManager.UpdateAccreditationHUD();
        saveManager.SaveGame();
        UpdateLedgerUI();
        OnEcoMilestonesChanged?.Invoke();

        Debug.Log($"[Eco-Ledger] Claimed milestone '{m.title}' (+${m.cashReward}, +{m.xpReward} XP).");
        return true;
    }

    public string GetCompactWatchMilestoneSummary()
    {
        EnsureDefaultMilestones();
        if (HasClaimableMilestone())
        {
            return "<color=#FFD166>Eco Reward Ready! Claim on PC</color>";
        }

        float bestRatio = -1f;
        int bestIndex = -1;

        for (int i = 0; i < milestones.Count; i++)
        {
            if (IsMilestoneClaimed(milestones[i].id)) continue;

            float target = Mathf.Max(0.001f, milestones[i].targetValue);
            float ratio = Mathf.Clamp01(GetMetricValue(milestones[i].metric) / target);
            if (ratio > bestRatio)
            {
                bestRatio = ratio;
                bestIndex = i;
            }
        }

        if (bestIndex >= 0)
        {
            EcoMilestoneDefinition next = milestones[bestIndex];
            string progress = FormatMetricProgress(next.metric, GetMetricValue(next.metric), next.targetValue);
            return $"Next: {next.title} ({progress})";
        }

        return "<color=#66FF66>All Eco Milestones Claimed!</color>";
    }
}
