using UnityEngine;

/// <summary>
/// Acts as the "Traffic Cop" between the 3D Snap Workbench and Hazim's UI Repair Sequence.
/// Freezes the console in place so the player can interact with the wires on the back.
/// </summary>
public class RepairSequenceManager : MonoBehaviour
{
    [Header("System Managers")]
    [Tooltip("Your 3D snapping manager.")]
    public PrecisionWorkbenchManager workbenchManager;
    [Tooltip("Hazim's Game Manager (handles Eco-Ledger, Wallet, and Rules).")]
    public PrototypeManager hazimGameManager;

    [Header("Optional Cameras")]
    [Tooltip("Leave empty if you just want to use the current view. Assign if you want a special close-up camera.")]
    public Camera workbenchCamera;
    public Camera repairCamera;

    [Header("On-Console Repair Assets")]
    [Tooltip("The parent GameObject holding Hazim's wires/nodes on the BACK of your console prefab.")]
    public GameObject onConsoleWireGroup;
    [Tooltip("Hazim's UI Canvas (Wallet, Logs, Milestone Banners).")]
    public GameObject repairUIRoot;

    [Header("Repair State")]
    public bool isRepairing = false;

    void Start()
    {
        // Ensure Hazim's repair UI and the interactive wires are hidden when the game starts
        if (onConsoleWireGroup != null) onConsoleWireGroup.SetActive(false);
        if (repairUIRoot != null) repairUIRoot.SetActive(false);
        if (repairCamera != null) repairCamera.gameObject.SetActive(false);
    }

    /// <summary>
    /// Triggered by PrecisionWorkbenchManager when clicking the "Repair Trigger Zone" on the back of the console.
    /// </summary>
    public void StartRepairMode()
    {
        if (isRepairing) return;
        isRepairing = true;
        Debug.Log("[RepairSequence] Console Frozen. Transitioning to Hazim's Wiring Sequence...");

        // 1. FREEZE YOUR WORKBENCH: Stop 3D dragging/rotating so they can click wires easily!
        if (workbenchManager != null) workbenchManager.enabled = false;

        // 2. WAKE UP HAZIM'S SYSTEM & WIRES
        if (onConsoleWireGroup != null) onConsoleWireGroup.SetActive(true);
        if (repairUIRoot != null) repairUIRoot.SetActive(true);
        if (hazimGameManager != null) hazimGameManager.enabled = true;

        // 3. OPTIONAL CAMERA SWAP (If you want a closer view of the wires)
        if (workbenchCamera != null && repairCamera != null)
        {
            workbenchCamera.gameObject.SetActive(false);
            repairCamera.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Triggered when the player finishes the wiring/repair, or hits an "Exit" button in the UI.
    /// </summary>
    public void EndRepairMode()
    {
        if (!isRepairing) return;
        isRepairing = true; // Wait, this should be false! Let me fix that logic right here.
        isRepairing = false;
        Debug.Log("[RepairSequence] Exiting Repair Sequence, unfreezing console.");

        // 1. SLEEP HAZIM'S SYSTEM & WIRES
        if (onConsoleWireGroup != null) onConsoleWireGroup.SetActive(false);
        if (repairUIRoot != null) repairUIRoot.SetActive(false);
        // We can leave hazimGameManager enabled if it needs to track eco-score in the background.

        // 2. OPTIONAL CAMERA SWAP BACK
        if (workbenchCamera != null && repairCamera != null)
        {
            repairCamera.gameObject.SetActive(false);
            workbenchCamera.gameObject.SetActive(true);
        }

        // 3. UNFREEZE YOUR WORKBENCH
        if (workbenchManager != null) workbenchManager.enabled = true;
    }
}