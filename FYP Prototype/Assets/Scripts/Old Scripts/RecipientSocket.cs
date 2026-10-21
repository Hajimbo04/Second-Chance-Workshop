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
    }

    void OnMouseDown()
    {
        if (manager == null || manager.isDeviceB_Fixed) return;

        if (!manager.isDeviceB_Unscrewed)
        {
            manager.UpdateStatusLog("Access Denied! The socket is blocked by a safety screw.");
            return;
        }

        // --- GLOBAL INVENTORY HOOK ---
        // Look for a compatible part in our global pocket
        ComponentData compatiblePart = GlobalInventory.Instance.harvestedParts.Find(p => p.category == targetCategory);

        if (compatiblePart != null)
        {
            // Remove it from our pocket
            GlobalInventory.Instance.harvestedParts.Remove(compatiblePart);

            // Tell Hazim's manager that the device is now populated
            manager.isDeviceB_Populated = true;
            manager.UpdateStatusLog($"Success! Installed {compatiblePart.componentID} from inventory.");

            // Turn on the glowing LED visual inside Device B
            if (fixedVisualRepresentation != null)
            {
                fixedVisualRepresentation.SetActive(true);
            }
        }
        else
        {
            manager.UpdateStatusLog($"Failed: No functional '{targetCategory}' component in your inventory!");
        }
    }
}