using System.Collections.Generic;
using UnityEngine;

public class DonorDevice : MonoBehaviour
{
    [Header("Device Metadata")]
    public string deviceName = "Handheld Gaming Console";
    public string rarityGroup = "Common"; // Maps back to your Model A Loot Table!

    [Header("Harvesting Mechanical Flags")]
    [Tooltip("Must be true (screws removed via screwdriver) before components can be pulled out.")]
    public bool isChassisUnbolted = false;
    
    [Header("Internal Component Sockets")]
    [Tooltip("Assign the child sub-components attached to this device chassis.")]
    public List<ReplaceableComponent> internalComponents = new List<ReplaceableComponent>();

    /// <summary>
    /// Evaluates if a target sub-component is eligible for extraction.
    /// </summary>
    public bool CanHarvestComponent(ReplaceableComponent component)
    {
        if (!isChassisUnbolted)
        {
            Debug.LogWarning($"[Interaction] Cannot harvest! The {deviceName} chassis screws are still tightly secured.");
            return false;
        }

        if (!internalComponents.Contains(component))
        {
            Debug.LogError($"[Interaction] Error: {component.componentName} does not belong to this device.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Programmatically simulates unscrewing the device casing.
    /// </summary>
    [ContextMenu("Unscrew Chassis Brackets")]
    public void UnscrewChassis()
    {
        isChassisUnbolted = true;
        Debug.Log($"[Tactile Interaction] Casing brackets loose on {deviceName}. Internal components exposed!");
    }
}