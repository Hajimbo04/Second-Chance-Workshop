using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Modal dialog displayed at shift conclusion when the player successfully earns enough
/// to pay the landlord's daily rent. Summarizes financial and Eco-Ledger metrics.
/// </summary>
public class WinPopupUI : MonoBehaviour
{
    [Header("Panel References")]
    [Tooltip("Root panel GameObject to activate/deactivate.")]
    public GameObject popupPanel;
    [Tooltip("Optional animated slide panel script on the popup panel.")]
    public UISlidePanel slidePanel;

    [Header("Header & Narrative UI")]
    public TMP_Text titleText;
    public TMP_Text subtitleText;

    [Header("Financial Summary UI")]
    public TMP_Text grossCashText;
    public TMP_Text rentDeductedText;
    public TMP_Text netSavingsText;

    [Header("Eco-Ledger Sustainability UI")]
    public TMP_Text eWasteSummaryText;
    public TMP_Text carbonSummaryText;
    public TMP_Text partsRatioSummaryText;
    public TMP_Text lifespanSummaryText;

    [Header("Progression & Next Day Preview (V2-H12 / V2-L05)")]
    [Tooltip("Optional TMP_Text showing XP earned today and current Workshop Level/Tier.")]
    public TMP_Text xpSummaryText;
    [Tooltip("Optional TMP_Text previewing tomorrow's shift duration and rent target.")]
    public TMP_Text nextDayPreviewText;
    [Tooltip("Optional label inside Next Day button (updates to 'Continue to Day 2' on Level 1 win).")]
    public TMP_Text nextDayButtonLabel;
    [Tooltip("Scene loaded when clicking Continue after winning Level 1 tutorial.")]
    public string level2SceneName = "Proto_v4 1";

    [Header("Action Buttons")]
    public Button nextDayButton;

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public WorkshopViewManager viewManager;

    private bool lastWinWasTutorial = false;
    private int lastRentPaid = 0;
    private bool isNextDayButtonWired = false;

    private void Awake()
    {
        if (popupPanel == null) popupPanel = gameObject;
        if (slidePanel == null && popupPanel != null) slidePanel = popupPanel.GetComponent<UISlidePanel>();

        WireNextDayButton();
    }

    private void WireNextDayButton()
    {
        if (isNextDayButtonWired || nextDayButton == null) return;
        nextDayButton.onClick.AddListener(OnNextDayClicked);
        isNextDayButtonWired = true;
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        HideImmediate();
    }

