using UnityEngine;
using UnityEngine.SceneManagement;

public class ComputerTriggerZone : MonoBehaviour
{
    public WorkshopViewManager viewManager;
    public string disabledInScene = "Proto_v4";

    private bool IsDisabledInCurrentScene()
    {
        return !string.IsNullOrEmpty(disabledInScene) &&
               SceneManager.GetActiveScene().name == disabledInScene;
    }

    void Start()
    {
        if (viewManager == null) 
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
        if (IsDisabledInCurrentScene() && viewManager != null)
        {
            viewManager.SetPlayerInComputerZone(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsDisabledInCurrentScene()) return;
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