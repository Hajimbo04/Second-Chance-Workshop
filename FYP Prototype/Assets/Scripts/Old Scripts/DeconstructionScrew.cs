using UnityEngine;

/// <summary>
/// Attach this to any primitive serving as a physical screw/lock to simulate disassembly.
/// </summary>
public class DeconstructionScrew : MonoBehaviour
{
    private PrototypeManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();
        if (manager == null)
        {
            Debug.LogError("DeconstructionScrew: PrototypeManager could not be found in the scene");
        }
    }

    /// <summary>
    /// On Mouse Click, deactivate this object to represent unscrewing, then alert the manager.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null) return;
        gameObject.SetActive(false);
        manager.RegisterScrewRemoved();
    }
}
