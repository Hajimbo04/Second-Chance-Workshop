using UnityEngine;

public class FPCRaycaster : MonoBehaviour
{
    [Header("Raycast Settings")]
    public float interactionDistance = 3f;
    public string workbenchTag = "Workbench";

    [Header("References")]
    public WorkshopViewManager viewManager;
    private Camera cam;

    // Tracks the currently hovered 3D Salvage Button (Phase 11.1)
    private SalvageSpawnerButton currentHoveredButton;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
    }

    void Update()
    {
        if (viewManager != null && viewManager.IsInWorkshopMode)
        {
            ClearHoveredButton();
            return;
        }

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool isLookingAtTable = false;
        SalvageSpawnerButton hitSalvageButton = null;

        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        float closestButtonDist = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            // 1. Check if looking at the Workbench Table
            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtTable = true;
            }

            // 2. Phase 11.1: Check if looking at the physical 3D Salvage Spawner Button
            SalvageSpawnerButton btn = hit.collider.GetComponentInParent<SalvageSpawnerButton>();
            if (btn != null && hit.distance < closestButtonDist)
            {
                closestButtonDist = hit.distance;
                hitSalvageButton = btn;
            }
        }

        // Update Salvage Button hover state
        if (hitSalvageButton != currentHoveredButton)
        {
            ClearHoveredButton();
            currentHoveredButton = hitSalvageButton;
            if (currentHoveredButton != null)
            {
                currentHoveredButton.SetPlayerLooking(true);
            }
        }

        // If looking directly at the Salvage Button, prioritize its prompt over the Workbench prompt
        if (currentHoveredButton != null)
        {
            isLookingAtTable = false;
            Debug.DrawRay(ray.origin, ray.direction * closestButtonDist, Color.cyan);
        }
        else if (isLookingAtTable)
        {
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.green);
        }
        else
        {
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.red);
        }

        if (viewManager != null)
        {
            viewManager.SetLookingAtWorkbench(isLookingAtTable);
        }
    }

    private void ClearHoveredButton()
    {
        if (currentHoveredButton != null)
        {
            currentHoveredButton.SetPlayerLooking(false);
            currentHoveredButton = null;
        }
    }
}