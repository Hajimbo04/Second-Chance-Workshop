using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Displays a UI popup panel whenever the player delivers a customer job item
/// to any ShopDeliveryPoint. Subscribes automatically to ShopDeliveryPoint.OnJobDelivered.
/// Includes compact Eco-Ledger metrics on the main receipt and an opt-in "Learn More"
/// modal panel with real-world comparisons and item-specific eco justification.
/// </summary>
public class ShopDeliveryPopupUI : MonoBehaviour
{
    public static ShopDeliveryPopupUI Instance { get; private set; }
    public static event Action<ItemData> OnEcoDetailsOpened;

    [Header("Panel & Animation")]
    [Tooltip("Root UI panel GameObject to show/hide on delivery.")]
    [SerializeField] private GameObject popupPanel;
    [Tooltip("Optional CanvasGroup on popupPanel for smooth fade-in/out.")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float animDuration = 0.25f;

    [Header("Optional Text Fields (Null-Safe)")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text shopNameText;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text cashEarnedText;
    [SerializeField] private TMP_Text xpEarnedText;
    [SerializeField] private TMP_Text qualityText;
    [Tooltip("Optional dedicated text for Upcycling Challenge bonus result. If empty, shown on titleText / qualityText.")]
    [SerializeField] private TMP_Text upcycleStatusText;

    [Header("Eco-Ledger Receipt (Optional / Null-Safe)")]
    [Tooltip("Compact 1-line eco summary shown on the main delivery toast (e.g., E-Waste + CO2).")]
    [SerializeField] private TMP_Text ecoSummaryText;
    [Tooltip("Optional button on the main receipt to open the Eco Details panel.")]
    [SerializeField] private Button learnMoreButton;
    [Tooltip("Hotkey to open the Eco Details modal while the delivery toast is visible.")]
    [SerializeField] private KeyCode learnMoreKey = KeyCode.F;

    [Header("Opt-In Eco Details Modal (Optional / Null-Safe)")]
    [Tooltip("Modal panel opened when the player chooses 'Learn More'.")]
    [SerializeField] private GameObject ecoDetailsPanel;
    [SerializeField] private TMP_Text ecoDetailsTitleText;
    [SerializeField] private TMP_Text ecoMetricsDetailText;
    [SerializeField] private TMP_Text ecoComparisonText;
    [SerializeField] private TMP_Text ecoJustificationText;
    [SerializeField] private Button closeEcoDetailsButton;
    [Tooltip("Pauses the shift countdown timer while the player is reading the Eco Details modal.")]
    [SerializeField] private bool pauseTimerWhileReadingDetails = true;

    [Header("Dismiss Settings")]
    [Tooltip("Automatically closes the popup after this many seconds. Set to 0 to keep open until closed manually.")]
    [SerializeField] private float autoCloseDelay = 4f;
    [Tooltip("Optional Close / Continue button inside the popup.")]
    [SerializeField] private Button closeButton;
    [Tooltip("Optional key to dismiss the popup early (set to None to disable).")]
    [SerializeField] private KeyCode dismissKey = KeyCode.None;
    [Tooltip("If true, unlocks the cursor and pauses player movement while the popup is open (modal mode).")]
    [SerializeField] private bool unlockCursorWhileOpen = false;
    [SerializeField] private FirstPersonController playerController;

    public bool IsEcoDetailsOpen => isEcoDetailsOpen;
    public int LastEcoDetailsCloseFrame { get; private set; } = -1;

    private Vector3 originalScale = Vector3.one;
    private Vector3 ecoDetailsOriginalScale = Vector3.one;
    private Coroutine autoCloseCoroutine;
    private bool isOpen;
    private bool isEcoDetailsOpen;
    private bool canMoveBeforeOpen = true;
    private bool canMoveBeforeEcoDetails = true;
    private bool pausedShiftForEcoDetails;

    // Cached values from most recent delivery for the opt-in Eco Details modal
    private ItemData lastDeliveredItemData;
    private string lastItemName = "Customer Item";
    private float lastEWasteKg;
    private float lastCarbonKg;
    private float lastLifespanYears;
    private int lastPhoneCharges;
    private float lastKmNotDriven;
    private string lastJustification = "";

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Instance = this;

        if (popupPanel != null)
        {
            originalScale = popupPanel.transform.localScale;
            if (canvasGroup == null)
            {
                canvasGroup = popupPanel.GetComponent<CanvasGroup>();
            }
            popupPanel.SetActive(false);
        }

        if (ecoDetailsPanel != null)
        {
            ecoDetailsOriginalScale = ecoDetailsPanel.transform.localScale;
            ecoDetailsPanel.SetActive(false);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Hide);
        }

        if (learnMoreButton != null)
        {
            learnMoreButton.onClick.AddListener(OpenEcoDetails);
        }

        if (closeEcoDetailsButton != null)
        {
            closeEcoDetailsButton.onClick.AddListener(CloseEcoDetails);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<FirstPersonController>();
        }
    }

