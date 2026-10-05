using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class SurfaceCleaning : MonoBehaviour
{
    [Header("References")]
    public ToolManager toolManager;
    public ItemStateManager stateManager;
    private Renderer itemRenderer;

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
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();

        if (matDirty != null && itemRenderer != null)
        {
            itemRenderer.material = matDirty;
        }

        // Sync initial visual state if ItemDataHandler already set cleanProgress before Start()
        UpdateSurfaceMaterialVisuals();
        lastLoggedProgress = Mathf.FloorToInt(cleanProgress * 100f);
    }

    void Update()
    {
        if (cleanProgress != lastVisualProgress)
        {
            UpdateSurfaceMaterialVisuals();
        }

        // Edge-case safeguard (Bug #7): If an ItemData ScriptableObject had startingDirtLevel == 0 (already 100% clean)
        // when the item enters SurfacePrep, complete cleaning immediately and log 100%!
        if (stateManager != null && stateManager.currentState == ItemState.SurfacePrep && cleanProgress >= 1f)
        {
            CompleteCleaning();
            return;
        }

        if (isClean || toolManager == null || toolManager.activeToolID != 1)
            return;

        // Ignore scrubbing if clicking over a UI panel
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
                    // Allow hitting the item root or any child collider on the item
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
        // Broadcast scrub velocity for Yong Seng's procedural audio hook
        float velocity = dragAmount / Mathf.Max(Time.deltaTime, 0.0001f);
        OnScrubVelocityChanged?.Invoke(velocity);

        cleanProgress += dragAmount * scrubSensitivity * Time.deltaTime;
        cleanProgress = Mathf.Clamp01(cleanProgress);

        int currentProgressInt = Mathf.FloorToInt(cleanProgress * 100f);

        // Log intermediate progress percentages (up to 99%)
        if (currentProgressInt > lastLoggedProgress && currentProgressInt < 100)
        {
            Debug.Log($"Scrubbing Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }

        // PHASE 10.2 (Fixes Bug #7): Guarantee the explicit 100% log and material update when cleaning finishes!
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

        // Explicitly guarantee the 100% progress log before transitioning state (Fixes Bug #7)
        if (lastLoggedProgress < 100)
        {
            Debug.Log("Scrubbing Progress: 100%");
            lastLoggedProgress = 100;
        }

        Debug.Log("Surface Cleaning Complete!");

        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();

        if (stateManager != null && stateManager.currentState == ItemState.SurfacePrep)
        {
            stateManager.ChangeState(ItemState.Finishing);
            Debug.Log("State updated to Finishing. Can now equip Spray Paint!");
        }

        if (toolManager != null && toolManager.activeToolID == 1)
        {
            toolManager.UnequipTool();
        }
    }

    private void UpdateSurfaceMaterialVisuals()
    {
        if (itemRenderer != null && matDirty != null && matClean != null)
        {
            itemRenderer.material.Lerp(matDirty, matClean, cleanProgress);
        }
        lastVisualProgress = cleanProgress;
    }
}