using UnityEngine;
using UnityEngine.UI;

public class ComputerOSController : MonoBehaviour
{
    [Header("System References")]
    public JobQueueUIController jobUI;
    public ShopUIController shopUI;

    [Header("OS Navigation Buttons")]
    public Button jobBoardTabButton;
    public Button shopTabButton;
    public Button closeAppsButton;

    void Start()
    {
        if (jobUI == null) jobUI = FindFirstObjectByType<JobQueueUIController>();
        if (shopUI == null) shopUI = FindFirstObjectByType<ShopUIController>();
        if (jobBoardTabButton != null) jobBoardTabButton.onClick.AddListener(OpenJobBoard);
        if (shopTabButton != null) shopTabButton.onClick.AddListener(OpenShop);
        if (closeAppsButton != null) closeAppsButton.onClick.AddListener(CloseAllApps);
        CloseAllApps();
    }

    public void OpenJobBoard()
    {
        if (shopUI != null) shopUI.ClosePanel();
        if (jobUI != null) jobUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Job Board Application.");
    }

    public void OpenShop()
    {
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Parts Store Application.");
    }

    public void CloseAllApps()
    {
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
    }
}