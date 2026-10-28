using UnityEngine;

public class ShopDeliveryChute : MonoBehaviour
{
    [Header("Delivery Settings")]
    [Tooltip("The exact transform where purchased items will spawn.")]
    public Transform deliverySpawnPoint;

    [Header("Queue State Tracking")]
    [Tooltip("Tracks whether an item is currently sitting on the delivery tray awaiting pickup.")]
    public bool isBayOccupied = false;
    private GameObject currentSpawnedItem = null;

    void Start()
    {
        if (deliverySpawnPoint == null)
        {
            deliverySpawnPoint = this.transform;
        }
    }

    void Update()
    {
        if (isBayOccupied)
        {
            if (currentSpawnedItem == null)
            {
                ClearBay();
            }
            else
            {
                ItemPickupController pickup = currentSpawnedItem.GetComponent<ItemPickupController>();
                if (pickup != null && pickup.isPickedUp)
                {
                    ClearBay();
                }
            }
        }
    }

    public bool CanReceiveItem()
    {
        return !isBayOccupied && currentSpawnedItem == null;
    }

        public void SpawnPurchasedItem(GameObject itemPrefab, string partID, int quantity = 1)
    {
        if (!CanReceiveItem() || itemPrefab == null) return;

        Vector3 spawnPos = deliverySpawnPoint.position;
        Quaternion spawnRot = deliverySpawnPoint.rotation;

        currentSpawnedItem = Instantiate(itemPrefab, spawnPos, spawnRot);
        currentSpawnedItem.transform.SetParent(deliverySpawnPoint);
        isBayOccupied = true;

        ItemPickupController pickupCtrl = currentSpawnedItem.GetComponent<ItemPickupController>();
        if (pickupCtrl == null)
        {
            pickupCtrl = currentSpawnedItem.AddComponent<ItemPickupController>();
        }

        PhysicalReplacementPart repPart = currentSpawnedItem.GetComponent<PhysicalReplacementPart>();
        if (repPart == null)
        {
            repPart = currentSpawnedItem.AddComponent<PhysicalReplacementPart>();
        }
        repPart.partID = partID;
        repPart.SetStackQuantity(quantity);

        pickupCtrl.isCustomerItem = false;
        pickupCtrl.UpdateBaseTablePosition(spawnPos, spawnRot);

        Collider[] colliders = currentSpawnedItem.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders)
        {
            if (col != null) col.enabled = true;
        }

        Debug.Log($"[Shop Delivery] Item spawned on tray: {currentSpawnedItem.name} (x{quantity}). Clear the bay before buying more!");
    }

    public void ClearBay()
    {
        isBayOccupied = false;
        currentSpawnedItem = null;
    }
}