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

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        GenerateNewJobs();
    }

    public void GenerateNewJobs()
    {
        currentJobs.Clear();
        for (int i = 0; i < 3; i++)
        {
            if (i < jobDatabase.Count)
            {
                currentJobs.Add(jobDatabase[i]);
            }
        }
    }

    public List<ItemData> GetCurrentJobs()
    {
        return currentJobs;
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
        currentActiveItem = Instantiate(itemPrefab, spawnPoint.position, spawnPoint.rotation);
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
    }
}
