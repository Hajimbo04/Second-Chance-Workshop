using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Heads-Up Display (HUD) controller for the Shift Countdown Timer,
/// Day Information, and Daily Rent Progress.
/// </summary>
public class ShiftTimerHUD : MonoBehaviour
{
    [Header("Timer Text References")]
    [Tooltip("Main TextMeshPro component displaying the remaining shift countdown MM:SS.")]
    public TMP_Text timerCountdownText;

    [Tooltip("Optional TextMeshPro component displaying the current Day and Title.")]
    public TMP_Text dayTitleText;

    [Tooltip("Optional TextMeshPro component displaying player cash vs. daily rent target.")]
    public TMP_Text rentProgressText;
    [Tooltip("Optional Filled/Horizontal Image for the Top-Right Shift Strip mini rent bar (Module 2).")]
    public Image rentProgressFillImage;
    [Tooltip("If true, uses compact Shift Strip format ('Day 1' and '$30 / $50') for Module 2 HUD.")]
    public bool compactShiftStripFormat = false;

    [Header("Tool Sorting Quota UI (Optional)")]
    [Tooltip("Optional TextMeshPro displaying tools organized vs required quota.")]
    public TMP_Text toolSortingText;
    [Tooltip("Optional slider displaying tool sorting progress.")]
    public Slider toolSortingSlider;

    [Header("Visual Progress (Optional)")]
    [Tooltip("Optional fill image or slider representing remaining shift duration.")]
    public Image timerFillImage;
    public Slider timerSlider;

    [Header("Low-Time Warning Effects (Final 30s)")]
    public Color normalColor = Color.white;
    public Color warningColor = new Color(1f, 0.25f, 0.25f, 1f); // Vibrant Red
    public float pulseSpeed = 4f;
    public float pulseScaleAmount = 1.12f;

    [Header("Time Penalty Flash Settings")]
    public Color penaltyFlashColor = new Color(1f, 0.1f, 0.1f, 1f);
    public float penaltyFlashDuration = 1.0f;
    private float penaltyFlashTimer = 0f;

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public SaveManager saveManager;

    private Vector3 originalCountdownScale = Vector3.one;
    private bool isSubscribed = false;

    private void Awake()
    {
        if (timerCountdownText != null)
        {
            originalCountdownScale = timerCountdownText.transform.localScale;
        }
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();

        UpdateHeaderInfo();
    }

    private void OnEnable()
    {
        ShiftTimerManager.OnTimeUpdated += HandleTimeUpdated;
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
        ShiftTimerManager.OnTimePenaltyApplied += HandleTimePenaltyApplied;
        ToolSortingManager.OnSortingProgressChanged += HandleSortingProgressChanged;
        isSubscribed = true;
    }

    private void OnDisable()
    {
        if (isSubscribed)
        {
            ShiftTimerManager.OnTimeUpdated -= HandleTimeUpdated;
            ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
            ShiftTimerManager.OnTimePenaltyApplied -= HandleTimePenaltyApplied;
            ToolSortingManager.OnSortingProgressChanged -= HandleSortingProgressChanged;
            isSubscribed = false;
        }
    }

    private void HandleTimePenaltyApplied(float penaltySeconds)
    {
        penaltyFlashTimer = penaltyFlashDuration;
    }

    private void HandleSortingProgressChanged(int sorted, int required, float normalizedProgress)
    {
        UpdateSortingDisplay(sorted, required, normalizedProgress);
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        UpdateHeaderInfo();
    }

    private void HandleTimeUpdated(float timeRemaining, float totalDuration)
    {
        UpdateTimerDisplay(timeRemaining, totalDuration);
    }

    private void Update()
    {
        // Polling fallback if event missed or direct inspection
        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (timerManager != null)
        {
            UpdateTimerDisplay(timerManager.TimeRemaining, timerManager.TotalDuration);
            UpdateRentProgress();
        }
    }

    private void UpdateTimerDisplay(float remaining, float total)
    {
        if (timerCountdownText != null)
        {
            int minutes = Mathf.FloorToInt(remaining / 60f);
            int seconds = Mathf.FloorToInt(remaining % 60f);

            if (timerManager != null && timerManager.CurrentState == ShiftTimerManager.ShiftState.NotStarted)
            {
                timerCountdownText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
                timerCountdownText.color = normalColor;
                timerCountdownText.transform.localScale = originalCountdownScale;
                if (timerFillImage != null) timerFillImage.fillAmount = 1f;
                if (timerSlider != null) timerSlider.value = 1f;
                return;
            }

            timerCountdownText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

            // Penalty flash overrides or urgency pulse
            if (penaltyFlashTimer > 0f)
            {
                penaltyFlashTimer -= Time.deltaTime;
                timerCountdownText.color = penaltyFlashColor;
                timerCountdownText.transform.localScale = originalCountdownScale * pulseScaleAmount;
            }
            else
            {
                // Low-time visual urgency pulse
                bool isLowTime = timerManager != null && timerManager.IsLowTime;
                if (isLowTime && remaining > 0f)
                {
                    float sine = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
                    timerCountdownText.color = Color.Lerp(normalColor, warningColor, sine);
                    timerCountdownText.transform.localScale = originalCountdownScale * Mathf.Lerp(1f, pulseScaleAmount, sine);
                }
                else
                {
                    timerCountdownText.color = normalColor;
                    timerCountdownText.transform.localScale = originalCountdownScale;
                }
            }
        }

        float normalized = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;
        if (timerFillImage != null) timerFillImage.fillAmount = normalized;
        if (timerSlider != null) timerSlider.value = normalized;
    }

    private void UpdateHeaderInfo()
    {
        if (dayTitleText != null && timerManager != null && timerManager.CurrentConfig != null)
        {
            dayTitleText.text = compactShiftStripFormat
                ? $"Day {timerManager.CurrentConfig.dayNumber}"
                : $"Day {timerManager.CurrentConfig.dayNumber}: {timerManager.CurrentConfig.dayTitle}";
        }
    }

    private void UpdateRentProgress()
    {
        if ((rentProgressText == null && rentProgressFillImage == null) || timerManager == null || timerManager.CurrentConfig == null) return;

        int currentCash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        int targetRent = timerManager.CurrentConfig.dailyRentTarget;

        if (rentProgressFillImage != null)
        {
            rentProgressFillImage.fillAmount = targetRent > 0 ? Mathf.Clamp01((float)currentCash / targetRent) : 1f;
        }

        if (rentProgressText != null)
        {
            if (compactShiftStripFormat)
            {
                rentProgressText.text = currentCash >= targetRent
                    ? $"<color=#5CFF8A>${currentCash}</color> / ${targetRent}"
                    : $"${currentCash} / ${targetRent}";
            }
            else if (currentCash >= targetRent)
            {
                rentProgressText.text = $"Rent Met: <color=#5CFF8A>${currentCash}</color> / ${targetRent}";
            }
            else
            {
                rentProgressText.text = $"Rent Quota: ${currentCash} / ${targetRent}";
            }
        }
    }

    private void UpdateSortingDisplay(int sorted, int required, float normalized)
    {
        if (toolSortingText != null)
        {
            if (sorted >= required)
            {
                toolSortingText.text = $"Tools Organized: <color=#66FF66>{sorted} / {required} (Complete!)</color>";
            }
            else
            {
                toolSortingText.text = $"Tools Organized: {sorted} / {required}";
            }
        }

        if (toolSortingSlider != null)
        {
            toolSortingSlider.value = normalized;
        }
    }
}

