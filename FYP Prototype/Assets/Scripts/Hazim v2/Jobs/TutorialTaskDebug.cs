using UnityEngine;

/// <summary>Temporary electric-box, PC and tool-sorting shortcuts; disable or remove for release.</summary>
[DisallowMultipleComponent]
public class TutorialTaskDebug : MonoBehaviour
{
    public bool enableDebugShortcuts = true;
    public ElectricBoxAssemblyController electricBoxAssembly;
    public bool removeLooseElectricParts = true;
    public KeyCode completeElectricBoxKey = KeyCode.F8;
    private bool completingElectricBox;
    public PCAssemblyController pcAssembly;
    public ToolSortingManager sortingManager;
    [Tooltip("Remove unplaced, uncarried SortableTools after debug completion. Placed and held tools are kept.")]
    public bool removeLooseTools = true;
    public KeyCode completePCKey = KeyCode.F9;
    public KeyCode completeSortingKey = KeyCode.F10;
    private bool completingPC;

    private void Update()
    {
        if (!enableDebugShortcuts) return;
        if (Input.GetKeyDown(completeElectricBoxKey)) CompleteElectricBox();
        if (Input.GetKeyDown(completePCKey)) CompletePC();
        if (Input.GetKeyDown(completeSortingKey)) CompleteToolSorting();
    }

    [ContextMenu("Debug Complete Electric Box (Play Mode)")]
    public void CompleteElectricBox()
    {
        if (!Application.isPlaying || !enableDebugShortcuts || completingElectricBox) return;
        if (electricBoxAssembly == null || electricBoxAssembly is PCAssemblyController)
        {
            Debug.LogWarning("[Tutorial Debug] Assign Electric Box Assembly (not the PC).", this);
            return;
        }
        completingElectricBox = true;
        try { ElectricBoxDebugComplete.CompleteAssembly(electricBoxAssembly, removeLooseElectricParts, this); }
        finally { completingElectricBox = false; }
    }

    [ContextMenu("Debug Complete PC (Play Mode)")]
    public void CompletePC()
    {
        if (!Application.isPlaying || !enableDebugShortcuts || completingPC) return;
        if (pcAssembly == null) pcAssembly = FindFirstObjectByType<PCAssemblyController>();
        if (pcAssembly == null)
        {
            Debug.LogWarning("[Tutorial Debug] Assign PC Assembly.", this);
            return;
        }
        pcAssembly.InitializeAssembly();
        if (!pcAssembly.IsReady || !pcAssembly.isActiveAndEnabled) return;
        completingPC = true;
        try
        {
            // Normal installation checks preserve the electric-box power requirement.
            foreach (var part in pcAssembly.requiredParts)
                if (!part.installed && !pcAssembly.TryInstall(part.socket, part.partId))
                {
                    Debug.LogWarning($"[Tutorial Debug] PC completion stopped at {part.partId}. See the PC Repair message above for the reason.", this);
                    return;
                }
            Debug.Log("[Tutorial Debug] PC components installed. The normal case-closing sequence will finish the task.", this);
        }
        finally { completingPC = false; }
    }

    [ContextMenu("Debug Complete Tool Sorting (Play Mode)")]
    public void CompleteToolSorting()
    {
        if (!Application.isPlaying || !enableDebugShortcuts) return;
        if (sortingManager == null) sortingManager = ToolSortingManager.Instance;
        if (sortingManager == null) sortingManager = FindFirstObjectByType<ToolSortingManager>();
        if (sortingManager == null)
        {
            Debug.LogWarning("[Tutorial Debug] Assign Sorting Manager.", this);
            return;
        }
        var timer = sortingManager.timerManager != null ? sortingManager.timerManager : ShiftTimerManager.Instance;
        if (timer == null || timer.CurrentState != ShiftTimerManager.ShiftState.Active)
        {
            Debug.LogWarning("[Tutorial Debug] Start the shift before completing tool sorting.", this);
            return;
        }
        sortingManager.DebugCompleteSorting();
        if (!removeLooseTools) return;

        // Stop current batches from adding more floor tools after cleanup.
        foreach (var spawner in FindObjectsByType<ToolSpawnManager>(FindObjectsSortMode.None))
            spawner.CancelPendingSpawns();
        int removed = 0;
        foreach (var tool in FindObjectsByType<SortableTool>(FindObjectsSortMode.None))
        {
            if (tool.IsPlacedInZone || tool.IsCarried) continue;
            if (tool.GetComponentInParent<InstalledAssemblyPart>(true) != null ||
                tool.GetComponentInParent<ElectricBoxPartPickup>(true) != null ||
                tool.GetComponentInParent<ElectricBoxSocket>(true) != null) continue;
            tool.gameObject.SetActive(false);
            Destroy(tool.gameObject);
            removed++;
        }
        Debug.Log($"[Tutorial Debug] Removed {removed} loose tools. Placed, carried and inventory tools were kept.", this);
    }
}