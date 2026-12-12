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

    // F26: Workbench supports up to 2 items (1 Customer + 1 Donor)
    [HideInInspector] public ItemPickupController customerItem;
    [HideInInspector] public ItemPickupController donorItem;

    public bool HasCustomerItem => customerItem != null;
    public bool HasDonorItem => donorItem != null;

    private PlayerCarryController cachedCarryController;

    void Start()
    {
        if (dropPoint == null)
        {
            dropPoint = this.transform;
        }
    }

    void Update()
    {
        if (isWorkbenchZone)
        {
            if (customerItem != null && customerItem.transform.parent != dropPoint)
            {
                customerItem = null;
            }
            if (donorItem != null && donorItem.transform.parent != dropPoint)
            {
                donorItem = null;
            }

            currentItem = customerItem != null ? customerItem : donorItem;
            IsOccupied = (customerItem != null && donorItem != null);
            return;
        }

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

    public bool CanAcceptWorkbenchItem(ItemPickupController item)
    {
        if (item == null) return false;
        if (!isWorkbenchZone) return !IsOccupied;
        return item.isCustomerItem ? !HasCustomerItem : !HasDonorItem;
    }

    public ItemPickupController GetOtherWorkbenchItem(ItemPickupController item)
    {
        if (!isWorkbenchZone || item == null) return null;
        return item.isCustomerItem ? donorItem : customerItem;
    }

    public void SetOccupied(ItemPickupController item)
    {
        if (isWorkbenchZone && item != null)
        {
            if (item.isCustomerItem) customerItem = item;
            else donorItem = item;

            currentItem = customerItem != null ? customerItem : donorItem;
            IsOccupied = (customerItem != null && donorItem != null);
            return;
        }

        IsOccupied = true;
        currentItem = item;
    }

    public void ClearOccupancy(ItemPickupController specificItem = null)
    {
        if (isWorkbenchZone)
        {
            if (specificItem == null)
            {
                customerItem = null;
                donorItem = null;
            }
            else
            {
                if (customerItem == specificItem) customerItem = null;
                if (donorItem == specificItem) donorItem = null;
            }

            currentItem = customerItem != null ? customerItem : donorItem;
            IsOccupied = (customerItem != null && donorItem != null);
            return;
        }

        IsOccupied = false;
        currentItem = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryTrashFreeDroppedCollider(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTrashFreeDroppedCollider(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision != null) TryTrashFreeDroppedCollider(collision.collider);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision != null) TryTrashFreeDroppedCollider(collision.collider);
    }

    private void TryTrashFreeDroppedCollider(Collider other)
    {
        if (!isTrashBin || other == null) return;

        ItemPickupController item = other.GetComponentInParent<ItemPickupController>();
        if (item == null || !item.enabled) return;

        if (cachedCarryController == null)
        {
            cachedCarryController = FindFirstObjectByType<PlayerCarryController>();
        }
        if (cachedCarryController == null) return;
        if (cachedCarryController.HeldItem == item) return;
        if (!cachedCarryController.IsFreeDroppedItem(item)) return;

        cachedCarryController.TrashItem(item, this);
    }
}
