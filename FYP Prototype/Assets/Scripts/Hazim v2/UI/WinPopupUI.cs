using UnityEngine;
using UnityEngine.UI;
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

    [Header("Action Buttons")]
    public Button nextDayButton;

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public WorkshopViewManager viewManager;

    private void Awake()
    {
        if (popupPanel == null) popupPanel = gameObject;
        if (slidePanel == null && popupPanel != null) slidePanel = popupPanel.GetComponent<UISlidePanel>();

        if (nextDayButton != null)
        {
            nextDayButton.onClick.AddListener(OnNextDayClicked);
        }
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
        string customSubtitle = "")
    {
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

        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (timerManager != null)
        {
            timerManager.AdvanceToNextDay();
        }

        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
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

