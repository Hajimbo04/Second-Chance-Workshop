using UnityEngine;

public class FPCRaycaster : MonoBehaviour
{
    [Header("Raycast Settings")]
    public float interactionDistance = 3f;
    
    public string workbenchTag = "Workbench";

    private Camera cam;

    void Start()
    {
        cam = GetComponent<Camera>();
    }

    void Update()
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, interactionDistance))
        {
            Debug.DrawRay(ray.origin, ray.direction * hit.distance, Color.green);
            if (hit.collider.CompareTag(workbenchTag))
            {
                Debug.Log("Looking at Workbench.");
            }
        }
        else
        {
            Debug.DrawRay(ray.origin, ray.direction * interactionDistance, Color.red);
        }
    }
}