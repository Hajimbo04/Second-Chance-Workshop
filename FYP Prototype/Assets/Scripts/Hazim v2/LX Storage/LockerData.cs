using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RarityWeight
{
    public string rarityGroup;
    [Min(0)] public int baseWeight;
    public List<GameObject> itemPrefabs;
    [Header("Computer Components (Optional)")]
    [Tooltip("PC pickup prefabs for this rarity. Combined with Item Prefabs; every valid prefab in this tier has equal selection chance. No automatic level filtering.")]
    public List<GameObject> computerComponentPrefabs = new List<GameObject>();

    [Tooltip("Per-component probability of damage: 0 = never, 1 = always.")]
    [Range(0f, 1f)] public float damageChance = 0.5f;
    public bool affectedByLuck;
    public bool affectedByDebuffs;
    public Color previewColor = Color.white;

    public int ValidPrefabCount()
    {
        return CountValid(itemPrefabs) + CountValid(computerComponentPrefabs);
    }
    private static int CountValid(List<GameObject> prefabs)
    {
        int count = 0;
        if (prefabs != null) foreach (GameObject prefab in prefabs) if (prefab != null) count++;
        return count;
    }
    public GameObject GetValidPrefab(int index)
    {
        if (index < 0) return null;
        if (itemPrefabs != null)
            foreach (GameObject prefab in itemPrefabs)
                if (prefab != null && index-- == 0) return prefab;
        if (computerComponentPrefabs != null)
            foreach (GameObject prefab in computerComponentPrefabs)
                if (prefab != null && index-- == 0) return prefab;
        return null;
    }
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
