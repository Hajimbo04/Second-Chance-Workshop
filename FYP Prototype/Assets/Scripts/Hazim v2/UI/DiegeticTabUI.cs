using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

public class DiegeticTabUI : MonoBehaviour
{
    [Header("Input & Root Panels")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
    [Tooltip("Main Panel (remains visible across all tabs while open).")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject subPanel1;
    [SerializeField] private GameObject subPanel2;
    [SerializeField] private GameObject subPanel3;

    [Header("Tab Buttons (Inside Main Panel)")]
    [SerializeField] private Button tab1Button;
    [SerializeField] private Button tab2Button;
    [SerializeField] private Button tab3Button;

    [Header("Tab Active Styling (Module 3)")]
    [SerializeField] private bool applyActiveTabStyling = true;
    [SerializeField] private Color activeTabBgColor = new Color(0.3608f, 1f, 0.5412f, 1f);        // #5CFF8A
    [SerializeField] private Color inactiveTabBgColor = new Color(0.0431f, 0.1216f, 0.0706f, 1f); // #0B1F12
    [SerializeField] private Color activeTabTextColor = new Color(0.3608f, 1f, 0.5412f, 1f);      // #5CFF8A (high contrast on dark ui_card_subtle)
    [SerializeField] private Color inactiveTabTextColor = new Color(0.6588f, 0.8314f, 0.7098f, 1f); // #A8D4B5

    [Header("Main Panel - Live Info")]
    [SerializeField] private ShiftTimerManager timerManager;
    [SerializeField] private JobManager jobManager;
    [SerializeField] private WorkshopViewManager viewManager;
    [SerializeField] private TMP_Text shiftTimerCountdownText;
    [Header("Timer Juice")]
    [SerializeField] private bool enableTimerJuice = true;
    [SerializeField] private Color timerTickFlashColor = new Color(1f, 0.25f, 0.25f, 1f);
    [SerializeField] private float timerTickPunchScale = 0.14f;
    [SerializeField] private float timerTickAnimDuration = 0.28f;
    [SerializeField] private TMP_Text currentDayText;
    [SerializeField] private TMP_Text rentProgressText;
    [Tooltip("Optional Filled/Horizontal Image for Rent Quota progress bar (Module 3).")]
    [SerializeField] private Image rentProgressBarFill;
    [SerializeField] private TMP_Text totalCashText;
    [Tooltip("Optional single-line Active Job item + payout text (e.g., 'Radio ($75)').")]
    [SerializeField] private TMP_Text activeJobItemText;
    [Tooltip("Optional '→' arrow separator shown only when a job is active.")]
    [SerializeField] private GameObject activeJobArrowObj;
    [Tooltip("Optional Shop Pill container shown only when a job is active.")]
    [SerializeField] private GameObject activeJobShopPill;
    [SerializeField] private Image activeJobShopPillBg;
    [SerializeField] private Image activeJobShopPillDot;
    [SerializeField] private TMP_Text activeJobShopPillText;
    [Tooltip("Optional legacy single-line text on Main Panel showing active job & destination shop (L-25).")]
    [SerializeField] private TMP_Text activeJobDestinationText;
    [Tooltip("Optional compact Workshop Level & Tier readout on Main Panel (L-25).")]
    [SerializeField] private TMP_Text mainPanelLevelTierText;

    [Header("Sub Panel 1 - Daily Tasks (Manual List)")]
    [SerializeField] private TMP_Text dailyTasksText;
    [TextArea(3, 8)]
    [Tooltip("Leave empty to keep whatever text is already on dailyTasksText in the scene.")]
    [SerializeField] private string dailyTasksContent = "";

    [Header("Sub Panel 2 - Accreditation & Progression")]
    [SerializeField] private SaveManager saveManager;
    [SerializeField] private TMP_Text currentXpText;
    [Tooltip("Optional Filled/Horizontal Image for XP progress bar (Module 3).")]
    [SerializeField] private Image xpProgressBarFill;
    [SerializeField] private TMP_Text currentLevelText;
    [Tooltip("Optional dedicated TMP_Text for accreditation tier name. If empty, tier name is appended to currentLevelText.")]
    [SerializeField] private TMP_Text tierNameText;
    [SerializeField] private TMP_Text workshopAccreditationText;

    [Header("Sub Panel 3 - Eco Metrics")]
    [SerializeField] private EcoLedgerManager ecoLedgerManager;
    [Tooltip("Optional 2x2 KPI Grid value fields (Module 3).")]
    [SerializeField] private TMP_Text metricEWasteText;
    [SerializeField] private TMP_Text metricCarbonText;
    [SerializeField] private TMP_Text metricLifespanText;
    [SerializeField] private TMP_Text metricPartsRatioText;
    [Tooltip("Optional Next Milestone title text (e.g., 'Next: First Landfill Save').")]
    [SerializeField] private TMP_Text nextMilestoneTitleText;
    [Tooltip("Optional Next Milestone progress value text (e.g., '0.5 / 3.0 kg').")]
    [SerializeField] private TMP_Text nextMilestoneValueText;
    [Tooltip("Optional Filled/Horizontal Image for Next Milestone progress bar (Module 3).")]
    [SerializeField] private Image nextMilestoneProgressBarFill;
    [SerializeField] private TMP_Text metricsInfoText;
    [Tooltip("Optional dedicated text for the compact Next Milestone / Claim on PC readout. If empty, appended below metricsInfoText.")]
    [SerializeField] private TMP_Text nextMilestoneText;

    [Header("Cursor Handling")]
    [SerializeField] private bool unlockCursorWhenOpen = true;
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private PauseMenuController pauseMenuController;

    [Header("Player Hand & Hologram Animation")]
    [Tooltip("GameObject for the player hand, disabled by default and enabled while open.")]
    [SerializeField] private GameObject playerHand;
    [Tooltip("Seconds to wait before disabling playerHand when closing.")]
    [SerializeField] private float handDisableDelay = 0.3f;
    [Tooltip("Transform of the player hand/watch model that raises when opened.")]
    [SerializeField] private Transform handTransform;
    [SerializeField] private float handHiddenLocalY = -1.006f;
    [SerializeField] private float handRaisedLocalY = -0.788f;
    [SerializeField] private float handAnimDuration = 0.3f;

    [Tooltip("Transform of the Main Panel / root to animate when opening/closing. Defaults to mainPanel if unassigned.")]
    [SerializeField] private Transform hologramTransform;
    [Tooltip("Optional CanvasGroup on the root/Main Panel for hologram fade-in/out.")]
    [SerializeField] private CanvasGroup hologramCanvasGroup;
    [SerializeField] private float hologramAnimDuration = 0.25f;

    private bool isOpen;
    public bool IsOpen => isOpen;
    private bool canMoveBeforeOpen = true;
    private int currentTabIndex = 0;
    private Vector3 hologramOriginalScale = Vector3.one;
    private Vector3[] subPanelOriginalScales = new Vector3[3];
    private Coroutine disableHandCoroutine;
    private Vector3 timerOriginalScale = Vector3.one;
    private Color timerOriginalColor = Color.white;
    private int lastTimerSecond = -1;

    private void Awake()
    {
        if (tab1Button != null) tab1Button.onClick.AddListener(() => SwitchSubPanel(0));
        if (tab2Button != null) tab2Button.onClick.AddListener(() => SwitchSubPanel(1));
        if (tab3Button != null) tab3Button.onClick.AddListener(() => SwitchSubPanel(2));
    }

    private void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (playerController == null) playerController = FindFirstObjectByType<FirstPersonController>();
        if (pauseMenuController == null) pauseMenuController = FindFirstObjectByType<PauseMenuController>();

        if (hologramTransform == null && mainPanel != null)
        {
            hologramTransform = mainPanel.transform;
        }

        if (hologramTransform != null)
        {
            hologramOriginalScale = hologramTransform.localScale;
        }

        if (shiftTimerCountdownText != null)
        {
            timerOriginalScale = shiftTimerCountdownText.transform.localScale;
            timerOriginalColor = shiftTimerCountdownText.color;
        }

        CacheSubPanelScale(0, subPanel1);
        CacheSubPanelScale(1, subPanel2);
        CacheSubPanelScale(2, subPanel3);

        DisableSubPanelRaycastBlocking(subPanel1);
        DisableSubPanelRaycastBlocking(subPanel2);
        DisableSubPanelRaycastBlocking(subPanel3);

        if (handTransform != null)
        {
            Vector3 pos = handTransform.localPosition;
            pos.y = handHiddenLocalY;
            handTransform.localPosition = pos;
        }

        if (dailyTasksText != null && !string.IsNullOrEmpty(dailyTasksContent))
        {
            dailyTasksText.text = dailyTasksContent;
        }

        if (playerHand != null) playerHand.SetActive(false);
        HideAllPanels();
    }

    private void CacheSubPanelScale(int index, GameObject panel)
    {
        subPanelOriginalScales[index] = panel != null ? panel.transform.localScale : Vector3.one;
    }

    private void DisableSubPanelRaycastBlocking(GameObject panel)
    {
        if (panel == null) return;

        if (panel.TryGetComponent<CanvasGroup>(out CanvasGroup cg))
        {
            cg.blocksRaycasts = false;
        }

        foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic.GetComponent<Selectable>() == null)
            {
                graphic.raycastTarget = false;
            }
        }
    }

    private bool IsBlockedByCloseupView()
    {
        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
            return true;

        foreach (ElectricBoxCloseupView closeup in FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None))
        {
            if (closeup != null && (closeup.IsActive || closeup.IsTransitioning))
                return true;
        }
        return false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (!isOpen && IsBlockedByCloseupView())
            {
                return;
            }

            if (pauseMenuController != null && pauseMenuController.IsPaused)
            {
                pauseMenuController.Resume();
                SetOpen(true);
            }
            else
            {
                SetOpen(!isOpen);
            }
        }
        else if (isOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            SetOpen(false);
        }

        if (isOpen)
        {
            RefreshMainPanelTexts();
            if (currentTabIndex == 1)
            {
                RefreshAccreditationTexts();
            }
            else if (currentTabIndex == 2)
            {
                RefreshMetricsText();
            }
        }
    }

    public void SetOpen(bool open)
    {
        if (open && !isOpen && playerController != null)
        {
            canMoveBeforeOpen = playerController.canMove;
        }

        isOpen = open;

        if (unlockCursorWhenOpen)
        {
            if (playerController != null)
            {
                playerController.canMove = open ? false : canMoveBeforeOpen;
                playerController.LockCursor(!open);
            }
            else
            {
                Cursor.visible = open;
                Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            }
        }

        if (playerHand != null)
        {
            if (disableHandCoroutine != null)
            {
                StopCoroutine(disableHandCoroutine);
                disableHandCoroutine = null;
            }

            if (open)
            {
                playerHand.SetActive(true);
            }
            else if (handDisableDelay > 0f && playerHand.activeSelf && gameObject.activeInHierarchy)
            {
                disableHandCoroutine = StartCoroutine(DisableHandAfterDelay());
            }
            else
            {
                playerHand.SetActive(false);
            }
        }

        if (open)
        {
            currentTabIndex = 0;
            if (mainPanel != null) mainPanel.SetActive(true);
            SetTabButtonsActive(true);
            SetActiveSubPanel(0, animate: false);
            RefreshAllData();
            PlayOpenAnimations();
        }
        else
        {
            lastTimerSecond = -1;
            ResetTimerJuiceVisuals();
            PlayCloseAnimations();
        }
    }

    public void SwitchSubPanel(int index)
    {
        if (!isOpen || index == currentTabIndex) return;

        currentTabIndex = index;
        SetActiveSubPanel(index, animate: true);

        if (index == 1)
        {
            RefreshAccreditationTexts();
        }
        else if (index == 2)
        {
            RefreshMetricsText();
        }
    }

    private void SetActiveSubPanel(int index, bool animate)
    {
        GameObject[] subPanels = { subPanel1, subPanel2, subPanel3 };

        for (int i = 0; i < subPanels.Length; i++)
        {
            if (subPanels[i] == null) continue;
            bool shouldBeActive = (i == index);
            subPanels[i].SetActive(shouldBeActive);

            if (shouldBeActive && animate)
            {
                AnimateHologramIn(subPanels[i].transform, subPanelOriginalScales[i], subPanels[i].GetComponent<CanvasGroup>());
            }
            else if (shouldBeActive)
            {
                subPanels[i].transform.localScale = subPanelOriginalScales[i];
            }
        }

        UpdateTabButtonVisuals(index);
    }

    private void UpdateTabButtonVisuals(int activeIndex)
    {
        if (!applyActiveTabStyling) return;
        Button[] tabs = { tab1Button, tab2Button, tab3Button };
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            bool isActive = (i == activeIndex);
            Image bg = tabs[i].GetComponent<Image>();
            if (bg != null) bg.color = isActive ? activeTabBgColor : inactiveTabBgColor;
            TMP_Text lbl = tabs[i].GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.color = isActive ? activeTabTextColor : inactiveTabTextColor;
                lbl.fontStyle = isActive ? FontStyles.Bold : FontStyles.Normal;
            }
        }
    }

    private void RefreshAllData()
    {
        if (dailyTasksText != null && !string.IsNullOrEmpty(dailyTasksContent))
        {
            dailyTasksText.text = dailyTasksContent;
        }
        RefreshMainPanelTexts();
        RefreshAccreditationTexts();
        RefreshMetricsText();
    }

    private void RefreshMetricsText()
    {
        bool hasAnyMetricTarget = metricsInfoText != null || nextMilestoneText != null
            || metricEWasteText != null || metricCarbonText != null
            || metricLifespanText != null || metricPartsRatioText != null
            || nextMilestoneProgressBarFill != null;
        if (!hasAnyMetricTarget) return;

        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (ecoLedgerManager == null) return;

        // Structured 2x2 KPI Grid (Module 3)
        if (metricEWasteText != null) metricEWasteText.text = $"{ecoLedgerManager.totalEWastePreventedKg:F2} kg";
        if (metricCarbonText != null) metricCarbonText.text = $"{ecoLedgerManager.totalCarbonSavedKg:F2} kg CO2";
        if (metricLifespanText != null) metricLifespanText.text = $"+{ecoLedgerManager.totalLifespanAddedYears:F1} yrs";
        if (metricPartsRatioText != null) metricPartsRatioText.text = $"{ecoLedgerManager.partsReusedCount} / {ecoLedgerManager.partsTrashedCount}";

        // Next Milestone progress bar & labels
        if (nextMilestoneTitleText != null || nextMilestoneValueText != null || nextMilestoneProgressBarFill != null)
        {
            ecoLedgerManager.EnsureDefaultMilestones();
            bool hasNextM = false;
            EcoMilestoneDefinition nextM = default;
            if (ecoLedgerManager.milestones != null)
            {
                for (int i = 0; i < ecoLedgerManager.milestones.Count; i++)
                {
                    if (!ecoLedgerManager.IsMilestoneClaimed(ecoLedgerManager.milestones[i].id))
                    {
                        nextM = ecoLedgerManager.milestones[i];
                        hasNextM = true;
                        break;
                    }
                }
            }

            if (hasNextM)
            {
                float currentVal = ecoLedgerManager.GetMetricValue(nextM.metric);
                float ratio = nextM.targetValue > 0f ? Mathf.Clamp01(currentVal / nextM.targetValue) : 1f;
                if (nextMilestoneTitleText != null) nextMilestoneTitleText.text = $"Next: {nextM.title}";
                if (nextMilestoneValueText != null) nextMilestoneValueText.text = EcoLedgerManager.FormatMetricProgress(nextM.metric, currentVal, nextM.targetValue);
                if (nextMilestoneProgressBarFill != null) nextMilestoneProgressBarFill.fillAmount = ratio;
            }
            else
            {
                if (nextMilestoneTitleText != null) nextMilestoneTitleText.text = "All Eco Milestones Claimed!";
                if (nextMilestoneValueText != null) nextMilestoneValueText.text = "100%";
                if (nextMilestoneProgressBarFill != null) nextMilestoneProgressBarFill.fillAmount = 1f;
            }
        }

        string milestoneSummary = ecoLedgerManager.GetCompactWatchMilestoneSummary();

        if (metricsInfoText != null)
        {
            string baseMetrics =
                $"E-Waste Prevented: {ecoLedgerManager.totalEWastePreventedKg:F2} kg\n" +
                $"Carbon Saved: {ecoLedgerManager.totalCarbonSavedKg:F2} kg CO2\n" +
                $"Lifespan Added: +{ecoLedgerManager.totalLifespanAddedYears:F1} yrs\n" +
                $"Parts Reused: {ecoLedgerManager.partsReusedCount} | Trashed: {ecoLedgerManager.partsTrashedCount}";

            metricsInfoText.text = nextMilestoneText == null
                ? $"{baseMetrics}\n{milestoneSummary}"
                : baseMetrics;
        }

        if (nextMilestoneText != null)
        {
            nextMilestoneText.text = milestoneSummary;
        }
    }

    private void RefreshMainPanelTexts()
    {
        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }
        if (saveManager == null)
        {
            saveManager = FindFirstObjectByType<SaveManager>();
        }
        if (jobManager == null)
        {
            jobManager = FindFirstObjectByType<JobManager>();
        }

        int currentCash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;

        if (totalCashText != null)
        {
            totalCashText.text = $"Cash: ${currentCash}";
        }

        if (mainPanelLevelTierText != null && saveManager != null && saveManager.currentData != null)
        {
            mainPanelLevelTierText.text = saveManager.CurrentTierName;
        }

        bool hasActiveJob = jobManager != null && jobManager.HasActiveCustomerJob();
        ItemData activeJob = hasActiveJob ? jobManager.CurrentActiveJobData : null;

        // Structured single-line Active Job + Shop Pill (Module 3 — zero clipping into Tasks)
        if (activeJobItemText != null || activeJobShopPill != null)
        {
            if (hasActiveJob && activeJob != null)
            {
                string cleanName = ShopDeliveryPopupUI.CleanDisplayName(activeJob.itemName);
                string hex = activeJob.GetMarkerColorHex();
                string shop = activeJob.GetDestinationShopDisplayName();

                if (activeJobItemText != null) activeJobItemText.text = $"{cleanName} (${activeJob.basePayout})";
                if (activeJobArrowObj != null) activeJobArrowObj.SetActive(true);
                if (activeJobShopPill != null) activeJobShopPill.SetActive(true);
                if (activeJobShopPillText != null) activeJobShopPillText.text = shop;

                if (ColorUtility.TryParseHtmlString($"#{hex}", out Color shopColor))
                {
                    if (activeJobShopPillDot != null) activeJobShopPillDot.color = shopColor;
                    if (activeJobShopPillBg != null)
                    {
                        activeJobShopPillBg.color = new Color(shopColor.r * 0.22f, shopColor.g * 0.22f, shopColor.b * 0.22f, 0.92f);
                    }
                }
            }
            else if (hasActiveJob)
            {
                string fallbackName = jobManager.currentActiveItem != null
                    ? ShopDeliveryPopupUI.CleanDisplayName(jobManager.currentActiveItem.name)
                    : "Customer Item";
                if (activeJobItemText != null) activeJobItemText.text = fallbackName;
                if (activeJobArrowObj != null) activeJobArrowObj.SetActive(false);
                if (activeJobShopPill != null) activeJobShopPill.SetActive(false);
            }
            else
            {
                if (activeJobItemText != null) activeJobItemText.text = "None (Visit PC)";
                if (activeJobArrowObj != null) activeJobArrowObj.SetActive(false);
                if (activeJobShopPill != null) activeJobShopPill.SetActive(false);
            }
        }

        if (activeJobDestinationText != null)
        {
            if (hasActiveJob && activeJob != null)
            {
                string cleanName = ShopDeliveryPopupUI.CleanDisplayName(activeJob.itemName);
                string hex = activeJob.GetMarkerColorHex();
                string shop = activeJob.GetDestinationShopDisplayName();
                activeJobDestinationText.text = $"Job: <b>{cleanName} (${activeJob.basePayout})</b> → <color=#{hex}>{shop}</color>";
            }
            else if (hasActiveJob)
            {
                string fallbackName = jobManager.currentActiveItem != null
                    ? ShopDeliveryPopupUI.CleanDisplayName(jobManager.currentActiveItem.name)
                    : "Customer Item";
                activeJobDestinationText.text = $"Job: {fallbackName}";
            }
            else
            {
                activeJobDestinationText.text = "Job: None (Visit PC)";
            }
        }

        if (timerManager != null)
        {
            if (shiftTimerCountdownText != null)
            {
                float remaining = Mathf.Max(0f, timerManager.TimeRemaining);
                int totalSeconds = Mathf.FloorToInt(remaining);
                int minutes = totalSeconds / 60;
                int seconds = totalSeconds % 60;
                shiftTimerCountdownText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

                UpdateTimerJuice(totalSeconds);
            }

            if (timerManager.CurrentConfig != null)
            {
                if (currentDayText != null)
                {
                    currentDayText.text = $"Day {timerManager.CurrentConfig.dayNumber}";
                }

                int targetRent = timerManager.CurrentConfig.dailyRentTarget;
                if (rentProgressText != null)
                {
                    rentProgressText.text = currentCash >= targetRent
                        ? $"Rent Met: <color=#5CFF8A>${currentCash}</color> / ${targetRent}"
                        : $"Rent Quota: ${currentCash} / ${targetRent}";
                }

                if (rentProgressBarFill != null)
                {
                    rentProgressBarFill.fillAmount = targetRent > 0 ? Mathf.Clamp01((float)currentCash / targetRent) : 1f;
                }
            }
        }
    }

    private void RefreshAccreditationTexts()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (saveManager == null || saveManager.currentData == null) return;

        string tierName = saveManager.CurrentTierName;
        int curXp = saveManager.currentData.currentXP;
        int reqXp = Mathf.Max(1, saveManager.GetRequiredXPForNextLevel());

        if (currentXpText != null)
        {
            currentXpText.text = $"{curXp} / {reqXp} XP";
        }

        if (xpProgressBarFill != null)
        {
            xpProgressBarFill.fillAmount = Mathf.Clamp01((float)curXp / reqXp);
        }

        if (currentLevelText != null)
        {
            currentLevelText.text = tierNameText != null
                ? $"Level {saveManager.currentData.playerLevel}"
                : $"Level {saveManager.currentData.playerLevel} — {tierName}";
        }

        if (tierNameText != null)
        {
            tierNameText.text = tierName;
        }

        if (workshopAccreditationText != null)
        {
            string sprayStatus = saveManager.IsToolUnlocked(2)
                ? "Spray Paint: UNLOCKED"
                : "Spray Paint: LOCKED (Req. Lvl 2)";
            string jobLine = "";
            if (activeJobDestinationText == null && jobManager != null && jobManager.HasActiveCustomerJob() && jobManager.CurrentActiveJobData != null)
            {
                ItemData job = jobManager.CurrentActiveJobData;
                jobLine = $"\nDeliver {job.itemName} -> <color=#{job.GetMarkerColorHex()}>{job.GetDestinationShopDisplayName()}</color>";
            }
            workshopAccreditationText.text = $"{sprayStatus}{jobLine}";
        }
    }

    private void UpdateTimerJuice(int totalSeconds)
    {
        if (!enableTimerJuice || shiftTimerCountdownText == null || timerManager == null) return;

        bool isTicking = timerManager.CurrentState == ShiftTimerManager.ShiftState.Active;
        if (!isTicking)
        {
            if (lastTimerSecond != -1)
            {
                lastTimerSecond = -1;
                ResetTimerJuiceVisuals();
            }
            return;
        }

        if (lastTimerSecond != totalSeconds)
        {
            bool shouldPulse = lastTimerSecond != -1;
            lastTimerSecond = totalSeconds;

            if (shouldPulse)
            {
                Transform timerTransform = shiftTimerCountdownText.transform;
                timerTransform.DOKill();
                timerTransform.localScale = timerOriginalScale;
                timerTransform.DOPunchScale(timerOriginalScale * timerTickPunchScale, timerTickAnimDuration, 4, 0.5f)
                    .SetUpdate(true);

                shiftTimerCountdownText.DOKill();
                shiftTimerCountdownText.color = timerTickFlashColor;
                shiftTimerCountdownText.DOColor(timerOriginalColor, timerTickAnimDuration)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true);
            }
        }
    }

    private void ResetTimerJuiceVisuals()
    {
        if (shiftTimerCountdownText == null) return;
        shiftTimerCountdownText.transform.DOKill();
        shiftTimerCountdownText.transform.localScale = timerOriginalScale;
        shiftTimerCountdownText.DOKill();
        shiftTimerCountdownText.color = timerOriginalColor;
    }

    private void PlayOpenAnimations()
    {
        if (handTransform != null)
        {
            handTransform.DOKill();
            handTransform.DOLocalMoveY(handRaisedLocalY, handAnimDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
        }

        AnimateHologramIn(hologramTransform, hologramOriginalScale, hologramCanvasGroup);

        GameObject activeSub = GetSubPanel(currentTabIndex);
        if (activeSub != null && activeSub.transform != hologramTransform)
        {
            AnimateHologramIn(activeSub.transform, subPanelOriginalScales[currentTabIndex], activeSub.GetComponent<CanvasGroup>());
        }
    }

    private void AnimateHologramIn(Transform target, Vector3 originalScale, CanvasGroup canvasGroup)
    {
        if (target != null)
        {
            target.DOKill();
            target.localScale = new Vector3(originalScale.x, originalScale.y * 0.05f, originalScale.z);
            target.DOScale(originalScale, hologramAnimDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.alpha = 0f;
            canvasGroup.DOFade(1f, hologramAnimDuration * 0.8f)
                .SetUpdate(true);
        }
    }

    private void PlayCloseAnimations()
    {
        if (handTransform != null)
        {
            handTransform.DOKill();
            handTransform.DOLocalMoveY(handHiddenLocalY, handAnimDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true);
        }

        if (mainPanel == null || !mainPanel.activeSelf || hologramTransform == null)
        {
            HideAllPanels();
            return;
        }

        if (hologramCanvasGroup != null)
        {
            hologramCanvasGroup.DOKill();
            hologramCanvasGroup.DOFade(0f, hologramAnimDuration * 0.6f)
                .SetUpdate(true);
        }

        GameObject activeSub = GetSubPanel(currentTabIndex);
        if (activeSub != null && activeSub.transform != hologramTransform)
        {
            activeSub.transform.DOKill();
            Vector3 subScale = subPanelOriginalScales[currentTabIndex];
            activeSub.transform.DOScale(new Vector3(subScale.x, subScale.y * 0.05f, subScale.z), hologramAnimDuration * 0.7f)
                .SetEase(Ease.InBack)
                .SetUpdate(true);
        }

        hologramTransform.DOKill();
        Vector3 collapsedScale = new Vector3(hologramOriginalScale.x, hologramOriginalScale.y * 0.05f, hologramOriginalScale.z);
        hologramTransform.DOScale(collapsedScale, hologramAnimDuration * 0.7f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (!isOpen) HideAllPanels();
            });
    }

    private GameObject GetSubPanel(int index)
    {
        return index switch
        {
            0 => subPanel1,
            1 => subPanel2,
            2 => subPanel3,
            _ => null
        };
    }

    private void HideAllPanels()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (subPanel1 != null) subPanel1.SetActive(false);
        if (subPanel2 != null) subPanel2.SetActive(false);
        if (subPanel3 != null) subPanel3.SetActive(false);
        SetTabButtonsActive(false);
    }

    private void SetTabButtonsActive(bool active)
    {
        if (tab1Button != null) tab1Button.gameObject.SetActive(active);
        if (tab2Button != null) tab2Button.gameObject.SetActive(active);
        if (tab3Button != null) tab3Button.gameObject.SetActive(active);
    }

    private System.Collections.IEnumerator DisableHandAfterDelay()
    {
        yield return new WaitForSecondsRealtime(handDisableDelay);
        if (playerHand != null && !isOpen)
        {
            playerHand.SetActive(false);
        }
        disableHandCoroutine = null;
    }
}
