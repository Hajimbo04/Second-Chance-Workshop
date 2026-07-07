using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages global game states, the player's wallet, eco-currency, and workbench inventories.
/// </summary>
public class PrototypeManager : MonoBehaviour
{
    [Header("UI Reference Elements")]
    public TextMeshProUGUI statusLogText;

    [Header("Thesis Core Metrics")]
    public int playerWallet = 10;
    public int ecoScore = 0;

    [Header("Inventory & State Tracking")]
    [Tooltip("The runtime inventory buffer holding all salvaged component data assets.")]
    public List<ComponentData> playerWorkbenchBuffer = new List<ComponentData>();
    
    // Safety progression states (Device A)
    public bool isDeviceA_Unscrewed = false;
    public bool isDeviceA_Scrapped = false;

    // Safety progression states (Device B)
    public bool isDeviceB_Unscrewed = false;
    public bool isDeviceB_Fixed = false;

    void Start()
    {
        UpdateStatusLog("Goal: Fix Device B. Inspect devices, or start disassembling Device A!");
    }

    /// <summary>
    /// Updates the main UI status log text.
    /// </summary>
    public void UpdateStatusLog(string message)
    {
        if (statusLogText != null)
        {
            statusLogText.text = message;
        }
        else
        {
            Debug.LogWarning("Status Log Text UI reference is missing!");
        }
    }

    /// <summary>
    /// Registers when Device A's safety screws have been removed.
    /// </summary>
    public void RegisterScrewRemoved()
    {
        isDeviceA_Unscrewed = true;
        UpdateStatusLog("Casing unscrewed! Device A cover removed. You can now safely extract the LED.");
    }

    /// <summary>
    /// Registers when Device B's safety screws have been removed.
    /// </summary>
    public void RegisterDeviceBScrewRemoved()
    {
        isDeviceB_Unscrewed = true;
        UpdateStatusLog("Device B cover unscrewed! The empty component socket is now open.");
    }

    /// <summary>
    /// Appends a newly salvaged component data asset into the workbench buffer.
    /// </summary>
    public void RegisterPartHarvested(ComponentData component)
    {
        if (component == null) return;

        playerWorkbenchBuffer.Add(component);
        isDeviceA_Scrapped = true;
        UpdateStatusLog($"Harvest complete! 1x {component.componentID} added to your workbench buffer.");
        
        Debug.Log($"[Inventory Update] Buffer Count: {playerWorkbenchBuffer.Count}. Contained items:");
        foreach (var item in playerWorkbenchBuffer)
        {
            Debug.Log($"- ID: {item.componentID} | Category: {item.category}");
        }
    }

    /// <summary>
    /// Checks the player inventory for a compatible part and executes the upcycling logic.
    /// </summary>
    /// <param name="requiredCategory">The required category of component.</param>
    /// <returns>True if validation passes and installation succeeds, false otherwise.</returns>
    public bool TryInstallPartToDeviceB(string requiredCategory)
    {
        if (isDeviceB_Fixed) return false;

        // Search the inventory buffer for a component matching the required category
        ComponentData compatiblePart = playerWorkbenchBuffer.Find(p => p.category == requiredCategory);

        if (compatiblePart != null)
        {
            // CRITICAL VALIDATION CHECK: Verify specific tag attributes and functional status
            if (compatiblePart.componentID == "Standard_LED" && compatiblePart.isFunctional)
            {
                // Remove the spent component from inventory
                playerWorkbenchBuffer.Remove(compatiblePart);
                isDeviceB_Fixed = true;

                // Award sustainability points (Upcycling Reward Model: $EcoScore = EcoScore + 100$)
                ecoScore += 100;

                UpdateStatusLog("Success! Standard LED installed into Device B. The clock is fixed!");
                return true;
            }
            else
            {
                UpdateStatusLog("Validation Failed: The component is non-functional or incompatible!");
                return false;
            }
        }
        else
        {
            UpdateStatusLog("Failed: No compatible 'Light Emission' components found in your workbench buffer!");
            return false;
        }
    }
}