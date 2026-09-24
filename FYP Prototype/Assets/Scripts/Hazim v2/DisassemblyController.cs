using UnityEngine;
using System.Collections.Generic;
using System;

public class DisassemblyController : MonoBehaviour
{
    [Header("References")]
    public ItemPickupController itemController;
    public ItemStateManager stateManager;

    [Header("Disassembly Settings")]
    public string boltTag = "Bolt";
    public int clicksToRemove = 3;
    [Tooltip("How far the bolt moves out per click (along its local Y axis).")]
    public float movePerClick = 0.05f;

    [Header("State Tracking")]
    public int remainingParts = 0;
    
    // --- Audio Events Broadcasters ---
    // Broadcasts when a bolt is clicked/turned
    public event Action OnBoltTurned;
    // Broadcasts when a bolt completely pops out
    public event Action OnBoltRemoved;

    private Dictionary<GameObject, int> boltClickCounts = new Dictionary<GameObject, int>();

    void Start()
    {
        if (itemController == null)
        {
            itemController = GetComponent<ItemPickupController>();
        }
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }
        CountInitialBolts();
    }

    private void CountInitialBolts()
    {
        foreach (Transform child in GetComponentsInChildren<Transform>())
        {
            if (child.CompareTag(boltTag))
            {
                remainingParts++;
            }
        }
        if (remainingParts > 0)
        {
            Debug.Log($"Initialization: Found {remainingParts} bolts attached to the item.");
        }
    }

    void Update()
    {
        if (itemController == null || !itemController.isPickedUp)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            HandleClickRaycast();
        }
    }

    private void HandleClickRaycast()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.CompareTag(boltTag))
            {
                ProcessBoltClick(hit.collider.gameObject);
            }
        }
    }

    private void ProcessBoltClick(GameObject bolt)
    {
        if (!boltClickCounts.ContainsKey(bolt))
        {
            boltClickCounts[bolt] = 0;
        }
        boltClickCounts[bolt]++;
        bolt.transform.Translate(Vector3.up * movePerClick, Space.Self);
        
        // BROADCAST AUDIO EVENT: Bolt Turned
        OnBoltTurned?.Invoke();
        
        if (boltClickCounts[bolt] >= clicksToRemove)
        {
            bolt.SetActive(false);
            remainingParts--;
            Debug.Log($"Bolt removed. Remaining parts: {remainingParts}");
            
            // BROADCAST AUDIO EVENT: Bolt Removed
            OnBoltRemoved?.Invoke();
            
            if (remainingParts <= 0 && stateManager != null)
            {
                stateManager.ChangeState(ItemState.InternalRepair);
                Debug.Log("All bolts removed! Phase updated to InternalRepair.");
            }
        }
    }
}