using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages global game states, the player's wallet, eco-currency, workbench buffers, 
/// running gameplay timers, and level evaluation states.
/// </summary>
public class PrototypeManager : MonoBehaviour
{
    [Header("UI Reference Elements")]
    public TextMeshProUGUI statusLogText;
    public GameObject victoryPanel;
    public TextMeshProUGUI victoryTimeText;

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
    public bool isDeviceB_CoverRemoved = false;
    public bool isDeviceB_Populated = false;
    public bool isDeviceB_Fixed = false;

    [Header("Systems & Evaluation")]
    public bool isGameCompleted = false;
    private float gameplayTimer = 0f;
    private bool isTimerActive = true;

    void Start()
    {
        if (victoryPanel != null) victoryPanel.SetActive(false);
        UpdateStatusLog("Goal: Fix Device B. Click the clock screw to begin disassembly!");
    }

    void Update()
    {
        if (isTimerActive && !isGameCompleted)
        {
            gameplayTimer += Time.deltaTime;
        }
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
    }

    public void RegisterScrewRemoved()
    {
        isDeviceA_Unscrewed = true;
        UpdateStatusLog("Casing unscrewed! Casing cover removed. Extract the LED.");
    }

    public void RegisterDeviceBScrewRemoved()
    {
        isDeviceB_Unscrewed = true;
        UpdateStatusLog("Device B screw removed! The cover casing plate is now unlocked.");
    }

    public void RegisterCoverPlateRemoved()
    {
        isDeviceB_CoverRemoved = true;
        UpdateStatusLog("Casing plate removed! The empty component socket is now open.");
    }

    public void RegisterPartHarvested(ComponentData component)
    {
        if (component == null) return;

        playerWorkbenchBuffer.Add(component);
        isDeviceA_Scrapped = true;
        UpdateStatusLog($"Harvest complete! 1x {component.componentID} added to your workbench buffer.");
    }

    /// <summary>
    /// Checks player inventory and validates compatibility, marking the socket as populated.
    /// </summary>
    public bool TryInstallPartToDeviceB(string requiredCategory)
    {
        if (isDeviceB_Populated) return false;

        // PROGRESSION RULE: Socket is physically hidden inside the cover plate
        if (!isDeviceB_CoverRemoved)
        {
            UpdateStatusLog("Access Denied! The socket is still protected by the casing cover.");
            return false;
        }

        ComponentData compatiblePart = playerWorkbenchBuffer.Find(p => p.category == requiredCategory);

        if (compatiblePart != null)
        {
            if (compatiblePart.componentID == "Standard_LED" && compatiblePart.isFunctional)
            {
                playerWorkbenchBuffer.Remove(compatiblePart);
                isDeviceB_Populated = true;
                ecoScore += 100;

                UpdateStatusLog("Success! Standard LED inserted. Now reassemble the casing to complete the repair!");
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
            UpdateStatusLog("Failed: No compatible 'Light Emission' components in your workbench buffer!");
            return false;
        }
    }

    /// <summary>
    /// Seals the device back up, completes the loop, freezes input, and triggers the Victory screen.
    /// </summary>
    public void ReassembleDeviceB()
    {
        if (isGameCompleted) return;

        if (!isDeviceB_Populated)
        {
            UpdateStatusLog("You cannot close the casing yet! The internal socket is still empty.");
            return;
        }

        // Finalize repair state
        isDeviceB_Fixed = true;
        isGameCompleted = true;
        isTimerActive = false;

        UpdateStatusLog("Excellent work! Device B is fully reassembled, sealed, and functional!");

        // Display results to the player
        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }
        if (victoryTimeText != null)
        {
            victoryTimeText.text = $"Total Assembly Time: {gameplayTimer:F1} seconds\nEco Score Gained: {ecoScore} pts";
        }
    }
}