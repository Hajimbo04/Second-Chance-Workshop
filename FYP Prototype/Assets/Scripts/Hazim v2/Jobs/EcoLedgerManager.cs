using UnityEngine;
using TMPro;
using System.Reflection;

public class EcoLedgerManager : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;
    public SaveManager saveManager;
    public TMP_Text eWasteText;
    public TMP_Text carbonSavedText;
    public TMP_Text partsRatioText;
    public TMP_Text cashText;

    [Header("Real-Time Sustainability Metrics")]
    public float totalEWastePreventedKg = 0f;
    public float totalCarbonSavedKg = 0f;
    public int partsReusedCount = 0;
    public int partsTrashedCount = 0;

    [Header("Environmental Impact Constants")]
    public float carbonMultiplierPerKg = 4.2f;

    private GameObject trackedItem;
    private ItemStateManager trackedStateManager;
    private DisassemblyController trackedDisassembly;
    private int initialBoltsOnCurrentItem = 0;
    private float brokenPartWeightKg = 0.25f;
    private string brokenPartMaterial = "Electronic Component";
    private bool hasCountedBrokenPartExtraction = false;
    private bool hasCountedPartReplacement = false;
    private bool hasCountedFinalRestoration = false;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        UpdateLedgerUI();
    }

    void Update()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        UpdateCashUI();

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
        hasCountedBrokenPartExtraction = false;
        hasCountedPartReplacement = false;
        hasCountedFinalRestoration = false;
        if (trackedItem != null)
        {
            trackedStateManager = trackedItem.GetComponent<ItemStateManager>();
            trackedDisassembly = trackedItem.GetComponent<DisassemblyController>();
            initialBoltsOnCurrentItem = trackedDisassembly != null ? Mathf.Max(3, trackedDisassembly.remainingParts) : 3;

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
        FieldInfo[] fields = partData.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
        foreach (FieldInfo field in fields)
        {
            if (field.FieldType == typeof(float))
            {
                float val = (float)field.GetValue(partData);
                if (val > 0f) brokenPartWeightKg = val;
            }
            else if (field.FieldType == typeof(string))
            {
                string val = (string)field.GetValue(partData);
                if (!string.IsNullOrEmpty(val)) brokenPartMaterial = val;
            }
        }
    }

    private void CheckRepairMilestones()
    {
        if (!hasCountedBrokenPartExtraction && trackedStateManager.AreAllInternalPartsInstalled())
        {
            hasCountedBrokenPartExtraction = true;
            partsTrashedCount++;
            totalCarbonSavedKg += (brokenPartWeightKg * 0.5f);
            Debug.Log($"[Eco-Ledger] Broken {brokenPartMaterial} ({brokenPartWeightKg}kg) extracted & logged as Trashed/Recycled.");
            UpdateLedgerUI();
        }
        if (!hasCountedPartReplacement && trackedStateManager.AreAllInternalPartsInstalled())
        {
            hasCountedPartReplacement = true;
            partsReusedCount += initialBoltsOnCurrentItem + 1;
            totalEWastePreventedKg += 0.4f;
            totalCarbonSavedKg += 0.4f * carbonMultiplierPerKg;
            Debug.Log("[Eco-Ledger] Internal Repair Complete! Salvaged housing & hardware.");
            UpdateLedgerUI();
        }
    }

    public void TriggerFinalApplianceSave(GameObject deliveredItem)
    {
        if (hasCountedFinalRestoration || deliveredItem == null) return;
        hasCountedFinalRestoration = true;
        float finalApplianceWeight = 2.5f;
        string itemName = deliveredItem.name.ToLower();
        if (itemName.Contains("radio")) finalApplianceWeight = 1.8f;
        else if (itemName.Contains("walkman")) finalApplianceWeight = 0.6f;
        else if (itemName.Contains("toaster")) finalApplianceWeight = 2.4f;
        totalEWastePreventedKg += finalApplianceWeight;
        totalCarbonSavedKg += finalApplianceWeight * carbonMultiplierPerKg;
        Debug.Log($"[Eco-Ledger] Delivered! Logged full appliance restoration weight: {finalApplianceWeight}kg.");
        UpdateLedgerUI();
    }

    public void UpdateLedgerUI()
    {
        if (eWasteText != null) eWasteText.text = $"E-Waste Prevented: {totalEWastePreventedKg:F2} kg";
        if (carbonSavedText != null) carbonSavedText.text = $"Carbon Saved: {totalCarbonSavedKg:F2} kg CO2";
        if (partsRatioText != null) partsRatioText.text = $"Parts Reused: {partsReusedCount} | Trashed: {partsTrashedCount}";
        UpdateCashUI();
    }

    public void UpdateCashUI()
    {
        if (cashText == null) return;
        int cash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        cashText.text = $"Cash: ${cash}";
    }
}