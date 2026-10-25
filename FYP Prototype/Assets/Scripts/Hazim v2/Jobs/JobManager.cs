using UnityEngine;
using System.Collections.Generic;
using System.Reflection;

public class JobManager : MonoBehaviour
{
    [Header("PCG Job Data (From Algorithm Team)")]
    [Tooltip("Drag your different ItemData ScriptableObjects here.")]
    public List<ItemData> jobDatabase;
    private List<ItemData> currentJobs = new List<ItemData>();

    [Header("Spawning Setup (Phase 11.3)")]
    [Tooltip("Drag your TestItem_Cube PREFAB here, not the one in the scene.")]
    public GameObject itemPrefab;
    
    [Tooltip("The drop zone configured as the Customer Inbox Tray.")]
    public WorkshopDropZone customerInboxZone;

    [Header("Scene References for Spawned Item")]
    [Tooltip("Drag the InspectionPoint (child of your Workbench Camera) here.")]
    public Transform sceneInspectionPoint;
    [Tooltip("Drag your Workbench Table (with the BoxCollider) here.")]
    public Collider workbenchTableCollider;

    [HideInInspector]
    public GameObject currentActiveItem;

    [Header("System References")]
    public WorkshopViewManager viewManager;

    [Header("Abort Job Penalty (A17)")]
    public int abortCashPenalty = 50;
    public int abortEcoPenalty = 20;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        GenerateNewJobs();
    }

    public void GenerateNewJobs()
    {
        currentJobs.Clear();
        
        if (jobDatabase == null || jobDatabase.Count == 0)
        {
            Debug.LogWarning("[Job Manager] Job Database is empty! Cannot generate jobs.");
            return;
        }

        // F21: Create a temporary copy of the database to shuffle
        // Ignore empty (None) entries so they never take up a board slot
        List<ItemData> shuffledJobs = jobDatabase.FindAll(j => j != null);
        
        // F21: Fisher-Yates Shuffle Algorithm
        for (int i = shuffledJobs.Count - 1; i > 0; i--)
        {
            int randomIndex = UnityEngine.Random.Range(0, i + 1);
            ItemData temp = shuffledJobs[i];
            shuffledJobs[i] = shuffledJobs[randomIndex];
            shuffledJobs[randomIndex] = temp;
        }

        // Pick up to 3 jobs (or fewer if the database has less than 3 total)
        int jobsToPick = Mathf.Min(3, shuffledJobs.Count);
        for (int i = 0; i < jobsToPick; i++)
        {
            currentJobs.Add(shuffledJobs[i]);
        }
        
        Debug.Log($"[Job Manager] Generated {currentJobs.Count} randomized jobs for the Job Board.");
    }

    // Tops the board back up to 3 jobs from the database (used after loading a save that stored fewer).
    public void FillJobSlots(int target = 3)
    {
        if (jobDatabase == null) return;
        List<ItemData> candidates = jobDatabase.FindAll(j => j != null && !currentJobs.Contains(j));
        while (currentJobs.Count < target && candidates.Count > 0)
        {
            int r = UnityEngine.Random.Range(0, candidates.Count);
            currentJobs.Add(candidates[r]);
            candidates.RemoveAt(r);
        }
    }

    public List<ItemData> GetCurrentJobs()
    {
        return currentJobs;
    }

    // A14: Swap the accepted job for a newly generated one that isn't already on the board.
    private void ReplaceJobAt(int index)
    {
        ItemData accepted = currentJobs[index];
        List<ItemData> candidates = jobDatabase.FindAll(j => j != null && !currentJobs.Contains(j));
        if (candidates.Count == 0) candidates = jobDatabase.FindAll(j => j != null && j != accepted);
        if (candidates.Count == 0)
        {
            currentJobs.RemoveAt(index); // nothing else to offer
            return;
        }
        currentJobs[index] = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        Debug.Log($"[Job Manager] Board refreshed: slot {index} is now {currentJobs[index].itemName}.");
    }

    // A17: Scrap the customer's item to clear the table (anti-softlock), at a penalty.
    public bool HasAbortableJob()
    {
        return currentActiveItem != null;
    }

    public void AbortJob()
    {
        if (currentActiveItem == null)
        {
            Debug.Log("[Job Manager] No active job to abort.");
            return;
        }

        // Clean up detached disassembly parts (screws on tray, detached back panel)
        DisassemblyController disasm = currentActiveItem.GetComponent<DisassemblyController>();
        if (disasm != null)
        {
            disasm.SweepDetachedParts();
        }

        ItemPickupController pickup = currentActiveItem.GetComponent<ItemPickupController>();
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (zone.IsOccupied && pickup != null && zone.currentItem == pickup) zone.ClearOccupancy();
        }
        Destroy(currentActiveItem);
        currentActiveItem = null;

        SaveManager save = FindFirstObjectByType<SaveManager>();
        if (save != null)
        {
            save.currentData.playerCash = Mathf.Max(0, save.currentData.playerCash - abortCashPenalty);
            if (save.summaryController != null)
            {
                save.summaryController.totalEcoPoints = Mathf.Max(0, save.summaryController.totalEcoPoints - abortEcoPenalty);
            }
            save.currentData.totalEcoPoints = Mathf.Max(0, save.currentData.totalEcoPoints - abortEcoPenalty);
            save.UpdateAccreditationHUD();
            save.SaveGame();
        }
        if (viewManager != null) viewManager.RefreshCursorState();
        Debug.Log($"[Job Manager] Job aborted. Penalty: -${abortCashPenalty}, -{abortEcoPenalty} Eco-Points.");
    }

    public void AcceptJob(int index)
    {
        if (index < 0 || index >= currentJobs.Count || currentJobs[index] == null) return;
        if (customerInboxZone != null && customerInboxZone.IsOccupied)
        {
            Debug.LogWarning("[Job Manager] Inbox is full! Move the current item off the tray first.");
            return;
        }
        Transform spawnPoint = customerInboxZone != null ? customerInboxZone.dropPoint : this.transform;
        GameObject prefabToSpawn = currentJobs[index].itemPrefab != null ? currentJobs[index].itemPrefab : itemPrefab;
        if (prefabToSpawn == null)
        {
            Debug.LogWarning("[Job Manager] No prefab on ItemData or JobManager default itemPrefab!");
            return;
        }
        currentActiveItem = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);
        currentActiveItem.transform.SetParent(spawnPoint);
        ItemDataHandler dataHandler = currentActiveItem.GetComponent<ItemDataHandler>();
        if (dataHandler != null) 
        {
            dataHandler.loadedData = currentJobs[index];
            dataHandler.ApplyDataToItem();
        } 
        ReplaceableComponent[] components = currentActiveItem.GetComponentsInChildren<ReplaceableComponent>(true);
        foreach (ReplaceableComponent comp in components)
        {
            comp.InitializeState(ReplaceableComponent.ComponentState.Damaged);
        }

        ItemPickupController pickupCtrl = currentActiveItem.GetComponent<ItemPickupController>();
        if (pickupCtrl != null)
        {
            pickupCtrl.isCustomerItem = true; 
            pickupCtrl.UpdateBaseTablePosition(spawnPoint.position, spawnPoint.rotation);
            pickupCtrl.viewManager = viewManager;
            pickupCtrl.inspectionPoint = sceneInspectionPoint;
            pickupCtrl.tableCollider = workbenchTableCollider;

            if (customerInboxZone != null)
            {
                customerInboxZone.SetOccupied(pickupCtrl);
            }
        }
        Debug.Log($"[Job Manager] Job Accepted: {currentJobs[index].itemName}. Spawned on Customer Inbox Tray!");
        ReplaceJobAt(index);
    }
}
