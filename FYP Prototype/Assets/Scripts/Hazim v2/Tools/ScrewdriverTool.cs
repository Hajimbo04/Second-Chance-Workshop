using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SortableTool))]
public class ScrewdriverTool : MonoBehaviour
{
    public ScrewdriverType type = ScrewdriverType.Type1;
    [Tooltip("Automatically sets SortableTool.toolName to the display name (e.g. 'Blue Screwdriver') on Awake.")]
    public bool syncSortableToolName = true;
    public bool EligibleForInventory { get; private set; }

    private void Awake()
    {
        if (syncSortableToolName && type != ScrewdriverType.None && TryGetComponent(out SortableTool sortable))
        {
            sortable.toolName = type.ToScrewdriverName();
        }
    }

    // Called before the existing pickup operation removes the tool from its zone.
    public void RecordPickup(ToolPlacementZone zone)
    {
        var sorting = ToolSortingManager.Instance;
        EligibleForInventory = zone != null && sorting != null && sorting.HasCompletedSorting &&
            string.Equals(zone.zoneCategory, "Pegboard", System.StringComparison.OrdinalIgnoreCase);
    }
}