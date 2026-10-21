using UnityEngine;

public class LootItem : MonoBehaviour
{
    [Header("SDG 4 Lifecycle Properties")]
    public string itemName;
    public string rarityGroup; // "Junk", "Common", "Rare", "Legendary"
    public float electronicWeightKg; // Tracked for your Day 6 SDG 4 Eco-Ledger
    
    [Header("Gameplay Bindings")]
    public bool isDonorItem = true; // True if it contains harvestable sub-components like LED screens
}