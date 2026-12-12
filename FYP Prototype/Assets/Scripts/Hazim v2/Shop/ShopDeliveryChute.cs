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

    public bool SpawnPurchasedItem(GameObject itemPrefab, string partID, int quantity = 1)
    {
        if (!CanReceiveItem())
        {
            Debug.LogWarning("[Shop Delivery] Cannot spawn item: delivery bay is already occupied.");
            return false;
        }
        if (itemPrefab == null)
        {
            Debug.LogError($"[Shop Delivery] Cannot spawn '{partID}': physicalPrefab is NOT assigned on this ShopItemEntry in ShopUIController!");
            return false;
        }

        if (deliverySpawnPoint == null)
        {
            deliverySpawnPoint = this.transform;
        }

        Vector3 spawnPos = deliverySpawnPoint.position;
        Quaternion spawnRot = deliverySpawnPoint.rotation;

        currentSpawnedItem = Instantiate(itemPrefab, spawnPos, spawnRot);
        currentSpawnedItem.SetActive(true);
        currentSpawnedItem.transform.SetParent(deliverySpawnPoint, true);
        isBayOccupied = true;

        // Keep spawned replacement parts resting cleanly on the tray (prevent falling through colliders)
        foreach (Rigidbody rb in currentSpawnedItem.GetComponentsInChildren<Rigidbody>(true))
        {
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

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

        Collider[] colliders = currentSpawnedItem.GetComponentsInChildren<Collider>(true);
        foreach (Collider col in colliders)
        {
            if (col != null) col.enabled = true;
        }

        Debug.Log($"[Shop Delivery] Spawned '{currentSpawnedItem.name}' (x{quantity}) at {spawnPos} (spawnPoint='{deliverySpawnPoint.name}'). Clear the bay before buying more!");
        return true;
    }

    public void ClearBay()
    {
        isBayOccupied = false;
        currentSpawnedItem = null;
    }
}