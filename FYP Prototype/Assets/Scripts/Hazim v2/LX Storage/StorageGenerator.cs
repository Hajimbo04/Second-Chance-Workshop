using UnityEngine;

public class StorageGenerator : MonoBehaviour
{
    public static StorageGenerator Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public GameObject RollLootItem(LockerData config, float playerLuckMultiplier, int activeDebuffModifier)
    {
        return RollLootItem(config, playerLuckMultiplier, activeDebuffModifier, out _);
    }

    public GameObject RollLootItem(LockerData config, float playerLuckMultiplier,
        int activeDebuffModifier, out RarityWeight selectedTier)
    {
        selectedTier = null;
        if (config == null || config.weightPool == null) return null;
        double totalWeight = 0;
        foreach (RarityWeight tier in config.weightPool)
            if (tier != null)
                totalWeight += tier.GetEffectiveWeight(playerLuckMultiplier, activeDebuffModifier);
        if (totalWeight <= 0)
        {
            Debug.LogWarning("[Generator] No positive-weight tiers with valid prefabs.");
            return null;
        }

        double remaining = Random.value * totalWeight;
        foreach (RarityWeight tier in config.weightPool)
        {
            if (tier == null) continue;
            float weight = tier.GetEffectiveWeight(playerLuckMultiplier, activeDebuffModifier);
            if (weight <= 0f) continue;
            selectedTier = tier;
            if (remaining < weight) break;
            remaining -= weight;
        }

        int index = Random.Range(0, selectedTier.ValidPrefabCount());
        return selectedTier.GetValidPrefab(index);
    }
    public void ApplyDefectDistribution(DonorDevice device, RarityWeight selectedTier)
    {
        if (device == null) return;
        PCComponentPickup pcPart = device.GetComponent<PCComponentPickup>();
        if (pcPart != null) { pcPart.EnsureUndamaged(); return; }
        if (device.internalComponents == null || selectedTier == null) return;
        float chance = Mathf.Clamp01(selectedTier.damageChance);
        foreach (ReplaceableComponent component in device.internalComponents)
        {
            if (component == null) continue;
            bool damaged = chance >= 1f || (chance > 0f && Random.value < chance);
            component.InitializeState(damaged
                ? ReplaceableComponent.ComponentState.Damaged
                : ReplaceableComponent.ComponentState.Repaired);
        }
    }
}
