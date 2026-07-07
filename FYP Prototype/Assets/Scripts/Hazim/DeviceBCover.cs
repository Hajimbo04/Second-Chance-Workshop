using UnityEngine;

/// <summary>
/// Attach this to the Device_B_Cover plate child to simulate removing structural barriers.
/// </summary>
public class DeviceBCover : MonoBehaviour
{
    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
    }

    void OnMouseDown()
    {
        if (manager == null || manager.isGameCompleted) return;

        // ENFORCE PROGRESSION RULE: Cannot pull cover off if screw is still locking it
        if (!manager.isDeviceB_Unscrewed)
        {
            manager.UpdateStatusLog("Access Denied! Casing panel is held tightly by the cover screw.");
            return;
        }

        // Hide plate to reveal the socket underneath
        gameObject.SetActive(false);
        manager.RegisterCoverPlateRemoved();
    }
}