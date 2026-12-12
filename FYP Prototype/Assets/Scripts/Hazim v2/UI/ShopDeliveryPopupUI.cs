using System;
using System.Text.RegularExpressions;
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
    [Tooltip("Optional full-screen dark translucent dimmer kept active behind both Delivery and Eco modals.")]
    [SerializeField] private GameObject backdropDimmer;
    [Tooltip("Root UI panel GameObject to show/hide on delivery.")]
    [SerializeField] private GameObject popupPanel;
    [Tooltip("Optional CanvasGroup on popupPanel for smooth fade-in/out.")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float animDuration = 0.25f;

    [Header("Header & Shop Pill (Module 6)")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text shopNameText;
    [Tooltip("If false, shows plain shop name inside the Shop Pill (e.g., 'Sunny Toy Corner').")]
    [SerializeField] private bool showDeliveredToPrefix = false;
    [Tooltip("Optional colored dot inside the Shop Pill, tinted with ShopDeliveryPoint.markerColor.")]
    [SerializeField] private Image shopPillDot;
    [Tooltip("Optional background Image on the Shop Pill, subtly tinted with ShopDeliveryPoint.markerColor.")]
    [SerializeField] private Image shopPillBackground;
    [SerializeField] private TMP_Text itemNameText;

    [Header("3-Column Stat Grid (CASH | XP | QUALITY)")]
    [SerializeField] private TMP_Text cashEarnedText;
    [SerializeField] private TMP_Text xpEarnedText;
    [Tooltip("Value-only TMP_Text inside the QUALITY stat box (e.g., '42%').")]
    [SerializeField] private TMP_Text qualityValueText;
    [Tooltip("Legacy combined Quality text (optional fallback if qualityValueText is unassigned).")]
    [SerializeField] private TMP_Text qualityText;

    [Header("Dedicated Upcycle Status Row (Module 6)")]
    [Tooltip("Separate VerticalLayoutGroup row toggled active only on Upcycle Challenge jobs.")]
    [SerializeField] private GameObject upcycleStatusRow;
    [Tooltip("Optional background Image on upcycleStatusRow (tinted amber on win, dark surface on miss).")]
    [SerializeField] private Image upcycleStatusBackground;
    [Tooltip("Dedicated text for Upcycling Challenge bonus result.")]
    [SerializeField] private TMP_Text upcycleStatusText;
    [SerializeField] private Color upcycleWonBgColor = new Color(1f, 0.7216f, 0.302f, 0.14f);    // #FFB84D @ 14%
    [SerializeField] private Color upcycleMissedBgColor = new Color(0.0431f, 0.1216f, 0.0706f, 1f); // #0B1F12

    [Header("Eco-Ledger Receipt Strip (Module 6)")]
    [Tooltip("Left text inside the cyan EcoStrip (e.g., 'E-Waste Saved: 0.51 kg').")]
    [SerializeField] private TMP_Text ecoStripEWasteText;
    [Tooltip("Right text inside the cyan EcoStrip (e.g., 'CO2 Avoided: 2.12 kg').")]
    [SerializeField] private TMP_Text ecoStripCarbonText;
    [Tooltip("Legacy 1-line eco summary shown on the main delivery toast (optional fallback).")]
    [SerializeField] private TMP_Text ecoSummaryText;
    [Tooltip("Optional button on the main receipt to open the Eco Details panel.")]
    [SerializeField] private Button learnMoreButton;
    [Tooltip("Hotkey to open the Eco Details modal while the delivery toast is visible.")]
    [SerializeField] private KeyCode learnMoreKey = KeyCode.F;

    [Header("Opt-In Eco Details Modal (Module 6)")]
    [Tooltip("Modal panel opened when the player chooses 'Learn More'.")]
    [SerializeField] private GameObject ecoDetailsPanel;
    [SerializeField] private TMP_Text ecoDetailsTitleText;
    [Tooltip("Value-only TMP_Text inside E-WASTE metric box (e.g., '0.51 kg').")]
    [SerializeField] private TMP_Text ecoEWasteValueText;
    [Tooltip("Value-only TMP_Text inside CO2 AVOIDED metric box (e.g., '2.12 kg').")]
    [SerializeField] private TMP_Text ecoCarbonValueText;
    [Tooltip("Value-only TMP_Text inside LIFESPAN metric box (e.g., '+1.1 yrs').")]
    [SerializeField] private TMP_Text ecoLifespanValueText;
    [Tooltip("Legacy combined eco metrics text (optional fallback).")]
    [SerializeField] private TMP_Text ecoMetricsDetailText;
    [SerializeField] private TMP_Text ecoComparisonText;
    [Tooltip("If true, omits the 'Real-World Equivalent:' header from ecoComparisonText (use when box has a static header label).")]
    [SerializeField] private bool omitComparisonHeaderInText = true;
    [SerializeField] private TMP_Text ecoJustificationText;
    [Tooltip("Optional '< Back' button to switch from Eco Impact modal back to the Job Delivered receipt.")]
    [SerializeField] private Button backToReceiptButton;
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

        if (backdropDimmer != null)
        {
            backdropDimmer.SetActive(false);
        }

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

        if (backToReceiptButton != null)
        {
            backToReceiptButton.onClick.AddListener(ReturnToDeliveryReceipt);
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

    private static readonly Regex InternalSuffixRegex = new Regex(
        @"(\s*\(Clone\)|\s*[_-]?\bv\d+\b)+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string CleanDisplayName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return "Customer Item";
        string cleaned = InternalSuffixRegex.Replace(rawName.Trim(), "").Trim();
        return string.IsNullOrEmpty(cleaned) ? rawName.Trim() : cleaned;
    }

    private void HandleJobDelivered(ShopDeliveryPoint point, ItemData itemData, int cashEarned, int xpEarned, float qualityPercent)
    {
        string shopName = point != null ? point.GetDisplayName() : "Shop";
        string rawItemName = itemData != null ? itemData.itemName : "Customer Item";
        string itemName = CleanDisplayName(rawItemName);

        bool isUpcycle = itemData != null && itemData.IsUpcycleChallenge;
        bool upcycleWon = isUpcycle && itemData.lastUpcycleCompleted;

        if (titleText != null)
        {
            titleText.text = upcycleWon
                ? "<color=#FFB84D>UPCYCLE COMPLETE!</color>"
                : "JOB DELIVERED";
        }

        if (shopNameText != null)
        {
            shopNameText.text = showDeliveredToPrefix ? $"Delivered to: {shopName}" : shopName;
        }

        if (point != null)
        {
            Color shopColor = point.markerColor;
            if (shopPillDot != null)
            {
                shopPillDot.color = shopColor;
            }
            if (shopPillBackground != null)
            {
                shopPillBackground.color = new Color(shopColor.r * 0.22f, shopColor.g * 0.22f, shopColor.b * 0.22f, 0.92f);
            }
        }

        if (itemNameText != null) itemNameText.text = $"Item: {itemName}";
        if (cashEarnedText != null) cashEarnedText.text = $"+${cashEarned}";
        if (xpEarnedText != null) xpEarnedText.text = $"+{xpEarned} XP";

        bool customPaintBonus = itemData != null && itemData.lastCustomPaintBonusApplied && itemData.lastCustomPaintBonusCash > 0;
        bool showStatusRow = isUpcycle || customPaintBonus;

        string upcycleSummary = "";
        if (upcycleWon)
        {
            upcycleSummary = $"<color=#FFB84D>★ Upcycle Bonus: {itemData.upcycleRewardMultiplier:F1}x Cash + {itemData.upcycleBonusEcoPoints} EP</color>";
            if (customPaintBonus)
            {
                upcycleSummary += $" <color=#66D9FF>+ ${itemData.lastCustomPaintBonusCash} Paint</color>";
            }
        }
        else if (isUpcycle && customPaintBonus)
        {
            upcycleSummary = $"<color=#66D9FF>★ Custom Paint Bonus: +${itemData.lastCustomPaintBonusCash}</color> <color=#A8D4B5>(Upcycle Missed)</color>";
        }
        else if (isUpcycle)
        {
            upcycleSummary = "<color=#A8D4B5>Upcycle Goal Missed — Standard Payout Applied</color>";
        }
        else if (customPaintBonus)
        {
            upcycleSummary = $"<color=#66D9FF>★ Custom Paint Bonus: +${itemData.lastCustomPaintBonusCash} Cash</color>";
        }

        if (upcycleStatusRow != null)
        {
            upcycleStatusRow.SetActive(showStatusRow);
        }

        if (upcycleStatusBackground != null && showStatusRow)
        {
            upcycleStatusBackground.color = (upcycleWon || customPaintBonus) ? upcycleWonBgColor : upcycleMissedBgColor;
        }

        if (upcycleStatusText != null)
        {
            if (upcycleStatusRow == null)
            {
                upcycleStatusText.gameObject.SetActive(showStatusRow);
            }
            upcycleStatusText.text = upcycleSummary;
        }

        if (qualityValueText != null)
        {
            qualityValueText.text = $"{qualityPercent:F0}%";
        }

        if (qualityText != null)
        {
            qualityText.text = (upcycleStatusText == null && upcycleStatusRow == null && showStatusRow)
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

        if (ecoStripEWasteText != null)
        {
            ecoStripEWasteText.text = $"E-Waste Saved: <b>{lastEWasteKg:F2} kg</b>";
        }

        if (ecoStripCarbonText != null)
        {
            ecoStripCarbonText.text = $"CO2 Avoided: <b>{lastCarbonKg:F2} kg</b>";
        }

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

        if (backdropDimmer != null)
        {
            backdropDimmer.SetActive(true);
        }

        // Hide the delivery receipt card while Eco Impact modal is focused (Back button restores it)
        if (popupPanel != null && popupPanel != ecoDetailsPanel)
        {
            popupPanel.transform.DOKill();
            popupPanel.SetActive(false);
        }

        // Populate details text
        if (ecoDetailsTitleText != null)
        {
            ecoDetailsTitleText.text = $"ECO IMPACT — {lastItemName.ToUpperInvariant()}";
        }

        if (ecoEWasteValueText != null)
        {
            ecoEWasteValueText.text = $"{lastEWasteKg:F2} kg";
        }

        if (ecoCarbonValueText != null)
        {
            ecoCarbonValueText.text = $"{lastCarbonKg:F2} kg";
        }

        if (ecoLifespanValueText != null)
        {
            ecoLifespanValueText.text = $"+{lastLifespanYears:F1} yrs";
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
            string bullets =
                $"• ~{lastPhoneCharges:N0} smartphone charges\n" +
                $"• ~{lastKmNotDriven:F1} km of car driving avoided";
            ecoComparisonText.text = omitComparisonHeaderInText
                ? bullets
                : $"Real-World Equivalent:\n{bullets}";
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

    /// <summary>
    /// Switches from the Eco Impact modal back to the Job Delivered receipt without dismissing the backdrop.
    /// </summary>
    public void ReturnToDeliveryReceipt()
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

        if (popupPanel != null)
        {
            isOpen = true;
            if (backdropDimmer != null) backdropDimmer.SetActive(true);
            popupPanel.SetActive(true);

            Transform t = popupPanel.transform;
            t.DOKill();
            t.localScale = originalScale * 0.92f;
            t.DOScale(originalScale, animDuration * 0.8f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);

            if (canvasGroup != null)
            {
                canvasGroup.DOKill();
                canvasGroup.alpha = 1f;
            }
        }
        else
        {
            CloseEcoDetails();
        }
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

        // Also dismiss the underlying delivery receipt & backdrop cleanly
        if (isOpen)
        {
            Hide();
        }
        else if (backdropDimmer != null)
        {
            backdropDimmer.SetActive(false);
        }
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
        if (backdropDimmer != null) backdropDimmer.SetActive(true);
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

        if (!popupPanel.activeSelf)
        {
            if (!isEcoDetailsOpen && backdropDimmer != null)
            {
                backdropDimmer.SetActive(false);
            }
            return;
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
                if (!isOpen && !isEcoDetailsOpen && backdropDimmer != null)
                {
                    backdropDimmer.SetActive(false);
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
