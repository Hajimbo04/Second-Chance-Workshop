using UnityEngine;
using System.Collections.Generic;
using System.Reflection; // Added to safely handle field names

public class JobManager : MonoBehaviour
{
    [Header("PCG Job Data (From Algorithm Team)")]
    [Tooltip("Drag your different ItemData ScriptableObjects here.")]
    public List<ItemData> jobDatabase; 
    private List<ItemData> currentJobs = new List<ItemData>();

    [Header("Spawning Setup")]
    [Tooltip("Drag your TestItem_Cube PREFAB here, not the one in the scene.")]
    public GameObject itemPrefab;
    [Tooltip("Create an empty GameObject on your table and drag it here to mark the spawn location.")]
    public Transform workbenchSpawnPoint;

    [Header("Scene References for Spawned Item")]
    [Tooltip("Drag the InspectionPoint (child of your Workbench Camera) here.")]
    public Transform sceneInspectionPoint;
    [Tooltip("Drag your Workbench Table (with the BoxCollider) here.")]
    public Collider workbenchTableCollider;
    
    [HideInInspector]
    public GameObject currentActiveItem;

    [Header("System References")]
    public ToolManager toolManager;
    public PartsBinUIController partsBinUI;
    public WorkshopViewManager viewManager;

    void Start()
    {
        // Auto-find references if empty
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
        if (partsBinUI == null) partsBinUI = FindFirstObjectByType<PartsBinUIController>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        GenerateNewJobs();
    }

    public void GenerateNewJobs()
    {
        currentJobs.Clear();
        // For the prototype, we just grab up to 3 jobs from the database
        for(int i = 0; i < 3; i++)
        {
            if(i < jobDatabase.Count)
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
        if (index < 0 || index >= currentJobs.Count) return;

        // 1. Clean up the old item on the table
        if (currentActiveItem != null)
        {
            Destroy(currentActiveItem);
        }

        // 2. Spawn the new item
        currentActiveItem = Instantiate(itemPrefab, workbenchSpawnPoint.position, workbenchSpawnPoint.rotation);

        // 3. Inject the PCG Data into the new item safely
        ItemDataHandler dataHandler = currentActiveItem.GetComponent<ItemDataHandler>();
        if(dataHandler != null) 
        {
            // Attempt standard assignment first if possible, otherwise use reflection fallback
            FieldInfo dataField = dataHandler.GetType().GetField("itemData", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            
        // 4. Re-wire Global Managers to look at the NEW item, and inject Scene references into the item!
        ItemPickupController pickupCtrl = currentActiveItem.GetComponent<ItemPickupController>();
        ItemStateManager stateMgr = currentActiveItem.GetComponent<ItemStateManager>();

        if (pickupCtrl != null)
        {
            pickupCtrl.inspectionPoint = sceneInspectionPoint;
            pickupCtrl.tableCollider = workbenchTableCollider;
        }

        if (toolManager != null) 
        {
            toolManager.UnequipTool(); // Safety reset in case a tool was active
            toolManager.itemController = pickupCtrl;
            toolManager.stateManager = stateMgr;
        }

        if (partsBinUI != null) 
        {
            partsBinUI.stateManager = stateMgr;
        }

        // Tell the view manager an item is safely on the table
        if (viewManager != null)
        {
            viewManager.isItemOnTable = true;
        }

        Debug.Log($"[Job Manager] Job Accepted: {currentJobs[index].itemName}. New item spawned!");
    }
}
}