    private void OnEnable()
    {
        ShopDeliveryPoint.OnJobDelivered += HandleJobDelivered;
    }

    private void OnDisable()
    {
        ShopDeliveryPoint.OnJobDelivered -= HandleJobDelivered;

        if (pausedShiftForEcoDetails && ShiftTimerManager.Instance != null)
        {
            ShiftTimerManager.Instance.PauseShift(false);
            pausedShiftForEcoDetails = false;
        }
    }

    private void Update()
    {
        if (isEcoDetailsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseEcoDetails();
            }
            return;
        }

        if (!isOpen) return;

        if (learnMoreKey != KeyCode.None && ecoDetailsPanel != null && Input.GetKeyDown(learnMoreKey))
        {
            OpenEcoDetails();
            return;
        }

        if (dismissKey != KeyCode.None && Input.GetKeyDown(dismissKey))
        {
            Hide();
        }
    }

    private void HandleJobDelivered(ShopDeliveryPoint point, ItemData itemData, int cashEarned, int xpEarned, float qualityPercent)
    {
        string shopName = point != null ? point.GetDisplayName() : "Shop";
        string itemName = itemData != null ? itemData.itemName : "Customer Item";

        bool isUpcycle = itemData != null && itemData.IsUpcycleChallenge;
        bool upcycleWon = isUpcycle && itemData.lastUpcycleCompleted;

        if (titleText != null)
        {
            titleText.text = upcycleWon
                ? "<color=#FFD166>Upcycle Challenge Complete!</color>"
                : "Job Delivered!";
        }
        if (shopNameText != null) shopNameText.text = $"Delivered to: {shopName}";
        if (itemNameText != null) itemNameText.text = $"Item: {itemName}";
        if (cashEarnedText != null) cashEarnedText.text = $"+${cashEarned}";
        if (xpEarnedText != null) xpEarnedText.text = $"+{xpEarned} XP";

        string upcycleSummary = "";
        if (upcycleWon)
        {
            upcycleSummary = $"<color=#66FF66>★ {itemData.upcycleRewardMultiplier:F1}x Bonus + {itemData.upcycleBonusEcoPoints} EP!</color>";
        }
        else if (isUpcycle)
        {
            upcycleSummary = "<color=#AAAAAA>Upcycle Goal Missed (Standard Payout)</color>";
        }

        if (upcycleStatusText != null)
        {
            upcycleStatusText.gameObject.SetActive(isUpcycle);
            upcycleStatusText.text = upcycleSummary;
        }

        if (qualityText != null)
        {
            qualityText.text = (upcycleStatusText == null && isUpcycle)
                ? $"Quality: {qualityPercent:F0}%\n{upcycleSummary}"
                : $"Quality: {qualityPercent:F0}%";
        }

        // Compute scaled Eco-Ledger metrics matching EcoLedgerManager.TriggerFinalApplianceSave
        float qualityMult = Mathf.Clamp(qualityPercent / 100f, 0.25f, 1f);
        lastDeliveredItemData = itemData;
        lastItemName = itemName;
        lastEWasteKg = (itemData != null ? itemData.eWasteSavedKg : 1.0f) * qualityMult;
        lastCarbonKg = (itemData != null ? itemData.carbonSavedKg : 4.2f) * qualityMult;
        lastLifespanYears = (itemData != null ? itemData.lifespanAddedYears : 3.0f) * qualityMult;
        lastPhoneCharges = Mathf.Max(1, Mathf.RoundToInt(lastCarbonKg * 121f));
        lastKmNotDriven = lastCarbonKg * 4.0f;
        lastJustification = (itemData != null && !string.IsNullOrWhiteSpace(itemData.ecoJustification))
            ? itemData.ecoJustification
            : $"Repairing this {itemName} keeps usable electronics out of landfill and avoids manufacturing a brand-new replacement.";

        if (ecoSummaryText != null)
        {
            string keyHint = (ecoDetailsPanel != null && learnMoreKey != KeyCode.None) ? $"  [{learnMoreKey}] Learn More" : "";
            ecoSummaryText.text = $"E-Waste Saved: {lastEWasteKg:F2} kg  |  CO2 Avoided: {lastCarbonKg:F2} kg{keyHint}";
        }

        if (isEcoDetailsOpen)
        {
            CloseEcoDetails();
        }

        Show();
    }

    public void OpenEcoDetails()
    {
        if (ecoDetailsPanel == null || isEcoDetailsOpen) return;

        // Cancel toast auto-close so it won't vanish while reading
        if (autoCloseCoroutine != null)
        {
            StopCoroutine(autoCloseCoroutine);
            autoCloseCoroutine = null;
        }

        isEcoDetailsOpen = true;

        // Populate details text
        if (ecoDetailsTitleText != null)
        {
            ecoDetailsTitleText.text = $"Eco Impact: {lastItemName}";
        }

        if (ecoMetricsDetailText != null)
        {
            ecoMetricsDetailText.text =
                $"E-Waste Prevented: {lastEWasteKg:F2} kg\n" +
                $"Carbon Avoided: {lastCarbonKg:F2} kg CO2e\n" +
                $"Product Lifespan Extended: +{lastLifespanYears:F1} years";
        }

        if (ecoComparisonText != null)
        {
            ecoComparisonText.text =
                $"Real-World Equivalent:\n" +
                $"• ~{lastPhoneCharges:N0} smartphone charges\n" +
                $"• ~{lastKmNotDriven:F1} km of car driving avoided";
        }

        if (ecoJustificationText != null)
        {
            ecoJustificationText.text = lastJustification;
        }

        // Unlock cursor & freeze player movement while reading
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<FirstPersonController>();
        }

        if (playerController != null)
        {
            canMoveBeforeEcoDetails = playerController.canMove;
            playerController.canMove = false;
            playerController.LockCursor(false);
        }
        else
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        // Pause shift timer so curious players aren't penalized
        pausedShiftForEcoDetails = false;
        if (pauseTimerWhileReadingDetails &&
            ShiftTimerManager.Instance != null &&
            ShiftTimerManager.Instance.CurrentState == ShiftTimerManager.ShiftState.Active)
        {
            ShiftTimerManager.Instance.PauseShift(true);
            pausedShiftForEcoDetails = true;
        }

        ecoDetailsPanel.SetActive(true);
        Transform t = ecoDetailsPanel.transform;
        t.DOKill();
        t.localScale = ecoDetailsOriginalScale * 0.88f;
        t.DOScale(ecoDetailsOriginalScale, animDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);

        OnEcoDetailsOpened?.Invoke(lastDeliveredItemData);
    }

    public void CloseEcoDetails()
    {
        if (!isEcoDetailsOpen) return;

        isEcoDetailsOpen = false;
        LastEcoDetailsCloseFrame = Time.frameCount;

        if (ecoDetailsPanel != null)
        {
            ecoDetailsPanel.transform.DOKill();
            ecoDetailsPanel.SetActive(false);
        }

        if (pausedShiftForEcoDetails && ShiftTimerManager.Instance != null)
        {
            ShiftTimerManager.Instance.PauseShift(false);
            pausedShiftForEcoDetails = false;
        }

        if (playerController != null)
        {
            playerController.canMove = canMoveBeforeEcoDetails;
            playerController.LockCursor(true);
        }
        else
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }

        // Also dismiss the underlying delivery toast cleanly
        Hide();
    }

    public void Show()
    {
        if (popupPanel == null) return;

        if (autoCloseCoroutine != null)
        {
            StopCoroutine(autoCloseCoroutine);
            autoCloseCoroutine = null;
        }

        if (unlockCursorWhileOpen && !isOpen)
        {
            if (playerController != null)
            {
                canMoveBeforeOpen = playerController.canMove;
                playerController.canMove = false;
                playerController.LockCursor(false);
            }
            else
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        isOpen = true;
        popupPanel.SetActive(true);

        Transform t = popupPanel.transform;
        t.DOKill();
        t.localScale = originalScale * 0.85f;
        t.DOScale(originalScale, animDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.alpha = 0f;
            canvasGroup.DOFade(1f, animDuration)
                .SetUpdate(true);
        }

        if (autoCloseDelay > 0f && gameObject.activeInHierarchy)
        {
            autoCloseCoroutine = StartCoroutine(AutoCloseRoutine());
        }
    }

    public void Hide()
    {
        if (!isOpen || popupPanel == null) return;

        if (autoCloseCoroutine != null)
        {
            StopCoroutine(autoCloseCoroutine);
            autoCloseCoroutine = null;
        }

        isOpen = false;

        if (unlockCursorWhileOpen)
        {
            if (playerController != null)
            {
                playerController.canMove = canMoveBeforeOpen;
                playerController.LockCursor(true);
            }
            else
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        Transform t = popupPanel.transform;
        t.DOKill();
        t.DOScale(originalScale * 0.85f, animDuration * 0.7f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (!isOpen && popupPanel != null)
                {
                    popupPanel.SetActive(false);
                }
            });

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.DOFade(0f, animDuration * 0.6f)
                .SetUpdate(true);
        }
    }

    private System.Collections.IEnumerator AutoCloseRoutine()
    {
        yield return new WaitForSecondsRealtime(autoCloseDelay);
        Hide();
    }
}