    /// <summary>
    /// Displays the Win popup populated with the completed shift's financial and environmental data.
    /// </summary>
    public void ShowWinPopup(
        ShiftTimerManager.DayConfig config,
        int totalCash,
        int rentPaid,
        float eWasteKg,
        float carbonKg,
        int partsReused,
        int partsTrashed,
        string customSubtitle = "",
        float lifespanYears = 0f,
        int xpEarnedToday = 0,
        int currentLevel = 1,
        string tierName = "Apprentice",
        ShiftTimerManager.DayConfig nextDayPreview = null,
        bool isTutorialWin = false)
    {
        lastWinWasTutorial = isTutorialWin;
        lastRentPaid = Mathf.Max(0, rentPaid);
        int remainingSavings = Mathf.Max(0, totalCash - rentPaid);

        if (titleText != null)
        {
            titleText.text = $"DAY {config.dayNumber} COMPLETE!";
        }

        if (subtitleText != null)
        {
            if (!string.IsNullOrEmpty(customSubtitle))
            {
                subtitleText.text = customSubtitle;
            }
            else
            {
                subtitleText.text = $"'{config.dayTitle}' — Workshop Organized!";
            }
        }

        if (grossCashText != null)
        {
            grossCashText.text = $"Cash Earned: ${totalCash}";
        }

        if (rentDeductedText != null)
        {
            rentDeductedText.text = $"Landlord Rent: -${rentPaid}";
        }

        if (netSavingsText != null)
        {
            netSavingsText.text = $"Net Savings Carried Forward: <color=#66FF66>${remainingSavings}</color>";
        }

        // Eco-Ledger statistics for the day
        if (eWasteSummaryText != null)
        {
            eWasteSummaryText.text = $"E-Waste Diverted: <color=#66FF66>+{eWasteKg:F2} kg</color>";
        }

        if (carbonSummaryText != null)
        {
            carbonSummaryText.text = $"Carbon Saved: <color=#66FF66>+{carbonKg:F2} kg CO2</color>";
        }

        if (partsRatioSummaryText != null)
        {
            partsRatioSummaryText.text = $"Circular Impact: {partsReused} Reused | {partsTrashed} Trashed";
        }

        if (lifespanSummaryText != null)
        {
            lifespanSummaryText.text = $"Lifespan Added: <color=#66FF66>+{lifespanYears:F1} yrs</color>";
        }

        if (xpSummaryText != null)
        {
            xpSummaryText.text = $"XP Earned: <color=#FFD700>+{xpEarnedToday} XP</color> | Lvl {currentLevel} ({tierName})";
        }

        if (nextDayPreviewText != null)
        {
            if (isTutorialWin)
            {
                nextDayPreviewText.text = "Next: Level 2 — Endless Workshop Mode (Day 2)";
            }
            else if (nextDayPreview != null)
            {
                int mins = Mathf.FloorToInt(nextDayPreview.shiftDurationSeconds / 60f);
                int secs = Mathf.FloorToInt(nextDayPreview.shiftDurationSeconds % 60f);
                nextDayPreviewText.text = $"Next: Day {nextDayPreview.dayNumber} | Shift: {mins:00}:{secs:00} | Rent: ${nextDayPreview.dailyRentTarget}";
            }
        }

        if (nextDayButtonLabel != null)
        {
            nextDayButtonLabel.text = isTutorialWin ? "Continue to Day 2" : "Start Next Day";
        }

        WireNextDayButton();

        if (popupPanel != null)
        {
            popupPanel.SetActive(true);
        }

        if (slidePanel != null)
        {
            slidePanel.gameObject.SetActive(true);
            slidePanel.Show();
        }

        GetComponent<WinPanelAudioBridge>()?.PlayWinAudio();

        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (viewManager != null)
        {
            if (viewManager.winPopupPanel == null)
            {
                viewManager.winPopupPanel = popupPanel != null ? popupPanel : gameObject;
            }
            viewManager.RefreshCursorState();
        }

        FirstPersonController fpc = viewManager != null && viewManager.fpc != null
            ? viewManager.fpc
            : FindFirstObjectByType<FirstPersonController>();
        if (fpc != null)
        {
            fpc.canMove = false;
            fpc.LockCursor(false);
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnNextDayClicked()
    {
        if (slidePanel != null)
        {
            slidePanel.Hide(ExecuteAdvanceDay);
        }
        else
        {
            if (popupPanel != null) popupPanel.SetActive(false);
            ExecuteAdvanceDay();
        }
    }

    private void ExecuteAdvanceDay()
    {
        HideImmediate();

        if (lastWinWasTutorial && !string.IsNullOrEmpty(level2SceneName) && Application.CanStreamedLevelBeLoaded(level2SceneName))
        {
            SaveManager save = FindFirstObjectByType<SaveManager>();
            if (save != null && save.currentData != null)
            {
                save.currentData.playerCash = Mathf.Max(0, save.currentData.playerCash - lastRentPaid);
                save.RecordBestDay(1);
                save.AdvanceDay(2);
            }

            Time.timeScale = 1f;
            ScreenFadeTransition fade = ScreenFadeTransition.Instance != null
                ? ScreenFadeTransition.Instance
                : FindFirstObjectByType<ScreenFadeTransition>();
            if (fade != null && fade.isActiveAndEnabled)
            {
                fade.FadeOutAndLoadScene(level2SceneName);
            }
            else
            {
                SceneManager.LoadScene(level2SceneName, LoadSceneMode.Single);
            }
            return;
        }

        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (timerManager != null)
        {
            timerManager.AdvanceToNextDay();
        }
    }

    public void HideImmediate()
    {
        if (slidePanel != null)
        {
            slidePanel.gameObject.SetActive(false);
        }
        else if (popupPanel != null)
        {
            popupPanel.SetActive(false);
        }
    }
}

