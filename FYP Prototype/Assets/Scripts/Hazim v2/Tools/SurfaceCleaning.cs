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
    private float localStartingProgress;
    private bool localSession;
    [Header("Completion Settings")]
    [Tooltip("Target Scrubbing Progress (0.35 = completes at 35% cleanProgress). Completion clears the remainder and sets progress to 100%.")]
    [Range(0.01f, 1f)] public float completionThreshold = 0.95f;
    [Tooltip("Minimum scrubbing progress required when an item already spawns cleaner than completionThreshold.")]
    [Range(0.01f, 0.5f)] public float minScrubDelta = 0.05f;
    private float initialCleanProgress = 0f;
    private bool hasInitializedBaseline = false;
    public float RequiredCleanProgress => Mathf.Max(
        Mathf.Clamp(completionThreshold, 0.01f, 1f),
        Mathf.Min(0.95f, initialCleanProgress + minScrubDelta)
    );
    public bool HasReachedCleaningThreshold => cleanProgress > initialCleanProgress + 0.001f && cleanProgress >= RequiredCleanProgress;

    public void SetInitialCleanProgress(float startingCleanProgress)
    {
        cleanProgress = Mathf.Clamp01(startingCleanProgress);
        initialCleanProgress = cleanProgress;
        hasInitializedBaseline = true;
        if (cleanProgress >= 0.999f)
        {
            isClean = true;
        }
    }

    public void RestoreSavedCleanState(float savedStartingDirt, float savedCleanProgress, bool savedIsClean)
    {
        initialCleanProgress = Mathf.Clamp01(1f - savedStartingDirt);
        cleanProgress = Mathf.Clamp01(savedCleanProgress);
        isClean = savedIsClean || cleanProgress >= 0.999f;
        hasInitializedBaseline = true;
        if (dirtyObject == null) dirtyObject = GetComponent<DirtyObject>();
        if (dirtyObject != null)
        {
            dirtyObject.Initialize();
            dirtyObject.SetDirtAmount(isClean ? 0f : 1f - cleanProgress);
        }
        UpdateSurfaceMaterialVisuals();
    }

    [Header("Acoustic Material")]
    [Tooltip("Physical material sent to FMOD as Material_ID (0=Metal, 1=Wood, 2=Glass).")]
    public SurfaceMaterial surfaceMaterial = SurfaceMaterial.Metal;
    public int MaterialID => (int)surfaceMaterial;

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

    public float CurrentScrubVelocity { get; private set; }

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
        if (!hasInitializedBaseline)
        {
            initialCleanProgress = Mathf.Clamp01(cleanProgress);
            hasInitializedBaseline = true;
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
        if (HasReachedCleaningThreshold && (!isClean || (stateManager != null && stateManager.currentState == ItemState.SurfacePrep)))
        {
            CompleteCleaning();
            return;
        }
        if (isClean || toolManager == null || toolManager.activeToolID != 1 || Camera.main == null)
            return;

        // Only process cleaning on the currently inspected item when multiple items sit on the workbench
        if (toolManager.itemController != null && toolManager.itemController.gameObject != gameObject)
            return;

        float cleanUpgradeMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetCleaningSpeedMultiplier() : 1f;
        if (dirtyObject != null && dirtyObject.IsReady)
        {
            dirtyObject.SetBrushSizeMultiplier(cleanUpgradeMult);
        }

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
                        if (dirtyObject != null && dirtyObject.IsReady)
                        {
                            if (!localSession)
                            {
                                localStartingProgress=cleanProgress;
                                localSession=dirtyObject.BeginLocalCleaning();
                            }
                            if (localSession)
                            {
                                int steps=Mathf.Clamp(Mathf.CeilToInt(dragDistance/20f),1,4);
                                bool wiped=false;
                                for (int step=1;step<=steps;step++)
                                {
                                    Vector2 sample=Vector2.Lerp(lastMousePos,currentMousePos,(float)step/steps);
                                    Ray brushRay=Camera.main.ScreenPointToRay(sample);
                                    if (Physics.Raycast(brushRay,out RaycastHit brushHit,Mathf.Infinity,~0,QueryTriggerInteraction.Ignore)
                                        && (brushHit.collider.gameObject==gameObject || brushHit.collider.transform.IsChildOf(transform)))
                                        wiped |= dirtyObject.Wipe(brushRay,dragDistance*scrubSensitivity*cleanUpgradeMult*0.15f/steps,deferUpload: true);
                                }
                                    if (wiped)
                                    {
                                        dirtyObject.FlushCleanUpload();
                                        float fraction=dirtyObject.LocalCleanFraction;
                                        cleanProgress=Mathf.Lerp(localStartingProgress,1f,fraction);
                                        lastVisualProgress=cleanProgress;
                                        float velocity = dragDistance/Mathf.Max(Time.deltaTime,0.0001f);
                                        CurrentScrubVelocity = velocity;
                                        OnScrubVelocityChanged?.Invoke(velocity);
                                        int percent=Mathf.FloorToInt(cleanProgress*100);
                                    if (percent!=lastLoggedProgress)
                                    {
                                        lastLoggedProgress=percent;
                                        Debug.Log($"Scrubbing Progress: {percent}%");
                                    }
                                    if (HasReachedCleaningThreshold) CompleteCleaning();
                                }
                            }
                            else
                            {
                                // Fallback if mesh is not readable for local vertex wiping
                                PerformScrubbing(dragDistance);
                            }
                        }
                        else PerformScrubbing(dragDistance);
                    }
                }
            }
            else
            {
                CurrentScrubVelocity = 0f;
                OnScrubVelocityChanged?.Invoke(0f);
            }
            lastMousePos = currentMousePos;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            CurrentScrubVelocity = 0f;
            OnScrubVelocityChanged?.Invoke(0f);
        }
    }

    private void PerformScrubbing(float dragAmount)
    {
        float velocity = dragAmount / Mathf.Max(Time.deltaTime, 0.0001f);
        CurrentScrubVelocity = velocity;
        OnScrubVelocityChanged?.Invoke(velocity);
        float cleanUpgradeMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetCleaningSpeedMultiplier() : 1f;
        cleanProgress += dragAmount * scrubSensitivity * cleanUpgradeMult * Time.deltaTime;
        cleanProgress = Mathf.Clamp01(cleanProgress);
        UpdateSurfaceMaterialVisuals();
        int currentProgressInt = Mathf.FloorToInt(cleanProgress * 100f);
        if (currentProgressInt > lastLoggedProgress && currentProgressInt < 100)
        {
            Debug.Log($"Scrubbing Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }
        if (HasReachedCleaningThreshold)
        {
            CompleteCleaning();
        }
    }

    private void CompleteCleaning()
    {
        cleanProgress = 1f;
        isClean = true;
        UpdateSurfaceMaterialVisuals();
        CurrentScrubVelocity = 0f;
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
        if (stateManager != null)
        {
            stateManager.EvaluateOverallItemState();
        }
    }

    private void UpdateSurfaceMaterialVisuals()
    {
        if (dirtyObject != null && dirtyObject.IsReady)
        {
            // Do not lower global noise coverage during local wiping.
            if (isClean || !dirtyObject.LocalCleaningStarted)
                dirtyObject.SetDirtAmount(isClean ? 0f : 1f-cleanProgress);
        }
        else if (itemRenderer != null && matDirty != null && matClean != null)
        {
            itemRenderer.material.Lerp(matDirty, matClean, cleanProgress);
        }
        lastVisualProgress = cleanProgress;
    }
}