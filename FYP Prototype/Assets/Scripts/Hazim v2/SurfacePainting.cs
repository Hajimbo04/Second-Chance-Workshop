using UnityEngine;
using System;

public class SurfacePainting : MonoBehaviour
{
    [Header("Component References")]
    public ToolManager toolManager;
    private Renderer itemRenderer;

    [Header("Materials")]
    public Material matPrimed;
    public Material matGlossy;

    [Header("Painting Settings")]
    [Tooltip("How fast the object gets painted while holding left click. 1 = 1 second to fully paint.")]
    public float paintSpeed = 0.5f;

    [Header("State Tracking")]
    [Range(0f, 1f)]
    public float paintProgress = 0f;
    public bool isPainted = false;

    private int lastLoggedProgress = -1;
    private float lastVisualProgress = -1f;
    private bool isCurrentlySpraying = false;
    public static event Action OnSprayStart;
    public static event Action OnSprayStop;

    void Start()
    {
        itemRenderer = GetComponent<Renderer>();
        if (toolManager == null) 
        {
            toolManager = FindFirstObjectByType<ToolManager>();
        }
        if (matPrimed != null && itemRenderer != null)
        {
            itemRenderer.material = matPrimed;
        }
    }

    void Update()
    {
        if (paintProgress != lastVisualProgress)
        {
            if (itemRenderer != null && matPrimed != null && matGlossy != null)
            {
                 itemRenderer.material.Lerp(matPrimed, matGlossy, paintProgress);
            }
            lastVisualProgress = paintProgress;
        }

        if (isPainted || toolManager == null || toolManager.activeToolID != 2)
        {
            if (isCurrentlySpraying) StopSpraying();
            return;
        }

        if (Input.GetMouseButton(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.gameObject == this.gameObject)
                {
                    PerformPainting();
                }
                else
                {
                    if (isCurrentlySpraying) StopSpraying();
                }
            }
            else
            {
                if (isCurrentlySpraying) StopSpraying();
            }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (isCurrentlySpraying) StopSpraying();
        }
    }

    private void PerformPainting()
    {
        if (!isCurrentlySpraying)
        {
            isCurrentlySpraying = true;
            OnSprayStart?.Invoke();
            Debug.Log("Audio Hook: OnSprayStart Fired!");
        }
        paintProgress += paintSpeed * Time.deltaTime;
        paintProgress = Mathf.Clamp01(paintProgress);
        int currentProgressInt = Mathf.FloorToInt(paintProgress * 100f);
        if (currentProgressInt > lastLoggedProgress)
        {
            Debug.Log($"Painting Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }

        if (paintProgress >= 1f && !isPainted)
        {
            isPainted = true;
            StopSpraying();
            Debug.Log("Surface Painting Complete! Item Fully Restored!");
            ItemStateManager stateManager = FindFirstObjectByType<ItemStateManager>();
            if (stateManager != null)
            {
                stateManager.ChangeState(ItemState.Inspection);
                Debug.Log("State updated to Inspection. Item is ready to be reviewed!");
            }
            if (toolManager != null)
            {
                toolManager.UnequipTool();
            }
        }
    }

    private void StopSpraying()
    {
        isCurrentlySpraying = false;
        OnSprayStop?.Invoke();
        Debug.Log("Audio Hook: OnSprayStop Fired!");
    }
}