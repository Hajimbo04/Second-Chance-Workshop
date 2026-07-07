using UnityEngine;

/// <summary>
/// Attach this to the Device B screw primitive to manage the recipient block removal.
/// </summary>
public class DeviceBScrew : MonoBehaviour
{
    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
        if (manager == null)
        {
            Debug.LogError("DeviceBScrew: PrototypeManager could not be found in the scene");
        }
    }

    /// <summary>
    /// When clicked, deactivate the blocking screw object and update the manager.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null) return;
        gameObject.SetActive(false);
        manager.RegisterDeviceBScrewRemoved();
    }
}