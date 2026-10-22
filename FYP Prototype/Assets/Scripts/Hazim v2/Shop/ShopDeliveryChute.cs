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
        // Monitor the state of the spawned item. If the player picks it up or destroys it, clear the bay.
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

    public void SpawnPurchasedItem(GameObject itemPrefab, string partID)
    {
        if (!CanReceiveItem() || itemPrefab == null) return;

        Vector3 spawnPos = deliverySpawnPoint.position;
        Quaternion spawnRot = deliverySpawnPoint.rotation;

        currentSpawnedItem = Instantiate(itemPrefab, spawnPos, spawnRot);
        currentSpawnedItem.transform.SetParent(deliverySpawnPoint);
        isBayOccupied = true;

        // Ensure the item has an ItemPickupController so the player can carry it
        ItemPickupController pickupCtrl = currentSpawnedItem.GetComponent<ItemPickupController>();
        if (pickupCtrl == null)
        {
            pickupCtrl = currentSpawnedItem.AddComponent<ItemPickupController>();
        }

        // Attach the part ID so the inventory drawer can recognise this item (bug A16)
        PhysicalReplacementPart repPart = currentSpawnedItem.GetComponent<PhysicalReplacementPart>();
        if (repPart == null)
        {
            repPart = currentSpawnedItem.AddComponent<PhysicalReplacementPart>();
        }
        repPart.partID = partID;

        // Configure as a donor/store item (not a customer job)
        pickupCtrl.isCustomerItem = false;
        pickupCtrl.UpdateBaseTablePosition(spawnPos, spawnRot);

        // Ensure colliders are enabled so the player can look at and pick it up
        Collider[] colliders = currentSpawnedItem.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders)
        {
            if (col != null) col.enabled = true;
        }

        Debug.Log($"[Shop Delivery] Item spawned on tray: {currentSpawnedItem.name}. Clear the bay before buying more!");
    }

    public void ClearBay()
    {
        isBayOccupied = false;
        currentSpawnedItem = null;
    }
}