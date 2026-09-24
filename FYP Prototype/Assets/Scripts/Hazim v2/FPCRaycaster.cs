using UnityEngine;

public class FPCRaycaster : MonoBehaviour
{
    [Header("Raycast Settings")]
    public float interactionDistance = 3f;
    public string workbenchTag = "Workbench";

    [Header("References")]
    public WorkshopViewManager viewManager;
    private Camera cam;

    void Start()
    {
        cam = GetComponent<Camera>();
    }

    void Update()
    {
        if (viewManager != null && viewManager.IsInWorkshopMode)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool isLookingAtTable = false;
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.CompareTag(workbenchTag))
            {
                isLookingAtTable = true;
                Debug.DrawRay(ray.origin, ray.direction * hit.distance, Color.green);
                break;
            }
        }

        if (!isLookingAtTable)
        {
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.red);
        }

        if (viewManager != null)
        {
            viewManager.SetLookingAtWorkbench(isLookingAtTable);
        }
    }
}