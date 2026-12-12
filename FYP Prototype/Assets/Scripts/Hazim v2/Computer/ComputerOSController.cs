using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ComputerOSController : MonoBehaviour
{
    public enum ComputerAppTab
    {
        None,
        Home,
        JobBoard,
        Shop,
        Upgrades,
        EcoMilestones,
        Customization
    }

    [Header("System References")]
    public JobQueueUIController jobUI;
    public ShopUIController shopUI;
    public UpgradesUIController upgradesUI;
    public EcoMilestonesUIController ecoMilestonesUI;
    public WorkshopCustomizationUIController customizationUI;
    public EcoLedgerManager ecoLedgerManager;
    public JobManager jobManager;
    public SaveManager saveManager;
    public WorkshopViewManager viewManager;

    [Header("Unified Desktop Shell — Persistent Top Bar (Module 5)")]
    public TMP_Text topBarDayText;
    public TMP_Text topBarCashText;
    public TMP_Text topBarEpText;
    public TMP_Text topBarLevelText;

    [Header("Unified Desktop Shell — Home Screen (Module 5)")]
    [Tooltip("Home screen panel containing the 3x2 app launch tile grid.")]
    public GameObject homePanel;
    public Button homeTabButton;
    public Button homeJobTileButton;
    public Button homeShopTileButton;
    public Button homeUpgradesTileButton;
    public Button homeEcoTileButton;
    public Button homeDecorTileButton;
    [Tooltip("Optional live subtitle on the Job Board Home tile (e.g., '3 repair requests available').")]
    public TMP_Text homeJobsSubtitleText;
    [Tooltip("Optional live subtitle on the Eco Milestones Home tile (e.g., '2 / 6 badges unlocked').")]
    public TMP_Text homeEcoSubtitleText;
    [Tooltip("Optional live subtitle on the Workshop Decor Home tile (e.g., 'Spend Eco-Points (75 EP)').")]
    public TMP_Text homeDecorSubtitleText;

    [Header("OS Navigation Buttons (Persistent Left Sidebar)")]
    public Button jobBoardTabButton;
    public Button shopTabButton;
    public Button upgradesTabButton;
    public Button ecoMilestonesTabButton;
    public Button customizationTabButton;
    [Tooltip("Optional notification dot/icon on the Eco Milestones tab button when a reward is ready to claim.")]
    public GameObject ecoMilestonesReadyBadge;
    public Button closeAppsButton;
    public Button abortJobButton;

    [Header("Sidebar Active Highlight Styling")]
    public Color activeTabBgColor = new Color(0.3608f, 1f, 0.5412f, 0.16f);     // #5CFF8A @ 16%
    public Color inactiveTabBgColor = new Color(0f, 0f, 0f, 0f);                // Transparent
    public Color activeTabTextColor = new Color(0.3608f, 1f, 0.5412f, 1f);      // #5CFF8A
    public Color inactiveTabTextColor = new Color(0.6588f, 0.8314f, 0.7098f, 1f); // #A8D4B5

    public ComputerAppTab CurrentTab { get; private set; } = ComputerAppTab.None;

    void OnEnable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated += HandleEcoUpdated;
        EcoLedgerManager.OnEcoMilestonesChanged += HandleEcoUpdated;
        SaveManager.OnCashChanged += HandleSaveStatChanged;
        SaveManager.OnEcoPointsChanged += HandleSaveStatChanged;
        SaveManager.OnWorkshopLevelUp += HandleLevelUp;
    }

    void OnDisable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated -= HandleEcoUpdated;
        EcoLedgerManager.OnEcoMilestonesChanged -= HandleEcoUpdated;
        SaveManager.OnCashChanged -= HandleSaveStatChanged;
        SaveManager.OnEcoPointsChanged -= HandleSaveStatChanged;
        SaveManager.OnWorkshopLevelUp -= HandleLevelUp;
    }

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (abortJobButton != null) abortJobButton.onClick.AddListener(AbortCurrentJob);
        if (jobUI == null) jobUI = FindFirstObjectByType<JobQueueUIController>();
        if (shopUI == null) shopUI = FindFirstObjectByType<ShopUIController>();
        if (upgradesUI == null) upgradesUI = FindFirstObjectByType<UpgradesUIController>();
        if (ecoMilestonesUI == null) ecoMilestonesUI = FindFirstObjectByType<EcoMilestonesUIController>();
        if (customizationUI == null) customizationUI = FindFirstObjectByType<WorkshopCustomizationUIController>();

        if (homeTabButton != null) homeTabButton.onClick.AddListener(OpenHome);
        if (jobBoardTabButton != null) jobBoardTabButton.onClick.AddListener(OpenJobBoard);
        if (shopTabButton != null) shopTabButton.onClick.AddListener(OpenShop);
        if (upgradesTabButton != null) upgradesTabButton.onClick.AddListener(OpenUpgrades);
        if (ecoMilestonesTabButton != null) ecoMilestonesTabButton.onClick.AddListener(OpenEcoMilestones);
        if (customizationTabButton != null) customizationTabButton.onClick.AddListener(OpenCustomization);
        if (closeAppsButton != null) closeAppsButton.onClick.AddListener(CloseAndExitComputer);

        // Wire Home 3x2 app launch tiles
        if (homeJobTileButton != null) homeJobTileButton.onClick.AddListener(OpenJobBoard);
        if (homeShopTileButton != null) homeShopTileButton.onClick.AddListener(OpenShop);
        if (homeUpgradesTileButton != null) homeUpgradesTileButton.onClick.AddListener(OpenUpgrades);
        if (homeEcoTileButton != null) homeEcoTileButton.onClick.AddListener(OpenEcoMilestones);
        if (homeDecorTileButton != null) homeDecorTileButton.onClick.AddListener(OpenCustomization);

        CloseAllApps();
        if (homePanel != null)
        {
            homePanel.SetActive(true);
            SetActiveTab(ComputerAppTab.Home);
        }
        RefreshTopBarAndHome();
        RefreshEcoReadyBadge();
    }

    /// <summary>Called by ComputerUIConfigurator when the player sits down at the Workshop PC.</summary>
    public void OnEnteredComputerMode()
    {
        RefreshTopBarAndHome();
        RefreshEcoReadyBadge();

        if (homePanel != null && CurrentTab == ComputerAppTab.None)
        {
            homePanel.SetActive(true);
            SetActiveTab(ComputerAppTab.Home);
        }
    }

    public void OpenHome()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(true);
        SetActiveTab(ComputerAppTab.Home);
        RefreshTopBarAndHome();
    }

    public void OpenJobBoard()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(false);
        if (jobUI != null) jobUI.OpenPanel();
        SetActiveTab(ComputerAppTab.JobBoard);
        RefreshTopBarAndHome();
        Debug.Log("[Computer OS] Opened Job Board Application.");
    }

    public void OpenShop()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(false);
        if (shopUI != null) shopUI.OpenPanel();
        SetActiveTab(ComputerAppTab.Shop);
        RefreshTopBarAndHome();
        Debug.Log("[Computer OS] Opened Parts Store Application.");
    }

    public void OpenUpgrades()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(false);
        if (upgradesUI != null) upgradesUI.OpenPanel();
        SetActiveTab(ComputerAppTab.Upgrades);
        RefreshTopBarAndHome();
        Debug.Log("[Computer OS] Opened Workshop Upgrades Application.");
    }

    public void OpenEcoMilestones()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(false);
        if (ecoMilestonesUI != null) ecoMilestonesUI.OpenPanel();
        SetActiveTab(ComputerAppTab.EcoMilestones);
        RefreshTopBarAndHome();
        Debug.Log("[Computer OS] Opened Eco Milestones Application.");
    }

    public void OpenCustomization()
    {
        if (viewManager != null && !viewManager.IsInComputerMode) return;
        CloseSubAppsOnly();
        if (homePanel != null) homePanel.SetActive(false);
        if (customizationUI != null) customizationUI.OpenPanel();
        SetActiveTab(ComputerAppTab.Customization);
        RefreshTopBarAndHome();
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
        if (jobUI != null && CurrentTab == ComputerAppTab.JobBoard)
        {
            jobUI.OpenPanel();
        }
        RefreshTopBarAndHome();
    }

    public void CloseAllApps()
    {
        CloseSubAppsOnly();
        if (homePanel != null)
        {
            homePanel.SetActive(true);
            SetActiveTab(ComputerAppTab.Home);
        }
        else
        {
            SetActiveTab(ComputerAppTab.None);
        }
    }

    private void CloseSubAppsOnly()
    {
        if (jobUI != null) jobUI.ClosePanel();
        if (shopUI != null) shopUI.ClosePanel();
        if (upgradesUI != null) upgradesUI.ClosePanel();
        if (ecoMilestonesUI != null) ecoMilestonesUI.ClosePanel();
        if (customizationUI != null) customizationUI.ClosePanel();
    }

    private void SetActiveTab(ComputerAppTab tab)
    {
        CurrentTab = tab;
        ApplyTabStyle(homeTabButton, tab == ComputerAppTab.Home);
        ApplyTabStyle(jobBoardTabButton, tab == ComputerAppTab.JobBoard);
        ApplyTabStyle(shopTabButton, tab == ComputerAppTab.Shop);
        ApplyTabStyle(upgradesTabButton, tab == ComputerAppTab.Upgrades);
        ApplyTabStyle(ecoMilestonesTabButton, tab == ComputerAppTab.EcoMilestones);
        ApplyTabStyle(customizationTabButton, tab == ComputerAppTab.Customization);
    }

    private void ApplyTabStyle(Button tabBtn, bool isActive)
    {
        if (tabBtn == null) return;
        Image bg = tabBtn.GetComponent<Image>();
        if (bg != null)
        {
            bg.color = isActive ? activeTabBgColor : inactiveTabBgColor;
        }
        TMP_Text label = tabBtn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.color = isActive ? activeTabTextColor : inactiveTabTextColor;
        }
    }

    public void RefreshTopBarAndHome()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();

        int day = 1;
        int cash = 0;
        int ep = 0;
        int level = 1;
        string tier = "Apprentice";

        if (saveManager != null && saveManager.currentData != null)
        {
            day = Mathf.Max(1, saveManager.currentData.currentDay);
            cash = saveManager.currentData.playerCash;
            ep = saveManager.currentData.totalEcoPoints;
            level = Mathf.Max(1, saveManager.currentData.playerLevel);
            tier = saveManager.CurrentTierName;
        }

        if (ShiftTimerManager.Instance != null && ShiftTimerManager.Instance.CurrentConfig != null)
        {
            day = Mathf.Max(day, ShiftTimerManager.Instance.CurrentConfig.dayNumber);
        }

        if (topBarDayText != null) topBarDayText.text = $"Day {day}";
        if (topBarCashText != null) topBarCashText.text = $"Cash: ${cash}";
        if (topBarEpText != null) topBarEpText.text = $"{ep} EP";
        if (topBarLevelText != null) topBarLevelText.text = $"Lvl {level} ({tier})";

        if (homeJobsSubtitleText != null && jobManager != null)
        {
            int count = jobManager.GetCurrentJobs() != null ? jobManager.GetCurrentJobs().Count : 0;
            homeJobsSubtitleText.text = count == 1 ? "1 repair request available" : $"{count} repair requests available";
        }

        if (homeEcoSubtitleText != null && ecoLedgerManager != null)
        {
            ecoLedgerManager.EnsureDefaultMilestones();
            int total = ecoLedgerManager.milestones != null ? ecoLedgerManager.milestones.Count : 0;
            int claimed = 0;
            for (int i = 0; i < total; i++)
            {
                if (ecoLedgerManager.IsMilestoneClaimed(ecoLedgerManager.milestones[i].id)) claimed++;
            }
            homeEcoSubtitleText.text = $"{claimed} / {total} badges unlocked";
        }

        if (homeDecorSubtitleText != null)
        {
            homeDecorSubtitleText.text = $"Spend Eco-Points ({ep} EP)";
        }
    }

    private void HandleSaveStatChanged(int _) => RefreshTopBarAndHome();
    private void HandleLevelUp(int _, string __) => RefreshTopBarAndHome();

    private void HandleEcoUpdated()
    {
        RefreshEcoReadyBadge();
        RefreshTopBarAndHome();
    }

    private void RefreshEcoReadyBadge()
    {
        if (ecoMilestonesReadyBadge == null) return;
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        bool hasReady = ecoLedgerManager != null && ecoLedgerManager.HasClaimableMilestone();
        ecoMilestonesReadyBadge.SetActive(hasReady);
    }
}