using System.Collections.Generic;
using UnityEngine;

public class StorageGenerator : MonoBehaviour
{
    public static StorageGenerator Instance { get; private set; }

    private void Awake()
    {
        // Establish global singleton patterns
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    /// <summary>
    /// Runs a dynamic Model A weighted selection loop over specified data tiers.
    /// </summary>
    public GameObject RollLootItem(LockerData config, float playerLuckMultiplier, int activeDebuffModifier)
    {
        if (config == null || config.weightPool == null || config.weightPool.Count == 0)
        {
            Debug.LogError("[Generator Error] LockerData configuration pool is completely empty!");
            return null;
        }

        int runningWeightSum = 0;
        List<int> dynamicWeightLine = new List<int>();

        // 1. Build and scale weight configurations across available tiers
        for (int i = 0; i < config.weightPool.Count; i++)
        {
            int workingWeight = config.weightPool[i].baseWeight;

            // Scale high tiers using luck metrics
            if (config.weightPool[i].rarityGroup == "Rare" || config.weightPool[i].rarityGroup == "Legendary")
            {
                workingWeight = Mathf.RoundToInt(workingWeight * playerLuckMultiplier);
            }
            // Scale junk drop weights with negative active statuses
            else if (config.weightPool[i].rarityGroup == "Junk")
            {
                workingWeight = Mathf.Max(0, workingWeight + activeDebuffModifier);
            }

            runningWeightSum += workingWeight;
            dynamicWeightLine.Add(runningWeightSum);
        }

        if (runningWeightSum <= 0)
        {
            Debug.LogWarning("[Generator Warning] Combined pool item calculations added up to zero or less.");
            return null;
        }

        // 2. Roll a point along our combined boundary line
        int rolledTarget = Random.Range(0, runningWeightSum);

        for (int i = 0; i < dynamicWeightLine.Count; i++)
        {
            if (rolledTarget < dynamicWeightLine[i])
            {
                List<GameObject> selectionList = config.weightPool[i].itemPrefabs;
                
                if (selectionList == null || selectionList.Count == 0)
                {
                    Debug.LogWarning($"[Generator Warning] Rolled tier '{config.weightPool[i].rarityGroup}', but its prefabs list is blank!");
                    return null;
                }
                
                // Return a random alternative inside the chosen weight container group
                return selectionList[Random.Range(0, selectionList.Count)];
            }
        }
        
        return null;
    }

    /// <summary>
    /// Evaluates internal hardware profiles and scales failure risk distributions.
    /// </summary>
    public void ApplyDefectDistribution(DonorDevice device)
    {
        float damageChance = 0.50f; // Baseline state splits

        switch (device.rarityGroup)
        {
            case "Junk":
                damageChance = 0.85f;
                break;
            case "Common":
                damageChance = 0.50f;
                break;
            case "Rare":
                damageChance = 0.20f;
                break;
            case "Legendary":
                damageChance = 0.05f;
                break;
        }

        // Iterate through all structural child assemblies assigned inside the hardware model
        foreach (ReplaceableComponent component in device.internalComponents)
        {
            if (component == null) continue;

            if (Random.value <= damageChance)
            {
                component.InitializeState(ReplaceableComponent.ComponentState.Damaged);
            }
            else
            {
                component.InitializeState(ReplaceableComponent.ComponentState.Repaired);
            }
        }
    }
}