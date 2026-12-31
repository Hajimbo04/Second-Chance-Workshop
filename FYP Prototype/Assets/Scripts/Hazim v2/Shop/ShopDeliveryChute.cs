using System;
using System.Collections.Generic;
using UnityEngine;

public class ShopDeliveryChute : MonoBehaviour
{
    [Header("Delivery Settings")]
    [Tooltip("The exact transform where purchased items will spawn.")]
    public Transform deliverySpawnPoint;
    [Tooltip("Maximum number of purchased part packages that can sit on the delivery tray at once.")]
    [Min(1)] public int maxTrayItems = 3;

    [Header("Auto-Spacing Settings (Like Screw Tray)")]
    [Tooltip("Radius around deliverySpawnPoint where purchased parts can be placed.")]
    [Min(0.01f)] public float trayScatterRadius = 0.22f;
    [Tooltip("Minimum horizontal distance between spawned parts on the tray so they do not overlap.")]
    [Min(0.01f)] public float minItemSpacing = 0.14f;
    [Tooltip("Random attempts per spawned item to find a free spot before using the spot with maximum clearance.")]
    [Min(1)] public int placementAttempts = 30;

    [Header("Queue State Tracking")]
    [Tooltip("True when the delivery tray has reached maxTrayItems.")]
    public bool isBayOccupied = false;

    private readonly List<GameObject> spawnedItems = new List<GameObject>();

    public static event Action OnTrayChanged;

    public int CurrentItemCount
    {
        get
        {
            PruneCollectedItems(notifyIfChanged: false);
            return spawnedItems.Count;
        }
    }

    public int MaxTrayItems => Mathf.Max(1, maxTrayItems);
    public int RemainingSlots => Mathf.Max(0, MaxTrayItems - CurrentItemCount);

    void Start()
    {
        if (deliverySpawnPoint == null)
        {
            deliverySpawnPoint = this.transform;
        }
        UpdateBayOccupiedState();
    }

    void Update()
    {
        if (spawnedItems.Count > 0)
        {
            PruneCollectedItems(notifyIfChanged: true);
        }
    }

    private void PruneCollectedItems(bool notifyIfChanged)
    {
        bool changed = false;
        Transform trayParent = deliverySpawnPoint != null ? deliverySpawnPoint : transform;

        for (int i = spawnedItems.Count - 1; i >= 0; i--)
        {
            GameObject item = spawnedItems[i];
            if (item == null)
            {
                spawnedItems.RemoveAt(i);
                changed = true;
                continue;
            }

            ItemPickupController pickup = item.GetComponent<ItemPickupController>();
            bool pickedUpInWorkbench = pickup != null && pickup.isPickedUp;
            bool movedOffTray = item.transform.parent != trayParent;

            if (pickedUpInWorkbench || movedOffTray)
            {
                spawnedItems.RemoveAt(i);
                changed = true;
            }
        }

        if (changed)
        {
            UpdateBayOccupiedState();
            if (notifyIfChanged)
            {
                OnTrayChanged?.Invoke();
            }
        }
    }

    private void UpdateBayOccupiedState()
    {
        isBayOccupied = spawnedItems.Count >= MaxTrayItems;
    }

    public bool CanReceiveItem()
    {
        PruneCollectedItems(notifyIfChanged: false);
        return spawnedItems.Count < MaxTrayItems;
    }

    private Vector3 GetNextTraySpawnPosition()
    {
        Transform anchor = deliverySpawnPoint != null ? deliverySpawnPoint : transform;
        Vector3 center = anchor.position;

        if (spawnedItems.Count == 0)
        {
            return center;
        }

        Vector3 bestPos = center;
        float bestClearance = -1f;
        int attempts = Mathf.Max(1, placementAttempts);

        for (int i = 0; i < attempts; i++)
        {
            Vector2 offset2D = UnityEngine.Random.insideUnitCircle * trayScatterRadius;
            Vector3 candidate = new Vector3(center.x + offset2D.x, center.y, center.z + offset2D.y);

            float clearance = float.MaxValue;
            for (int j = 0; j < spawnedItems.Count; j++)
            {
                GameObject other = spawnedItems[j];
                if (other == null) continue;
                Vector3 op = other.transform.position;
                float dx = op.x - candidate.x;
                float dz = op.z - candidate.z;
                clearance = Mathf.Min(clearance, Mathf.Sqrt(dx * dx + dz * dz));
            }

            if (clearance >= minItemSpacing)
            {
                return candidate;
            }

            if (clearance > bestClearance)
            {
                bestClearance = clearance;
                bestPos = candidate;
            }
        }

        return bestPos;
    }

    public bool SpawnPurchasedItem(GameObject itemPrefab, string partID, int quantity = 1)
    {
        if (!CanReceiveItem())
        {
            Debug.LogWarning($"[Shop Delivery] Cannot spawn item: delivery tray is full ({spawnedItems.Count}/{MaxTrayItems}).");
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

        Vector3 spawnPos = GetNextTraySpawnPosition();
        Quaternion spawnRot = deliverySpawnPoint.rotation;

        GameObject spawned = Instantiate(itemPrefab, spawnPos, spawnRot);
        spawned.SetActive(true);
        spawned.transform.SetParent(deliverySpawnPoint, true);

        foreach (Rigidbody rb in spawned.GetComponentsInChildren<Rigidbody>(true))
        {
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        ItemPickupController pickupCtrl = spawned.GetComponent<ItemPickupController>();
        if (pickupCtrl == null)
        {
            pickupCtrl = spawned.AddComponent<ItemPickupController>();
        }

        PhysicalReplacementPart repPart = spawned.GetComponent<PhysicalReplacementPart>();
        if (repPart == null)
        {
            repPart = spawned.AddComponent<PhysicalReplacementPart>();
        }
        repPart.partID = partID;
        repPart.SetStackQuantity(quantity);

        pickupCtrl.isCustomerItem = false;
        pickupCtrl.UpdateBaseTablePosition(spawnPos, spawnRot);

        Collider[] colliders = spawned.GetComponentsInChildren<Collider>(true);
        foreach (Collider col in colliders)
        {
            if (col != null) col.enabled = true;
        }

        spawnedItems.Add(spawned);
        UpdateBayOccupiedState();
        OnTrayChanged?.Invoke();

        Debug.Log($"[Shop Delivery] Spawned '{spawned.name}' (x{quantity}) at {spawnPos} ({spawnedItems.Count}/{MaxTrayItems} on tray).");
        return true;
    }

    public void ClearBay()
    {
        spawnedItems.Clear();
        UpdateBayOccupiedState();
        OnTrayChanged?.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        Transform anchor = deliverySpawnPoint != null ? deliverySpawnPoint : transform;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(anchor.position, trayScatterRadius);
    }
}
