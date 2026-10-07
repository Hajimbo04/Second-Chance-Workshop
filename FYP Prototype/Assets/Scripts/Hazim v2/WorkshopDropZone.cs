using UnityEngine;

/// <summary>
/// Phase 11.2: Defines a physical location where carried items can be placed.
/// Put this on Shelf Slots and the center of the Workbench.
/// </summary>
public class WorkshopDropZone : MonoBehaviour
{
    [Tooltip("Check this ONLY for the main Workbench table zone.")]
    public bool isWorkbenchZone = false;

    [Tooltip("The exact transform where the item should snap to. (Defaults to this transform).")]
    public Transform dropPoint;

    public bool IsOccupied { get; private set; }
    public ItemPickupController currentItem;

    void Start()
    {
        if (dropPoint == null)
        {
            dropPoint = this.transform;
        }
    }

    void Update()
    {
        // Auto-clear occupancy if the item is destroyed or picked up
        if (IsOccupied && currentItem == null)
        {
            ClearOccupancy();
        }
    }

    public void SetOccupied(ItemPickupController item)
    {
        IsOccupied = true;
        currentItem = item;
    }

    public void ClearOccupancy()
    {
        IsOccupied = false;
        currentItem = null;
    }
}