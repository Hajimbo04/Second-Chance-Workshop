using UnityEngine;

public class ComputerTriggerZone : MonoBehaviour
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
            viewManager.SetPlayerInComputerZone(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponent<FirstPersonController>() != null && viewManager != null)
        {
            viewManager.SetPlayerInComputerZone(false);
        }
    }
}