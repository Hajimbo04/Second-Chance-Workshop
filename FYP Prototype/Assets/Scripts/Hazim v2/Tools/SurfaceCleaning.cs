using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class SurfaceCleaning : MonoBehaviour
{
    [Header("References")]
    public ToolManager toolManager;
    public ItemStateManager stateManager;
    public DisassemblyController disassemblyController;
    public SaveManager saveManager;
    private Renderer itemRenderer;
    private DirtyObject dirtyObject;

    [Header("Materials")]
    public Material matDirty;
    public Material matClean;

    [Header("Cleaning Settings")]
    [Tooltip("How much scrubbing distance is required to clean the object. Higher = faster cleaning.")]
    public float scrubSensitivity = 0.5f;

    [Header("State Tracking")]
    [Range(0f, 1f)]
    public float cleanProgress = 0f;
    public bool isClean = false;
    public event Action<float> OnScrubVelocityChanged;
    private Vector2 lastMousePos;
    private int lastLoggedProgress = -1;
    private float lastVisualProgress = -1f;

    void Start()
    {
        itemRenderer = GetComponent<Renderer>();
        dirtyObject = GetComponent<DirtyObject>();
        if (dirtyObject != null)
        {
            dirtyObject.Initialize();
            ItemDataHandler data = GetComponent<ItemDataHandler>();
            if (dirtyObject.IsReady && (data == null || data.loadedData == null) && !isClean && cleanProgress == 0f)
                cleanProgress = 1f - dirtyObject.DirtAmount;
        }
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if ((dirtyObject == null || !dirtyObject.IsReady) && matDirty != null && itemRenderer != null)
        {
            itemRenderer.material = matDirty;
        }
        UpdateSurfaceMaterialVisuals();
        lastLoggedProgress = Mathf.FloorToInt(cleanProgress * 100f);
    }

    void Update()
    {
        if (cleanProgress != lastVisualProgress)
        {
            UpdateSurfaceMaterialVisuals();
        }
        if (stateManager != null && stateManager.currentState == ItemState.SurfacePrep && cleanProgress >= 1f)
        {
            CompleteCleaning();
            return;
        }
        if (isClean || toolManager == null || toolManager.activeToolID != 1)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (Input.GetMouseButtonDown(0))
        {
            lastMousePos = Input.mousePosition;
        }
        else if (Input.GetMouseButton(0))
        {
            Vector2 currentMousePos = Input.mousePosition;
            float dragDistance = Vector2.Distance(currentMousePos, lastMousePos);
            if (dragDistance > 0.1f)
            {
                Ray ray = Camera.main.ScreenPointToRay(currentMousePos);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    if (hit.collider.gameObject == this.gameObject || hit.collider.transform.IsChildOf(this.transform))
                    {
                        PerformScrubbing(dragDistance);
                    }
                }
            }
            else
            {
                OnScrubVelocityChanged?.Invoke(0f);
            }
            lastMousePos = currentMousePos;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            OnScrubVelocityChanged?.Invoke(0f);
        }
    }

    private void PerformScrubbing(float dragAmount)
    {
        float velocity = dragAmount / Mathf.Max(Time.deltaTime, 0.0001f);
        OnScrubVelocityChanged?.Invoke(velocity);
        cleanProgress += dragAmount * scrubSensitivity * Time.deltaTime;
        cleanProgress = Mathf.Clamp01(cleanProgress);
        UpdateSurfaceMaterialVisuals();
        int currentProgressInt = Mathf.FloorToInt(cleanProgress * 100f);
        if (currentProgressInt > lastLoggedProgress && currentProgressInt < 100)
        {
            Debug.Log($"Scrubbing Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }
        if (cleanProgress >= 1f)
        {
            CompleteCleaning();
        }
    }

    private void CompleteCleaning()
    {
        cleanProgress = 1f;
        isClean = true;
        UpdateSurfaceMaterialVisuals();
        OnScrubVelocityChanged?.Invoke(0f);
        if (lastLoggedProgress < 100)
        {
            Debug.Log("Scrubbing Progress: 100%");
            lastLoggedProgress = 100;
        }
        Debug.Log("Surface Cleaning Complete!");
        if (toolManager != null && toolManager.activeToolID == 1)
        {
            toolManager.UnequipTool();
        }
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (stateManager != null && (stateManager.currentState == ItemState.SurfacePrep || stateManager.currentState == ItemState.Reassembly))
        {
            bool isSprayPaintUnlocked = (saveManager != null) && saveManager.IsToolUnlocked(2);
            if (isSprayPaintUnlocked)
            {
                stateManager.ChangeState(ItemState.Finishing);
                Debug.Log("State updated to Finishing. Press '2' to equip Spray Paint!");
            }
            else
            {
                bool areAllBoltsTightened = (disassemblyController != null) &&
                                            !disassemblyController.isReassemblingBolts &&
                                            (disassemblyController.remainingParts >= disassemblyController.totalBolts);

                if (areAllBoltsTightened)
                {
                    stateManager.ChangeState(ItemState.Completed);
                    Debug.Log("Surface Cleaning Complete and all bolts are tightened! Item restoration is 100% Completed!");
                }
                else
                {
                    stateManager.ChangeState(ItemState.Reassembly);
                    if (disassemblyController != null && !disassemblyController.isReassemblingBolts)
                    {
                        disassemblyController.BeginBoltReassembly();
                    }
                    Debug.Log("State updated to Reassembly (Level 1 Mode). Click all bolts 3 times to screw them back in!");
                }
            }
        }
    }

    private void UpdateSurfaceMaterialVisuals()
    {
        if (dirtyObject != null && dirtyObject.IsReady)
        {
            dirtyObject.SetDirtAmount(isClean ? 0f : 1f - cleanProgress);
        }
        else if (itemRenderer != null && matDirty != null && matClean != null)
        {
            itemRenderer.material.Lerp(matDirty, matClean, cleanProgress);
        }
        lastVisualProgress = cleanProgress;
    }
}