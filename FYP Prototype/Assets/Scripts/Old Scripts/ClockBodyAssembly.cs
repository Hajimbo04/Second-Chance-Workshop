using UnityEngine;

/// <summary>
/// Attach to main Clock_Body cube so clicking it triggers the final casing reassembly.
/// </summary>
public class ClockBodyAssembly : MonoBehaviour
{
    [Header("Reassembly Visual References")]
    public GameObject coverPlateObject;
    public GameObject coverScrewObject;

    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
    }

    void OnMouseDown()
    {
        if (manager == null || manager.isGameCompleted) return;

        // If the LED is successfully seated inside, let the click reassemble the device
        if (manager.isDeviceB_Populated)
        {
            // Visual Feedback: Re-enable the protective plates to show a finished build
            if (coverPlateObject != null) coverPlateObject.SetActive(true);
            if (coverScrewObject != null) coverScrewObject.SetActive(true);

            manager.ReassembleDeviceB();
        }
        else
        {
            manager.UpdateStatusLog("Status: Broken Clock. Demands a functioning light source inside before sealing.");
        }
    }
}