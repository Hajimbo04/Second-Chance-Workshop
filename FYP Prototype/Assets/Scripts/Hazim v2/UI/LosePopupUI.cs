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
    public TMP_Text shortfallText;

    [Header("Action Buttons")]
    public Button retryDayButton;
    public Button mainMenuButton;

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
        if (titleText != null)
        {
            titleText.text = !string.IsNullOrEmpty(customReason) ? "SHIFT FAILED: DISORGANIZED WORKSHOP" : "EVICTION NOTICE: WORKSHOP FORECLOSED";
        }

        if (timeExpiredNoticeText != null)
        {
            timeExpiredNoticeText.text = $"Shift Time Expired: Day {config.dayNumber} ('{config.dayTitle}')";
        }

        if (noticeBodyText != null)
        {
            if (!string.IsNullOrEmpty(customReason))
            {
                noticeBodyText.text = customReason;
            }
            else
            {
                noticeBodyText.text = "To the Tenant:\nYour daily lease payment has defaulted. Without meeting your rent obligation, grandfather's workshop cannot remain open.";
            }
        }

        if (shortfallText != null)
        {
            if (!string.IsNullOrEmpty(customReason))
            {
                shortfallText.text = "<color=#FF4444>Please tidy up and organize all tools into racks before the shift ends!</color>";
            }
            else
            {
                shortfallText.text = $"Rent Target: ${rentTarget} | Total Cash: ${totalCash}\n<color=#FF4444>Deficit: -${deficit} Needed</color>";
            }
        }

        if (popupPanel != null)
        {
            popupPanel.SetActive(true);
        }

        if (slidePanel != null)
        {
            slidePanel.gameObject.SetActive(true);
            slidePanel.Show();
        }

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
    }

    private void OnRetryDayClicked()
    {
        if (slidePanel != null)
        {
            slidePanel.Hide(ExecuteRetryDay);
        }
        else
        {
            if (popupPanel != null) popupPanel.SetActive(false);
            ExecuteRetryDay();
        }
    }

    private void ExecuteRetryDay()
    {
        HideImmediate();

        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (timerManager != null)
        {
            timerManager.RetryCurrentDay();
        }

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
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

