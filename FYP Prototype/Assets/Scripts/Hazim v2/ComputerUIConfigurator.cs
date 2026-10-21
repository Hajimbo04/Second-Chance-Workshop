using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
[RequireComponent(typeof(GraphicRaycaster))]
public class ComputerUIConfigurator : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Links to the manager to automatically grab the Computer Camera.")]
    public WorkshopViewManager viewManager;
    
    private Canvas targetCanvas;

    void Start()
    {
        targetCanvas = GetComponent<Canvas>();
        
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }

        // In World Space, the Canvas NEEDS an Event Camera to know where the mouse is pointing!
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
    }
}