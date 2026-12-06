using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Screen-space multi-page Tutorial Pop-up UI for Proto_v4 (Level 1) and Level 2 intro.
/// Supports H hotkey toggle, Prev/Next/Close navigation, optional illustrations,
/// and never pauses the shift timer.
/// </summary>
public class TutorialPopupUI : MonoBehaviour
{
    public static TutorialPopupUI Instance { get; private set; }

    public enum DefaultPreset
    {
        ProtoV4,
        Level2Intro,
        Custom
    }

    [Header("Behavior & Controls")]
    [Tooltip("Hotkey to open/close this tutorial popup during gameplay.")]
    public KeyCode toggleKey = KeyCode.H;
    [Tooltip("Allow pressing Escape to close this popup before opening the Pause Menu.")]
    public bool closeOnEscape = true;
    [Tooltip("Allow Left/Right Arrow keys to flip pages while open.")]
    public bool allowArrowKeyNavigation = true;
    [Tooltip("Automatically open this tutorial popup when the scene starts.")]
    public bool autoShowOnStart = true;
    [Tooltip("If true, auto-show only triggers once (stored in PlayerPrefs under autoShowPrefsKey).")]
    public bool onlyAutoShowOnce = false;
    public string autoShowPrefsKey = "TutorialPopup_ProtoV4_Seen";
    [Tooltip("When on the last page, clicking Next will close the popup.")]
    public bool closeOnNextAtLastPage = true;

    [Header("Preset & Pages")]
    [Tooltip("If Pages is empty on Start, auto-populates from this preset.")]
    public DefaultPreset fallbackPreset = DefaultPreset.ProtoV4;
    public List<TutorialPageEntry> pages = new List<TutorialPageEntry>();

    [Header("UI References")]
    [Tooltip("Root panel GameObject to show/hide.")]
    public GameObject panelRoot;
    [Tooltip("Optional CanvasGroup on panelRoot for smooth fade animation.")]
    public CanvasGroup panelCanvasGroup;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public TMP_Text pageIndicatorText;
    [Tooltip("Optional Image component for per-page screenshots/icons.")]
    public Image illustrationImage;

    [Header("Navigation Buttons")]
    public Button prevButton;
    public Button nextButton;
    [Tooltip("Optional label on Next button (switches between nextLabel and finishLabel).")]
    public TMP_Text nextButtonLabel;
    public string nextLabel = "Next";
    public string finishLabel = "Got It!";
    public Button closeButton;

    [Header("Animation (DOTween)")]
    public bool animateOpenClose = true;
    public float animDuration = 0.22f;

    [Header("Dependencies (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    public FirstPersonController playerController;
    public PauseMenuController pauseMenuController;

    [Header("Events (Audio Hooks)")]
    public UnityEvent onOpened;
    public UnityEvent onClosed;
    public UnityEvent onPageChanged;

    public bool IsOpen { get; private set; }
    public int CurrentPageIndex { get; private set; }
    public int LastCloseFrame { get; private set; } = -1;

    private Vector3 panelOriginalScale = Vector3.one;
    private bool canMoveBeforeOpen = true;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        if (panelRoot == null) panelRoot = gameObject;
        if (panelRoot != null)
        {
            panelOriginalScale = panelRoot.transform.localScale;
            if (panelCanvasGroup == null) panelCanvasGroup = panelRoot.GetComponent<CanvasGroup>();
        }

        if (prevButton != null) prevButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);
        if (closeButton != null) closeButton.onClick.AddListener(() => Close());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (playerController == null) playerController = FindFirstObjectByType<FirstPersonController>();
        if (pauseMenuController == null) pauseMenuController = FindFirstObjectByType<PauseMenuController>();

        if (pages == null || pages.Count == 0)
        {
            PopulateFromFallbackPreset();
        }

        if (panelRoot != null) panelRoot.SetActive(false);
        IsOpen = false;

        if (autoShowOnStart)
        {
            bool alreadySeen = onlyAutoShowOnce && PlayerPrefs.GetInt(autoShowPrefsKey, 0) == 1;
            if (!alreadySeen)
            {
                Open(0);
            }
        }
    }

    private void Update()
    {
        if (pauseMenuController != null && pauseMenuController.IsPaused)
            return;

        if (IsOpen && closeOnEscape && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }

        if (toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey))
        {
            if (IsOpen)
            {
                Close();
            }
            else if (!IsBlockedByOtherViews())
            {
                Open(0);
            }
            return;
        }

