using UnityEngine;
using UnityEngine.UI;

public class ComputerOSController : MonoBehaviour
{
    [Header("System References")]
    public JobQueueUIController jobUI;
    public ShopUIController shopUI;
    public UpgradesUIController upgradesUI;
    public EcoMilestonesUIController ecoMilestonesUI;
    public WorkshopCustomizationUIController customizationUI;
    public EcoLedgerManager ecoLedgerManager;
    public JobManager jobManager;

    [Header("OS Navigation Buttons")]
    public Button jobBoardTabButton;
    public Button shopTabButton;
    public Button upgradesTabButton;
    public Button ecoMilestonesTabButton;
    public Button customizationTabButton;
    [Tooltip("Optional notification dot/icon on the Eco Milestones tab button when a reward is ready to claim.")]
    public GameObject ecoMilestonesReadyBadge;
    public Button closeAppsButton;
    public Button abortJobButton;
    public WorkshopViewManager viewManager;

    void OnEnable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated += RefreshEcoReadyBadge;
        EcoLedgerManager.OnEcoMilestonesChanged += RefreshEcoReadyBadge;
    }

    void OnDisable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated -= RefreshEcoReadyBadge;
        EcoLedgerManager.OnEcoMilestonesChanged -= RefreshEcoReadyBadge;
    }

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (abortJobButton != null) abortJobButton.onClick.AddListener(AbortCurrentJob);
        if (jobUI == null) jobUI = FindFirstObjectByType<JobQueueUIController>();
        if (shopUI == null) shopUI = FindFirstObjectByType<ShopUIController>();
        if (upgradesUI == null) upgradesUI = FindFirstObjectByType<UpgradesUIController>();
        if (ecoMilestonesUI == null) ecoMilestonesUI = FindFirstObjectByType<EcoMilestonesUIController>();
        if (customizationUI == null) customizationUI = FindFirstObjectByType<WorkshopCustomizationUIController>();
        if (jobBoardTabButton != null) jobBoardTabButton.onClick.AddListener(OpenJobBoard);
        if (shopTabButton != null) shopTabButton.onClick.AddListener(OpenShop);
        if (upgradesTabButton != null) upgradesTabButton.onClick.AddListener(OpenUpgrades);
        if (ecoMilestonesTabButton != null) ecoMilestonesTabButton.onClick.AddListener(OpenEcoMilestones);
        if (customizationTabButton != null) customizationTabButton.onClick.AddListener(OpenCustomization);
        if (closeAppsButton != null) closeAppsButton.onClick.AddListener(CloseAndExitComputer);
        CloseAllApps();
        RefreshEcoReadyBadge();
    }

    public void OpenJobBoard()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
        if (jobUI != null) jobUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Job Board Application.");
    }

    public void OpenShop()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
        if (shopUI != null) shopUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Parts Store Application.");
    }

    public void OpenUpgrades()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Workshop Upgrades Application.");
    }

    public void OpenEcoMilestones()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Eco Milestones Application.");
    }

    public void OpenCustomization()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.OpenPanel();
        Debug.Log("[Computer OS] Opened Workshop Customization Application.");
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
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
    }

    private void RefreshEcoReadyBadge()
    {
        if (ecoMilestonesReadyBadge == null) return;
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        bool hasReady = ecoLedgerManager != null && ecoLedgerManager.HasClaimableMilestone();
        ecoMilestonesReadyBadge.SetActive(hasReady);
    }
}