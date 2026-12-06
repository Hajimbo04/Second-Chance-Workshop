using UnityEngine;
using UnityEngine.UI;

public class ComputerOSController : MonoBehaviour
{
    [Header("System References")]
    public JobQueueUIController jobUI;
    public ShopUIController shopUI;
    public UpgradesUIController upgradesUI;
    public JobManager jobManager;

    [Header("OS Navigation Buttons")]
    public Button jobBoardTabButton;
    public Button shopTabButton;
    public Button upgradesTabButton;
    public Button closeAppsButton;
    public Button abortJobButton;
    public WorkshopViewManager viewManager;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (abortJobButton != null) abortJobButton.onClick.AddListener(AbortCurrentJob);
        if (jobUI == null) jobUI = FindFirstObjectByType<JobQueueUIController>();
        if (shopUI == null) shopUI = FindFirstObjectByType<ShopUIController>();
        if (upgradesUI == null) upgradesUI = FindFirstObjectByType<UpgradesUIController>();
        if (jobBoardTabButton != null) jobBoardTabButton.onClick.AddListener(OpenJobBoard);
        if (shopTabButton != null) shopTabButton.onClick.AddListener(OpenShop);
        if (upgradesTabButton != null) upgradesTabButton.onClick.AddListener(OpenUpgrades);
        if (closeAppsButton != null) closeAppsButton.onClick.AddListener(CloseAndExitComputer);
        CloseAllApps();
    }

    public void OpenJobBoard()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (jobUI != null) jobUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Job Board Application.");
    }

    public void OpenShop()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (shopUI != null) shopUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Parts Store Application.");
    }

    public void OpenUpgrades()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Workshop Upgrades Application.");
    }

    public void CloseAndExitComputer()
    {
        CloseAllApps();
        if (viewManager != null) viewManager.ExitComputerMode();
    }

    public void AbortCurrentJob()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobManager != null) jobManager.AbortJob();
    }

    public void CloseAllApps()
    {
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
    }
}