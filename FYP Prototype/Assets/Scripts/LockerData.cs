using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RarityWeight
{
    public string rarityGroup; // "Junk", "Common", "Rare", "Legendary"
    public int baseWeight;
    public List<GameObject> itemPrefabs; // The actual 3D models belonging to this tier
}

[CreateAssetMenu(fileName = "NewLockerConfig", menuName = "Procedural/Locker Configuration")]
public class LockerData : ScriptableObject
{
    public int lockerLevel = 1;
    public int minItemsToSpawn = 2;
    public int maxItemsToSpawn = 4;
    
    [Tooltip("Define the weight distribution profile for this specific level profile.")]
    public List<RarityWeight> weightPool;
}