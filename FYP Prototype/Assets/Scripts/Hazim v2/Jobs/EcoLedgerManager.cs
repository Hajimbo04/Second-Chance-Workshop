using System;
using UnityEngine;
using TMPro;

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

    public static event Action OnEcoLedgerUpdated;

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
}
