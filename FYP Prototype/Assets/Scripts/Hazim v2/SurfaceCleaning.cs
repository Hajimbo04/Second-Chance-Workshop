using UnityEngine;
using System;

public class SurfaceCleaning : MonoBehaviour
{
    [Header("References")]
    public ToolManager toolManager;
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
        if (toolManager == null) 
        {
            toolManager = FindFirstObjectByType<ToolManager>();
        }

        if (matDirty != null && itemRenderer != null)
        {
            itemRenderer.material = matDirty;
        }
    }

    void Update()
    {
        if (cleanProgress != lastVisualProgress)
        {
            if (itemRenderer != null && matDirty != null && matClean != null)
            {
                 itemRenderer.material.Lerp(matDirty, matClean, cleanProgress);
            }
            lastVisualProgress = cleanProgress;
        }

        if (isClean || toolManager == null || toolManager.activeToolID != 1)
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
                    if (hit.collider.gameObject == this.gameObject)
                    {
                        PerformScrubbing(dragDistance);
                    }
                }
            }
            lastMousePos = currentMousePos;
        }
    }

    private void PerformScrubbing(float dragAmount)
    {
        cleanProgress += dragAmount * scrubSensitivity * Time.deltaTime;
        cleanProgress = Mathf.Clamp01(cleanProgress);
        int currentProgressInt = Mathf.FloorToInt(cleanProgress * 100f);
        if (currentProgressInt > lastLoggedProgress)
        {
            Debug.Log($"Scrubbing Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }

        if (cleanProgress >= 1f && !isClean)
        {
            isClean = true;
            Debug.Log("Surface Cleaning Complete!");
            ItemStateManager stateManager = FindFirstObjectByType<ItemStateManager>();
            if (stateManager != null)
            {
                stateManager.ChangeState(ItemState.Finishing);
                Debug.Log("State updated to Finishing. Can now equip Spray Paint!");
            }
            if (toolManager != null)
            {
                toolManager.UnequipTool();
            }
        }
    }
}