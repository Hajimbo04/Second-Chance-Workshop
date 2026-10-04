using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RarityWeight
{
    public string rarityGroup;
    [Min(0)] public int baseWeight;
    public List<GameObject> itemPrefabs;

    [Tooltip("Per-component probability of damage: 0 = never, 1 = always.")]
    [Range(0f, 1f)] public float damageChance = 0.5f;
    public bool affectedByLuck;
    public bool affectedByDebuffs;
    public Color previewColor = Color.white;

    public int ValidPrefabCount()
    {
        int count = 0;
        if (itemPrefabs != null)
            foreach (GameObject prefab in itemPrefabs)
                if (prefab != null) count++;
        return count;
    }

    // Shared by actual generation and the UI. Empty tiers cannot be rolled.
    public float GetEffectiveWeight(float luckMultiplier, int debuffModifier)
    {
        if (ValidPrefabCount() == 0) return 0f;
        float weight = Mathf.Max(0, baseWeight);
        if (affectedByLuck)
        {
            if (float.IsNaN(luckMultiplier) || float.IsInfinity(luckMultiplier))
                return 0f;
            weight *= Mathf.Max(0f, luckMultiplier);
        }
        if (affectedByDebuffs) weight += debuffModifier;
        return float.IsNaN(weight) || float.IsInfinity(weight) ? 0f : Mathf.Max(0f, weight);
    }
}

[CreateAssetMenu(fileName = "NewLockerConfig", menuName = "Procedural/Locker Configuration")]
public class LockerData : ScriptableObject
{
    public int lockerLevel = 1;
    [Min(0)] public int minItemsToSpawn = 2;
    [Min(0)] public int maxItemsToSpawn = 4;
    public List<RarityWeight> weightPool;
}
