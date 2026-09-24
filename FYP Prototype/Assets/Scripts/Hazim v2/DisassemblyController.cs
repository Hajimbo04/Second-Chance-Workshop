using UnityEngine;
using System.Collections.Generic;

public class DisassemblyController : MonoBehaviour
{
    [Header("References")]
    public ItemPickupController itemController;

    [Header("Disassembly Settings")]
    public string boltTag = "Bolt";
    public int clicksToRemove = 3;
    [Tooltip("How far the bolt moves out per click (along its local Y axis).")]
    public float movePerClick = 0.05f;

    [Header("State Tracking")]
    public int remainingParts = 0;
    
    // A dictionary to individually track how many times each specific bolt has been clicked
    private Dictionary<GameObject, int> boltClickCounts = new Dictionary<GameObject, int>();

    void Start()
    {
        if (itemController == null)
        {
            itemController = GetComponent<ItemPickupController>();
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
        
        if (boltClickCounts[bolt] >= clicksToRemove)
        {
            bolt.SetActive(false);
            remainingParts--;
            Debug.Log($"Bolt removed. Remaining parts: {remainingParts}");
        }
    }
}