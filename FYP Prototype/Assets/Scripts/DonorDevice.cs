using UnityEngine;
using System.Collections.Generic;

public class DonorDevice : MonoBehaviour
{
    [Header("Device Configuration")]
    public string deviceName = "Unknown Device"; // Restored to fix the CS1061 compilation errors!
    public string rarityGroup = "Common";
    public bool isChassisUnbolted = false;

    [Header("Internal Inventory")]
    public List<ReplaceableComponent> internalComponents = new List<ReplaceableComponent>();

    private int remainingScrewsCount = 0;

    private void OnEnable()
    {
        // Subscribe to screw removal updates
        ScrewComponent.OnScrewRemoved += HandleScrewRemoved;
    }

    private void OnDisable()
    {
        // Unsubscribe to prevent memory leaks
        ScrewComponent.OnScrewRemoved -= HandleScrewRemoved;
    }

    private void Start()
    {
        // Automatically find and count all screw components packed inside this device prefab
        ScrewComponent[] screws = GetComponentsInChildren<ScrewComponent>(true);
        remainingScrewsCount = screws.Length;

        // If you didn't place any screws, automatically unlock the chassis!
        if (remainingScrewsCount == 0)
        {
            isChassisUnbolted = true;
        }
        else
        {
            isChassisUnbolted = false;
            Debug.Log($"[Device Spawned] Locked! {deviceName} casing requires {remainingScrewsCount} screws to be removed.");
        }
    }

    private void HandleScrewRemoved()
    {
        remainingScrewsCount--;
        Debug.Log($"[Chassis Track] Screw removed from {deviceName}. Remaining: {remainingScrewsCount}");

        if (remainingScrewsCount <= 0)
        {
            isChassisUnbolted = true;
            Debug.Log("[Chassis Unlocked] All screws removed! The minigame panels are now accessible.");
        }
    }
}