using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// REFACTORED FOR HAZIM'S SYSTEM:
/// Removed legacy ScrewComponent dependencies. Hazim's DisassemblyController handles screws now.
/// Acts purely as a data structure allowing StorageGenerator to track internal components.
/// </summary>
public class DonorDevice : MonoBehaviour
{
    [Header("Device Configuration")]
    public string deviceName = "Unknown Device";
    public string rarityGroup = "Common";
    
    [HideInInspector] public bool isChassisUnbolted = false; 

    [Header("Internal Inventory")]
    [Tooltip("Populate this list with the ReplaceableComponents inside this specific prefab.")]
    public List<ReplaceableComponent> internalComponents = new List<ReplaceableComponent>();

    private void Start()
    {
        if (internalComponents.Count == 0)
        {
            internalComponents.AddRange(GetComponentsInChildren<ReplaceableComponent>(true));
        }
    }
}