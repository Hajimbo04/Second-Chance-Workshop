using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SortableTool))]
public class ScrewdriverTool : MonoBehaviour
{
    public ScrewdriverType type = ScrewdriverType.Type1;
    public bool EligibleForInventory { get; private set; }

    // Called before the existing pickup operation removes the tool from its zone.
    public void RecordPickup(ToolPlacementZone zone)
    {
        var sorting = ToolSortingManager.Instance;
        EligibleForInventory = zone != null && sorting != null && sorting.HasCompletedSorting &&
            string.Equals(zone.zoneCategory, "Pegboard", System.StringComparison.OrdinalIgnoreCase);
    }
}