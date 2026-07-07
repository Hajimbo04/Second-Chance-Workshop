using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// This central script manages game state, UI logs, wallet variables, and Eco-metrics.
/// </summary>
public class PrototypeManager : MonoBehaviour
{
    [Header("UI Reference Elements")]
    public TextMeshProUGUI statusLogText; 

    void Start()
    {
        UpdateStatusLog("Goal: Fix Device B. Click surrounding components to run diagnostic sweeps.");
    }

    /// <summary>
    /// Updates the main UI status log and outputs the message to the Unity Console.
    /// </summary>
    public void UpdateStatusLog(string message)
    {
        if (statusLogText != null)
        {
            statusLogText.text = message;
        }
        else
        {
            Debug.LogWarning("Status Log Text UI reference is missing on the PrototypeManager!");
        }
    }
}
