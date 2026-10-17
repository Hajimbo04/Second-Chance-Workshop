using UnityEngine;

/// <summary>
/// Phase 11.2 & 11.3: Defines a physical location where carried items can be placed.
/// Can act as a Workbench, a Shelf Slot, a Customer Inbox, or a Trash Bin.
/// </summary>
public class WorkshopDropZone : MonoBehaviour
{
    [Tooltip("Check this ONLY for the main Workbench table zone where tools are used.")]
    public bool isWorkbenchZone = false;

    [Header("Phase 11.3 Additions")]
    [Tooltip("Check this to destroy dropped items and grant a small Eco-Point recycling bonus!")]
    public bool isTrashBin = false;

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
        // --- BULLETPROOF FIX FOR PICKUP/DROP BUG ---
        // Auto-clear occupancy if the item is destroyed, OR if the player physically picked it up
        // (which changes its transform parent away from the DropZone's dropPoint).
        if (IsOccupied)
        {
            bool itemDestroyed = (currentItem == null);
            bool itemCarriedAway = !itemDestroyed && currentItem.transform.parent != dropPoint;

            if (itemDestroyed || itemCarriedAway)
            {
                ClearOccupancy();
            }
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