        if (IsOpen && allowArrowKeyNavigation)
        {
            if (Input.GetKeyDown(KeyCode.RightArrow)) NextPage();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) PreviousPage();
        }
    }

    private bool IsBlockedByOtherViews()
    {
        if (viewManager != null)
        {
            if (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning)
                return true;
            if (viewManager.winPopupPanel != null && viewManager.winPopupPanel.activeInHierarchy)
                return true;
            if (viewManager.losePopupPanel != null && viewManager.losePopupPanel.activeInHierarchy)
                return true;
        }

        if (WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning)
            return true;

        foreach (ElectricBoxCloseupView closeup in FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None))
        {
            if (closeup != null && (closeup.IsActive || closeup.IsTransitioning))
                return true;
        }

        return false;
    }

    public void Open(int startPage = 0)
    {
        if (pages == null || pages.Count == 0)
        {
            PopulateFromFallbackPreset();
        }

        if (!IsOpen && playerController != null)
        {
            canMoveBeforeOpen = playerController.canMove;
        }

        IsOpen = true;
        CurrentPageIndex = Mathf.Clamp(startPage, 0, Mathf.Max(0, pages.Count - 1));

        if (onlyAutoShowOnce)
        {
            PlayerPrefs.SetInt(autoShowPrefsKey, 1);
            PlayerPrefs.Save();
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }

        RefreshPageUI();
        ApplyCursorAndMovement(open: true);
        PlayOpenAnimation();
        onOpened?.Invoke();
    }

    public void Close(bool immediate = false)
    {
        if (!IsOpen) return;

        IsOpen = false;
        LastCloseFrame = Time.frameCount;

        ApplyCursorAndMovement(open: false);
        onClosed?.Invoke();

        if (panelRoot == null) return;

        if (immediate || !animateOpenClose || !gameObject.activeInHierarchy)
        {
            panelRoot.transform.DOKill();
            if (panelCanvasGroup != null) panelCanvasGroup.DOKill();
            panelRoot.SetActive(false);
            return;
        }

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.DOKill();
            panelCanvasGroup.DOFade(0f, animDuration * 0.7f).SetUpdate(true);
        }

        panelRoot.transform.DOKill();
        panelRoot.transform.DOScale(panelOriginalScale * 0.92f, animDuration * 0.7f)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (!IsOpen && panelRoot != null)
                {
                    panelRoot.SetActive(false);
                }
            });
    }

    public void NextPage()
    {
        if (!IsOpen || pages == null || pages.Count == 0) return;

        if (CurrentPageIndex < pages.Count - 1)
        {
            CurrentPageIndex++;
            RefreshPageUI();
            onPageChanged?.Invoke();
        }
        else if (closeOnNextAtLastPage)
        {
            Close();
        }
    }

    public void PreviousPage()
    {
        if (!IsOpen || pages == null || pages.Count == 0) return;

        if (CurrentPageIndex > 0)
        {
            CurrentPageIndex--;
            RefreshPageUI();
            onPageChanged?.Invoke();
        }
    }

    public void GoToPage(int index)
    {
        if (!IsOpen || pages == null || pages.Count == 0) return;

        int clamped = Mathf.Clamp(index, 0, pages.Count - 1);
        if (clamped == CurrentPageIndex) return;

        CurrentPageIndex = clamped;
        RefreshPageUI();
        onPageChanged?.Invoke();
    }

    private void RefreshPageUI()
    {
        if (pages == null || pages.Count == 0) return;

        TutorialPageEntry page = pages[CurrentPageIndex];
        if (titleText != null) titleText.text = page.pageTitle;
        if (bodyText != null) bodyText.text = page.pageBody;

        if (pageIndicatorText != null)
        {
            string suffix = !string.IsNullOrEmpty(page.tabLabel) ? $" — {page.tabLabel}" : "";
            pageIndicatorText.text = $"{CurrentPageIndex + 1} / {pages.Count}{suffix}";
        }

        if (illustrationImage != null)
        {
            bool hasSprite = page.pageImage != null;
            illustrationImage.gameObject.SetActive(hasSprite);
            if (hasSprite) illustrationImage.sprite = page.pageImage;
        }

        bool isFirst = CurrentPageIndex <= 0;
        bool isLast = CurrentPageIndex >= pages.Count - 1;

        if (prevButton != null)
        {
            prevButton.interactable = !isFirst;
            if (pages.Count <= 1) prevButton.gameObject.SetActive(false);
            else prevButton.gameObject.SetActive(true);
        }

        if (nextButton != null)
        {
            nextButton.interactable = !isLast || closeOnNextAtLastPage;
        }

        if (nextButtonLabel != null)
        {
            nextButtonLabel.text = (isLast && closeOnNextAtLastPage) ? finishLabel : nextLabel;
        }
    }

    private void ApplyCursorAndMovement(bool open)
    {
        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
            return;
        }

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

    private void PlayOpenAnimation()
    {
        if (panelRoot == null) return;

        if (!animateOpenClose)
        {
            panelRoot.transform.localScale = panelOriginalScale;
            if (panelCanvasGroup != null) panelCanvasGroup.alpha = 1f;
            return;
        }

        panelRoot.transform.DOKill();
        panelRoot.transform.localScale = panelOriginalScale * 0.9f;
        panelRoot.transform.DOScale(panelOriginalScale, animDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.DOKill();
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.DOFade(1f, animDuration * 0.85f).SetUpdate(true);
        }
    }

    private void PopulateFromFallbackPreset()
    {
        switch (fallbackPreset)
        {
            case DefaultPreset.ProtoV4:
                pages = TutorialPresetFactory.CreateProtoV4Pages();
                break;
            case DefaultPreset.Level2Intro:
                pages = TutorialPresetFactory.CreateLevel2IntroPages();
                break;
        }
    }

    [ContextMenu("Load Proto_v4 Default Pages")]
    public void LoadProtoV4DefaultPages()
    {
        fallbackPreset = DefaultPreset.ProtoV4;
        pages = TutorialPresetFactory.CreateProtoV4Pages();
    }

    [ContextMenu("Load Level 2 Intro Default Pages")]
    public void LoadLevel2IntroDefaultPages()
    {
        fallbackPreset = DefaultPreset.Level2Intro;
        pages = TutorialPresetFactory.CreateLevel2IntroPages();
    }
}
