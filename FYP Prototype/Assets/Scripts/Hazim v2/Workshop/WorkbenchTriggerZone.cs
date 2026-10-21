using UnityEngine;

public class WorkbenchTriggerZone : MonoBehaviour
{
    public WorkshopViewManager viewManager;

    void Start()
    {
        if (viewManager == null) 
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<FirstPersonController>() != null && viewManager != null)
        {
            viewManager.SetPlayerInZone(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponent<FirstPersonController>() != null && viewManager != null)
        {
            viewManager.SetPlayerInZone(false);
        }
    }
}