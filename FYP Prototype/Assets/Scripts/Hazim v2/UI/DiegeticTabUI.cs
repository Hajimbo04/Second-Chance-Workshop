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
    [SerializeField] private TMP_Text totalCashText;
    [Tooltip("Optional text on Main Panel showing active job name, destination shop & marker color (L-25).")]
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
    [SerializeField] private TMP_Text currentLevelText;
    [Tooltip("Optional dedicated TMP_Text for accreditation tier name. If empty, tier name is appended to currentLevelText.")]
    [SerializeField] private TMP_Text tierNameText;
    [SerializeField] private TMP_Text workshopAccreditationText;

    [Header("Sub Panel 3 - Eco Metrics")]
    [SerializeField] private EcoLedgerManager ecoLedgerManager;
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
        if (metricsInfoText == null && nextMilestoneText == null) return;
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (ecoLedgerManager == null) return;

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
            mainPanelLevelTierText.text = $"Lvl {saveManager.currentData.playerLevel} - {saveManager.CurrentTierName}";
        }

        if (activeJobDestinationText != null)
        {
            if (jobManager != null && jobManager.HasActiveCustomerJob())
            {
                ItemData job = jobManager.CurrentActiveJobData;
                if (job != null)
                {
                    string hex = job.GetMarkerColorHex();
                    string shop = job.GetDestinationShopDisplayName();
                    string upcycleLine = job.IsUpcycleChallenge
                        ? $"\n<color=#FFD166>★ Upcycle: {job.GetUpcycleChallengeSummary()}</color>"
                        : "";
                    activeJobDestinationText.text = $"Active Job: {job.itemName} (${job.basePayout})\nDeliver to: <color=#{hex}>{shop}</color>{upcycleLine}";
                }
                else
                {
                    string fallbackName = jobManager.currentActiveItem != null
                        ? jobManager.currentActiveItem.name.Replace("(Clone)", "").Trim()
                        : "Customer Item";
                    activeJobDestinationText.text = $"Active Job: {fallbackName}";
                }
            }
            else
            {
                activeJobDestinationText.text = "Active Job: None (Visit PC)";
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
                    currentDayText.text = $"Day: {timerManager.CurrentConfig.dayNumber}";
                }

                if (rentProgressText != null)
                {
                    int targetRent = timerManager.CurrentConfig.dailyRentTarget;
                    rentProgressText.text = currentCash >= targetRent
                        ? $"Rent Met: <color=#66FF66>${currentCash}</color> / ${targetRent}"
                        : $"Rent Quota: ${currentCash} / ${targetRent}";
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

        if (currentXpText != null)
        {
            currentXpText.text = $"XP: {saveManager.currentData.currentXP} / {saveManager.GetRequiredXPForNextLevel()}";
        }

        if (currentLevelText != null)
        {
            currentLevelText.text = tierNameText != null
                ? $"Level: {saveManager.currentData.playerLevel}"
                : $"Level {saveManager.currentData.playerLevel} — {tierName}";
        }

        if (tierNameText != null)
        {
            tierNameText.text = $"Tier: {tierName}";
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
