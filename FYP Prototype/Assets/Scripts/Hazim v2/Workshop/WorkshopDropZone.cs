using UnityEngine;

public class WorkshopDropZone : MonoBehaviour
{
    [Tooltip("Check this ONLY for the main Workbench table zone where tools are used.")] 
    public bool isWorkbenchZone = false;

    [Tooltip("Check this to destroy dropped items and grant a small Eco-Point recycling bonus!")]
    public bool isTrashBin = false;

    [Tooltip("Check this to make this zone the Delivery Outbox for finished customer jobs.")]
    public bool isDeliveryTray = false;

    [Tooltip("Check this to make this zone the Restocking Deposit Tray for new shop parts.")]
    public bool isInventoryDeposit = false;

    [Tooltip("Check this for the Customer Inbox Tray. Players cannot drop items here; it is only populated by JobManager spawning.")]
    public bool isInboxTray = false;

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