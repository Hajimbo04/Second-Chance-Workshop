using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class SurfacePainting : MonoBehaviour
{
    [Header("Component References")]
    public ToolManager toolManager;
    public ItemStateManager stateManager;
    public DisassemblyController disassemblyController;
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
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();

        // Only overwrite the material at Start if matPrimed is explicitly assigned AND we don't have a SurfaceCleaning script managing dirty->clean first
        if (matPrimed != null && itemRenderer != null && GetComponent<SurfaceCleaning>() == null)
        {
            itemRenderer.material = matPrimed;
        }
    }

    void Update()
    {
        // Only interpolate paint materials once painting has begun (or during the Finishing phase) so we don't overwrite the dirty/clean material early
        if (paintProgress > 0f && paintProgress != lastVisualProgress)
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

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            if (isCurrentlySpraying) StopSpraying();
            return;
        }

        if (Input.GetMouseButton(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.gameObject == this.gameObject || hit.collider.transform.IsChildOf(this.transform))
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

        if (currentProgressInt > lastLoggedProgress && currentProgressInt < 100)
        {
            Debug.Log($"Painting Progress: {currentProgressInt}%");
            lastLoggedProgress = currentProgressInt;
        }

        if (paintProgress >= 1f && !isPainted)
        {
            paintProgress = 1f;
            isPainted = true;
            if (itemRenderer != null && matPrimed != null && matGlossy != null)
            {
                itemRenderer.material.Lerp(matPrimed, matGlossy, 1f);
            }
            lastVisualProgress = 1f;

            if (lastLoggedProgress < 100)
            {
                Debug.Log("Painting Progress: 100%");
                lastLoggedProgress = 100;
            }

            StopSpraying();
            Debug.Log("Surface Painting Complete!");

            if (toolManager != null && toolManager.activeToolID == 2)
            {
                toolManager.UnequipTool();
            }

            if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
            if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();

            // PHASE 10.3: Check if the player already screwed the bolts back in right after installing the part!
            bool areAllBoltsTightened = (disassemblyController != null) &&
                                        !disassemblyController.isReassemblingBolts &&
                                        (disassemblyController.remainingParts >= disassemblyController.totalBolts);

            if (areAllBoltsTightened)
            {
                if (stateManager != null)
                {
                    stateManager.ChangeState(ItemState.Completed);
                }
                Debug.Log("Surface Painting Complete and all bolts are tightened! Item restoration is 100% Completed!");
            }
            else
            {
                if (stateManager != null)
                {
                    stateManager.ChangeState(ItemState.Reassembly);
                }

                if (disassemblyController != null && !disassemblyController.isReassemblingBolts)
                {
                    disassemblyController.BeginBoltReassembly();
                }

                Debug.Log("State updated to Reassembly! Click each bolt 3 times to screw the item back together.");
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