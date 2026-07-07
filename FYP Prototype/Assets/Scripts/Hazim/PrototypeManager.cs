using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages global game states, player wallet, eco-currency, workbench buffers, 
/// running gameplay timers, the Online Shop bypass, and educational pop-ups.
/// </summary>
public class PrototypeManager : MonoBehaviour
{
    [Header("UI Reference Elements (HUD)")]
    public TextMeshProUGUI statusLogText;
    public TextMeshProUGUI walletText;
    public TextMeshProUGUI ecoScoreText; 

    [Header("UI Reference Panels")]
    public GameObject victoryPanel;
    public TextMeshProUGUI victoryTimeText;
    public GameObject shopPanel;
    public GameObject educationalPanel;

    [Header("Thesis Core Metrics")]
    public int playerWallet = 10;
    public int ecoScore = 0;

    [Header("Assets & Resources")]
    [Tooltip("Drag the Asset_Standard_LED ScriptableObject from your project window into this slot.")]
    public ComponentData standardLedAsset;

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
    public bool isEducationalPopupActive = false;
    private float gameplayTimer = 0f;
    private bool isTimerActive = true;

    void Start()
    {
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (shopPanel != null) shopPanel.SetActive(false);
        if (educationalPanel != null) educationalPanel.SetActive(false);

        UpdateHUD(); 
        UpdateStatusLog("Goal: Fix Device B. Click the clock screw to begin, or open the Shop to buy a part!");
    }

    void Update()
    {
        if (isTimerActive && !isGameCompleted && !isEducationalPopupActive)
        {
            gameplayTimer += Time.deltaTime;
        }
    }

    /// <summary>
    /// Helper method to verify if a click interaction should be registered.
    /// </summary>
    public bool CanInteract()
    {
        return !isGameCompleted && !isEducationalPopupActive;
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

    /// <summary>
    /// Updates the live player stats on the active HUD.
    /// </summary>
    public void UpdateHUD()
    {
        if (walletText != null)
        {
            walletText.text = $"Wallet: ${playerWallet}";
        }
        if (ecoScoreText != null)
        {
            ecoScoreText.text = $"Eco-Score: {ecoScore} pts";
        }
    }

    /// <summary>
    /// Toggles the Online Shop UI overlay.
    /// </summary>
    public void ToggleShop()
    {
        if (!CanInteract()) return;

        if (shopPanel != null)
        {
            shopPanel.SetActive(!shopPanel.activeSelf);
        }
    }

    /// <summary>
    /// Deducts $5 and bypasses the extraction of Device A.
    /// </summary>
    public void BuyNewLEDFromStore()
    {
        if (!CanInteract()) return;

        if (playerWallet >= 5)
        {
            playerWallet -= 5;
            UpdateHUD(); 

            if (standardLedAsset != null)
            {
                playerWorkbenchBuffer.Add(standardLedAsset);
                UpdateStatusLog("Purchased 1x Brand New LED for $5. It is now on your workbench!");
            }
            else
            {
                Debug.LogError("PrototypeManager: Standard LED Asset reference is missing on the manager component!");
            }

            if (shopPanel != null) shopPanel.SetActive(false);
        }
        else
        {
            UpdateStatusLog("Insufficient funds! You cannot afford to bypass the repair.");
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
    /// Checks player inventory, validates compatibility, and handles popup triggers.
    /// </summary>
    public bool TryInstallPartToDeviceB(string requiredCategory)
    {
        if (isDeviceB_Populated || !CanInteract()) return false;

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

                // EVALUATION LOOP:
                if (isDeviceA_Scrapped)
                {
                    ecoScore += 100;
                    UpdateStatusLog("Success! Salvaged LED inserted. Review the Ecological Log.");
                    TriggerEducationalPrompt(); // Intercepts loop here for sustainable path
                }
                else
                {
                    ecoScore += 0;
                    UpdateStatusLog("Success! Brand new LED inserted. Now reassemble the casing to finish!");
                }

                UpdateHUD(); 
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
    /// Pauses background timers and pops up the educational prompt.
    /// </summary>
    private void TriggerEducationalPrompt()
    {
        if (educationalPanel != null)
        {
            isEducationalPopupActive = true;
            educationalPanel.SetActive(true);
        }
    }

    /// <summary>
    /// Triggered by the button click on the educational panel overlay.
    /// </summary>
    public void DismissEducationalPrompt()
    {
        isEducationalPopupActive = false;
        if (educationalPanel != null)
        {
            educationalPanel.SetActive(false);
        }
        UpdateStatusLog("Insight Logged! Now click on the main Clock Body to seal and complete the repair.");
    }

    /// <summary>
    /// Seals the device back up, completes the loop, freezes input, and triggers the Victory screen.
    /// </summary>
    public void ReassembleDeviceB()
    {
        if (isGameCompleted || isEducationalPopupActive) return;

        if (!isDeviceB_Populated)
        {
            UpdateStatusLog("You cannot close the casing yet! The internal socket is still empty.");
            return;
        }

        isDeviceB_Fixed = true;
        isGameCompleted = true;
        isTimerActive = false;

        UpdateStatusLog("Excellent work! Device B is fully reassembled, sealed, and functional!");

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }
        if (victoryTimeText != null)
        {
            string ecoReportResult = isDeviceA_Scrapped 
                ? $"Efficiency Rank: S (Circular Pioneer)\nEco Score: {ecoScore} pts (Upcycled!)" 
                : $"Efficiency Rank: C (High Waste Consumer)\nEco Score: {ecoScore} pts (Purchased New)";

            victoryTimeText.text = $"Total Assembly Time: {gameplayTimer:F1} seconds\nRemaining Capital: ${playerWallet}\n{ecoReportResult}";
        }
    }
}
