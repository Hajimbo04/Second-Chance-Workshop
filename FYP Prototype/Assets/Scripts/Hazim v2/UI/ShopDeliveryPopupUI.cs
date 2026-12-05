using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Displays a UI popup panel whenever the player delivers a customer job item
/// to any ShopDeliveryPoint. Subscribes automatically to ShopDeliveryPoint.OnJobDelivered.
/// </summary>
public class ShopDeliveryPopupUI : MonoBehaviour
{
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

    private Vector3 originalScale = Vector3.one;
    private Coroutine autoCloseCoroutine;
    private bool isOpen;
    private bool canMoveBeforeOpen = true;

    private void Awake()
    {
        if (popupPanel != null)
        {
            originalScale = popupPanel.transform.localScale;
            if (canvasGroup == null)
            {
                canvasGroup = popupPanel.GetComponent<CanvasGroup>();
            }
            popupPanel.SetActive(false);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Hide);
        }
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
    }

    private void Update()
    {
        if (isOpen && dismissKey != KeyCode.None && Input.GetKeyDown(dismissKey))
        {
            Hide();
        }
    }

    private void HandleJobDelivered(ShopDeliveryPoint point, ItemData itemData, int cashEarned, int xpEarned, float qualityPercent)
    {
        string shopName = point != null ? point.GetDisplayName() : "Shop";
        string itemName = itemData != null ? itemData.itemName : "Customer Item";

        if (titleText != null) titleText.text = "Job Delivered!";
        if (shopNameText != null) shopNameText.text = $"Delivered to: {shopName}";
        if (itemNameText != null) itemNameText.text = $"Item: {itemName}";
        if (cashEarnedText != null) cashEarnedText.text = $"+${cashEarned}";
        if (xpEarnedText != null) xpEarnedText.text = $"+{xpEarned} XP";
        if (qualityText != null) qualityText.text = $"Quality: {qualityPercent:F0}%";

        Show();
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
