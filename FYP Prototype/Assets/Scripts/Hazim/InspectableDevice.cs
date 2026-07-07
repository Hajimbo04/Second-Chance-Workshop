using UnityEngine;

/// <summary>
/// Attach this script to any 3D primitive to turn it into an inspectable diagnostic target.
/// </summary>
public class InspectableDevice : MonoBehaviour
{
    public enum DeviceType { DeviceA_Donor, DeviceB_Recipient }
    
    [Header("Device Configuration")]
    [Tooltip("Select whether this specific object represents the donor or the recipient device.")]
    public DeviceType deviceType;

    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
        if (manager == null)
        {
            Debug.LogError("InspectableDevice: PrototypeManager could not be found in the active scene");
        }
    }

    /// <summary>
    /// This built-in Unity event triggers automatically whenever the player left-clicks
    /// on this object's 3D physical collider.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null) return;
        if (deviceType == DeviceType.DeviceA_Donor)
        {
            manager.UpdateStatusLog("Status: Irreparable Shell. Contains Salvageable Parts: 1x Functional Standard LED.");
        }
        else if (deviceType == DeviceType.DeviceB_Recipient)
        {
            manager.UpdateStatusLog("Status: Broken. Requires: 1x Light Emitting Component.");
        }
    }
}