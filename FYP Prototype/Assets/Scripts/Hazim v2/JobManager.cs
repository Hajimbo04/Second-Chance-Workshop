using UnityEngine;
using System.Collections.Generic;
using System.Reflection;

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

        // 1. Clean up the old item on the table (Note: Phase 11.3 will upgrade this to non-destructive tray spawning)
        if (currentActiveItem != null)
        {
            Destroy(currentActiveItem);
        }

        // 2. Spawn the new item
        currentActiveItem = Instantiate(itemPrefab, workbenchSpawnPoint.position, workbenchSpawnPoint.rotation);

        // 3. Inject the PCG Data into the new item safely BEFORE Start() runs!
        ItemData selectedJobData = currentJobs[index];
        ItemDataHandler dataHandler = currentActiveItem.GetComponent<ItemDataHandler>();
        if (dataHandler != null)
        {
            dataHandler.loadedData = selectedJobData;

            // Also support any alternate field name via reflection just in case
            FieldInfo dataField = dataHandler.GetType().GetField("itemData", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (dataField != null && dataField.FieldType == typeof(ItemData))
            {
                dataField.SetValue(dataHandler, selectedJobData);
            }

            dataHandler.ApplyDataToItem();
        }

        // 4. Re-wire Global Managers to look at the NEW item, and inject Scene references into the item!
        ItemPickupController pickupCtrl = currentActiveItem.GetComponent<ItemPickupController>();
        ItemStateManager stateMgr = currentActiveItem.GetComponent<ItemStateManager>();
        PartInstallationController installCtrl = currentActiveItem.GetComponent<PartInstallationController>();
        SurfaceCleaning cleaningCtrl = currentActiveItem.GetComponent<SurfaceCleaning>();
        SurfacePainting paintingCtrl = currentActiveItem.GetComponent<SurfacePainting>();

        if (pickupCtrl != null)
        {
            pickupCtrl.viewManager = viewManager;
            pickupCtrl.inspectionPoint = sceneInspectionPoint;
            pickupCtrl.tableCollider = workbenchTableCollider;
        }

        if (cleaningCtrl != null)
        {
            cleaningCtrl.toolManager = toolManager;
            cleaningCtrl.stateManager = stateMgr;
        }

        if (paintingCtrl != null)
        {
            paintingCtrl.toolManager = toolManager;
        }

        if (toolManager != null)
        {
            toolManager.UnequipTool(); // Safety reset in case a tool was active
            toolManager.itemController = pickupCtrl;
            toolManager.stateManager = stateMgr;
        }

        // PHASE 10.2 (Fixes Bug #6): Inject PartsBinUIController into PartInstallationController
        // AND reset the Parts Bin UI so no stale selection carries over!
        if (partsBinUI != null)
        {
            partsBinUI.stateManager = stateMgr;
            partsBinUI.CloseAndReset();
        }

        if (installCtrl != null)
        {
            installCtrl.pickupController = pickupCtrl;
            installCtrl.stateManager = stateMgr;
            installCtrl.partsBin = partsBinUI;
        }

        // Tell the view manager an item is safely on the table
        if (viewManager != null)
        {
            viewManager.isItemOnTable = true;
        }

        Debug.Log($"[Job Manager] Job Accepted: {selectedJobData.itemName}. New item spawned and wired!");
    }
}