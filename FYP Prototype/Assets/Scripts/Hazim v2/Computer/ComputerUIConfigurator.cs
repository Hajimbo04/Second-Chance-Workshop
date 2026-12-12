using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
[RequireComponent(typeof(GraphicRaycaster))]
public class ComputerUIConfigurator : MonoBehaviour
{
    public WorkshopViewManager viewManager;
    public ComputerOSController computerOS;
    
    private Canvas targetCanvas;
    private GraphicRaycaster[] raycasters;
    private bool wasInComputerMode = false;

    void Start()
    {
        targetCanvas = GetComponent<Canvas>();
        raycasters = GetComponentsInChildren<GraphicRaycaster>(true);

        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
        if (computerOS == null)
        {
            computerOS = GetComponentInChildren<ComputerOSController>(true);
            if (computerOS == null) computerOS = FindFirstObjectByType<ComputerOSController>();
        }

        if (targetCanvas.renderMode == RenderMode.WorldSpace)
        {
            if (viewManager != null && viewManager.computerCamera != null)
            {
                targetCanvas.worldCamera = viewManager.computerCamera;
                Debug.Log("[Computer UI] Automatically linked the ComputerCamera to the World Space Canvas!");
            }
            else
            {
                Debug.LogWarning("[Computer UI] Could not find the ComputerCamera on the ViewManager!");
            }
        }

        UpdateRaycasterState();
    }

    void Update()
    {
        UpdateRaycasterState();
    }

    private void UpdateRaycasterState()
    {
        if (raycasters == null || raycasters.Length == 0 || viewManager == null) return;

        // Unity's GraphicRaycaster still raycasts through an inactive World-Space Canvas worldCamera!
        // Only allow clicks on the Computer OS canvas while actively in Computer Mode.
        bool allowClicks = viewManager.IsInComputerMode && !viewManager.IsTransitioning;
        if (allowClicks && !wasInComputerMode && computerOS != null)
        {
            computerOS.OnEnteredComputerMode();
        }
        wasInComputerMode = allowClicks;

        for (int i = 0; i < raycasters.Length; i++)
        {
            if (raycasters[i] != null && raycasters[i].enabled != allowClicks)
            {
                raycasters[i].enabled = allowClicks;
            }
        }
    }
}