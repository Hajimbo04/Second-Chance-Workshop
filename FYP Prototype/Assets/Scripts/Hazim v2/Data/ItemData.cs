using UnityEngine;

[CreateAssetMenu(fileName = "New Repair Item", menuName = "FYP/Repair Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Basic Info")]
    public string itemName = "Generic Electronic";
    [TextArea(2, 4)]
    public string itemDescription = "An item in need of repair.";
    
    [Header("Restoration Settings")]
    [Tooltip("Starting dirt value (0 = clean, 1 = filthy). PCG script can randomize this.")]
    [Range(0f, 1f)]
    public float startingDirtLevel = 1.0f;
    
    [Tooltip("How many bolts should spawn (The prototype currently supports up to whatever is manually placed as children).")]
    public int boltCount = 4;

    [Header("Internal Repair Data (Phase 6)")]
    [Tooltip("Name of the part that the PCG algorithm determined is broken.")]
    public string brokenPartID = "Capacitor_A";

    [Tooltip("Amount of Eco-Points rewarded for successfully replacing this part.")]
    public int ecoPointsReward = 50;

    [Header("Spawning")]
    [Tooltip("The PREFAB asset spawned for this item. If empty, JobManager's default itemPrefab is used.")]
    public GameObject itemPrefab;
}