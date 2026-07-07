using UnityEngine;

/// <summary>
/// Handles component verification and installation on the recipient device.
/// </summary>
public class RecipientSocket : MonoBehaviour
{
    [Header("Required Slot Attributes")]
    [Tooltip("The category of component allowed in this slot.")]
    public string targetCategory = "Light Emission";

    [Header("Visual Feedback References")]
    public GameObject fixedVisualRepresentation;

    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
        if (manager == null)
        {
            Debug.LogError("RecipientSocket: PrototypeManager could not be found in the active scene");
        }
    }

    /// <summary>
    /// Handles clicking on the socket, checks safety barriers, and triggers installation logic.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null || manager.isDeviceB_Fixed) return;

        // ENFORCE PROGRESSION RULE:
        // Player cannot insert parts if the cover screw is still intact
        if (!manager.isDeviceB_Unscrewed)
        {
            manager.UpdateStatusLog("Access Denied! The socket is blocked by a safety screw.");
            return;
        }

        // Attempt to validate and install compatible part from workbench buffer
        bool success = manager.TryInstallPartToDeviceB(targetCategory);

        if (success)
        {
            // Turn on the glowing LED visual inside Device B
            if (fixedVisualRepresentation != null)
            {
                fixedVisualRepresentation.SetActive(true);
            }
            else
            {
                Debug.LogWarning("RecipientSocket: Fixed LED Visual reference is missing");
            }
        }
    }
}