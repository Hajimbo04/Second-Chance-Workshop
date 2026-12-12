using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Modal dialog displayed when shift time expires without sufficient cash to pay the landlord's rent.
/// Displays an official Eviction Notice with financial shortfall and day-retry options.
/// </summary>
public class LosePopupUI : MonoBehaviour
{
    [Header("Panel References")]
    [Tooltip("Root panel GameObject to activate/deactivate.")]
    public GameObject popupPanel;
    [Tooltip("Optional animated slide panel script on the popup panel.")]
    public UISlidePanel slidePanel;

    [Header("Eviction Notice UI")]
    public TMP_Text titleText;
    public TMP_Text noticeBodyText;
    public TMP_Text timeExpiredNoticeText;

    [Header("Structured Deficit Grid (Module 7)")]
    [Tooltip("3-column Deficit Grid container (Rent Target | Total Cash | Deficit).")]
    public GameObject deficitGridRoot;
    [Tooltip("Value TMP_Text inside Rent Target box (e.g., '$90').")]
    public TMP_Text rentTargetValueText;
    [Tooltip("Value TMP_Text inside Total Cash box (e.g., '$30').")]
    public TMP_Text totalCashValueText;
    [Tooltip("Value TMP_Text inside Deficit box (e.g., '-$60').")]
    public TMP_Text deficitValueText;

    [Header("Legacy Shortfall Text (Optional Fallback)")]
    public TMP_Text shortfallText;

    [Header("Action Buttons")]
    public Button retryDayButton;
    public Button mainMenuButton;

    [Header("Fade Before Popup")]
    [Tooltip("Slowly fade the screen to black after the lose cutscene finishes before showing the Lose UI panel.")]
    public bool fadeToBlackBeforePopup = true;
    [Tooltip("Duration (seconds) of the slow fade to black before the Lose UI panel appears.")]
    [Min(0.05f)] public float fadeToBlackDuration = 1.5f;

    [Header("Scene Transition Settings")]
    public string mainMenuSceneName = "Main_Menu";

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public WorkshopViewManager viewManager;

    private void Awake()
    {
        if (popupPanel == null) popupPanel = gameObject;
        if (slidePanel == null && popupPanel != null) slidePanel = popupPanel.GetComponent<UISlidePanel>();

        if (retryDayButton != null)
        {
            retryDayButton.onClick.AddListener(OnRetryDayClicked);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        HideImmediate();
    }

    /// <summary>
    /// Displays the Eviction Notice modal with financial shortfall, tool status, or custom reason.
    /// </summary>
    public void ShowLosePopup(ShiftTimerManager.DayConfig config, int totalCash, int rentTarget, int deficit, string customReason = "")
    {
        bool hasCustomReason = !string.IsNullOrEmpty(customReason);
        SaveManager saveMgr = FindFirstObjectByType<SaveManager>();
        int bestDay = (saveMgr != null && saveMgr.currentData != null) ? Mathf.Max(saveMgr.currentData.bestDay, Mathf.Max(0, config.dayNumber - 1)) : Mathf.Max(0, config.dayNumber - 1);

        if (titleText != null)
        {
            titleText.text = hasCustomReason ? "SHIFT FAILED" : "EVICTION NOTICE";
        }

        if (timeExpiredNoticeText != null)
        {
            timeExpiredNoticeText.text = $"Shift Expired: Day {config.dayNumber} · Best Day: {bestDay}";
        }

        if (noticeBodyText != null)
        {
            noticeBodyText.text = hasCustomReason
                ? customReason
                : "Workshop foreclosed — daily rent was not met before time expired.";
        }

        int safeDeficit = Mathf.Max(0, deficit);
        bool showDeficitGrid = !hasCustomReason || rentTarget > 0;

        if (deficitGridRoot != null)
        {
            deficitGridRoot.SetActive(showDeficitGrid);
        }

        if (rentTargetValueText != null)
        {
            rentTargetValueText.text = $"${rentTarget}";
        }

        if (totalCashValueText != null)
        {
            totalCashValueText.text = $"${totalCash}";
        }

        if (deficitValueText != null)
        {
            deficitValueText.text = $"<color=#FF4D5A>-${safeDeficit}</color>";
        }

        if (shortfallText != null)
        {
            bool usingGrid = deficitGridRoot != null && showDeficitGrid;
            shortfallText.gameObject.SetActive(!usingGrid);

            if (!usingGrid)
            {
                shortfallText.text = hasCustomReason
                    ? $"<color=#FF4D5A>{customReason}</color>"
                    : $"Rent Target: ${rentTarget} | Total Cash: ${totalCash}\n<color=#FF4D5A>Deficit: -${safeDeficit} Needed</color>";
            }
        }

        ScreenFadeTransition fade = fadeToBlackBeforePopup
            ? (ScreenFadeTransition.Instance != null ? ScreenFadeTransition.Instance : FindFirstObjectByType<ScreenFadeTransition>())
            : null;

        if (fade != null && fade.isActiveAndEnabled)
        {
            fade.FadeOut(fadeToBlackDuration, () =>
            {
                if (this == null) return;
                Transform targetRoot = popupPanel != null ? popupPanel.transform : transform;
                fade.EnsureBehind(targetRoot);
                RevealLosePanel();
            }, disableRaycastsOnComplete: true);
        }
        else
        {
            RevealLosePanel();
        }
    }

    private void RevealLosePanel()
    {
        if (popupPanel != null)
        {
            popupPanel.SetActive(true);
        }

        if (slidePanel != null)
        {
            slidePanel.gameObject.SetActive(true);
            slidePanel.Show();
        }

        GetComponent<LosePanelAudioBridge>()?.PlayLoseAudio();

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnRetryDayClicked()
    {
        // Reload immediately; do not wait on a tween that may be paused or disabled.
        ExecuteRetryDay();
    }
    private void ExecuteRetryDay()
    {
        if (timerManager == null)
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (timerManager != null) timerManager.RetryCurrentDay();
        else Debug.LogError("[LosePopupUI] Cannot retry: ShiftTimerManager is missing.", this);
        // The old UI and view are destroyed by the reload; do not restore their cursor state.
    }
    private void OnMainMenuClicked()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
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

