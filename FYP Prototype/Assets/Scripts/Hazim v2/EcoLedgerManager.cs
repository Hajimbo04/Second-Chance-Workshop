using UnityEngine;
using TMPro;
using System.Reflection;

public class EcoLedgerManager : MonoBehaviour
{
    [Header("System References")]
    public JobManager jobManager;

    [Header("UI Text References (TextMeshPro)")]
    [Tooltip("Displays total kg of E-Waste prevented from entering landfills.")]
    public TMP_Text eWasteText;
    [Tooltip("Displays estimated kg of CO2 emissions saved by repairing instead of manufacturing new.")]
    public TMP_Text carbonSavedText;
    [Tooltip("Displays the ratio of Reused/Saved sub-components vs Trashed broken parts.")]
    public TMP_Text partsRatioText;

    [Header("Real-Time Sustainability Metrics")]
    public float totalEWastePreventedKg = 0f;
    public float totalCarbonSavedKg = 0f;
    public int partsReusedCount = 0;
    public int partsTrashedCount = 0;

    [Header("Environmental Impact Constants")]
    [Tooltip("Average base weight (in kg) of a full appliance/item saved when restoration finishes.")]
    public float baseItemWeightKg = 2.5f;
    [Tooltip("Estimated kg of CO2 saved per 1 kg of E-Waste prevented (lifecycle manufacturing offset).")]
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
        UpdateLedgerUI();
    }

    void Update()
    {
        if (jobManager == null) return;

        // 1. Detect if a newly spawned item has been placed on the workbench
        if (jobManager.currentActiveItem != trackedItem)
        {
            BindToNewItem(jobManager.currentActiveItem);
        }

        // 2. Monitor state milestones on the active item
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

            // Record how many bolts/sub-parts this item has so we can count them as reused!
            if (trackedDisassembly != null)
            {
                initialBoltsOnCurrentItem = Mathf.Max(3, trackedDisassembly.remainingParts);
            }
            else
            {
                initialBoltsOnCurrentItem = 3;
            }

            // Safely read BrokenPartData without hardcoding field names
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

        // Dynamically inspect fields on BrokenPartData so any variable naming convention compiles & works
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
        // Milestone 1: Player extracted the broken part (State moves from InternalRepair -> Reassembly)
        if (!hasCountedBrokenPartExtraction && trackedStateManager.currentState == ItemState.Reassembly)
        {
            hasCountedBrokenPartExtraction = true;
            partsTrashedCount++;
            
            // Diverting the broken component for proper e-waste recycling saves a fraction of carbon
            totalCarbonSavedKg += (brokenPartWeightKg * 0.5f);

            Debug.Log($"[Eco-Ledger] Broken {brokenPartMaterial} ({brokenPartWeightKg}kg) extracted & logged as Trashed/Recycled.");
            UpdateLedgerUI();
        }

        // Milestone 2: Player installed the new part into the Ghost Socket (State moves to SurfacePrep)
        if (!hasCountedPartReplacement && trackedStateManager.currentState == ItemState.SurfacePrep)
        {
            // Ensure Milestone 1 was counted even if state jumped directly
            if (!hasCountedBrokenPartExtraction)
            {
                hasCountedBrokenPartExtraction = true;
                partsTrashedCount++;
            }

            hasCountedPartReplacement = true;
            
            // The main chassis and all original bolts are saved/reused!
            partsReusedCount += initialBoltsOnCurrentItem + 1; 
            totalEWastePreventedKg += 0.4f; // Weight of salvaging the internal board assembly
            totalCarbonSavedKg += 0.4f * carbonMultiplierPerKg;

            Debug.Log("[Eco-Ledger] Internal Repair Complete! Salvaged housing & hardware.");
            UpdateLedgerUI();
        }

        // Milestone 3: Player finished Spray Painting (State moves from Finishing -> Inspection or Reassembly)
        if (hasCountedPartReplacement && !hasCountedFinalRestoration)
        {
            if (trackedStateManager.currentState == ItemState.Inspection || 
                trackedStateManager.currentState == ItemState.Reassembly)
            {
                hasCountedFinalRestoration = true;

                // Full appliance prevented from going to landfill!
                totalEWastePreventedKg += baseItemWeightKg;
                totalCarbonSavedKg += baseItemWeightKg * carbonMultiplierPerKg;

                Debug.Log("[Eco-Ledger] Full Item Restoration Complete! Major Eco-Metrics awarded.");
                UpdateLedgerUI();
            }
        }
    }

    public void UpdateLedgerUI()
    {
        if (eWasteText != null)
        {
            eWasteText.text = $"E-Waste Prevented: {totalEWastePreventedKg:F2} kg";
        }

        if (carbonSavedText != null)
        {
            carbonSavedText.text = $"Carbon Saved: {totalCarbonSavedKg:F2} kg CO2";
        }

        if (partsRatioText != null)
        {
            partsRatioText.text = $"Parts Reused: {partsReusedCount} | Trashed: {partsTrashedCount}";
        }
    }
}