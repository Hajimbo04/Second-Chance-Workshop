using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Attach to the clickable 3D tutorial device (phone / handheld) sitting on the Workbench.
/// When clicked in Workbench View, smoothly flies to the player's camera view via DOTween
/// and displays a multi-page World-Space Canvas tutorial on the device screen.
/// Runs at execution order -30 (before WorkbenchToolController -20 and ItemPickupController -10).
/// </summary>
[DefaultExecutionOrder(-30)]
public class WorkbenchTutorialDevice : MonoBehaviour
{
    public static WorkbenchTutorialDevice Instance { get; private set; }

    [Header("Auto-Open Behavior")]
    [Tooltip("If true, the phone automatically flies up the first time the player enters Workbench View. Default is OFF.")]
    public bool autoOpenOnFirstWorkbenchEntry = false;
    [Tooltip("If true, remembers auto-open across sessions via PlayerPrefs. If false, only once per play session.")]
    public bool persistAutoOpenWithPlayerPrefs = true;
    public string firstEntryPrefsKey = "WorkbenchTutorialDevice_Seen";

    [Header("Controls")]
    [Tooltip("Allow pressing Escape to put the phone back down before opening Pause Menu.")]
    public bool closeOnEscape = true;
    [Tooltip("Allow pressing Space to put the phone back down.")]
    public bool closeOnSpace = true;
    [Tooltip("Allow Left/Right Arrow keys to flip pages while viewing the phone.")]
    public bool allowArrowKeyNavigation = true;

    [Header("Fly-To-View Pose")]
    [Tooltip("Recommended: Empty child Transform under WorkbenchCamera where the phone should fly to.")]
    public Transform viewAnchor;
    [Tooltip("Used only if View Anchor is unassigned: local position relative to WorkbenchCamera.")]
    public Vector3 fallbackCameraLocalPosition = new Vector3(0f, -0.02f, 0.35f);
    [Tooltip("Used only if View Anchor is unassigned: local Euler rotation relative to WorkbenchCamera.")]
    public Vector3 fallbackCameraLocalEuler = new Vector3(0f, 180f, 0f);
    [Tooltip("Optional uniform scale multiplier while held in front of the camera (1 = keep original scale).")]
    public float viewScaleMultiplier = 1f;
    public float flyDuration = 0.35f;
    public Ease flyInEase = Ease.OutCubic;
    public Ease flyOutEase = Ease.InOutCubic;

    [Header("World-Space Canvas UI (Mounted on Phone Screen)")]
    [Tooltip("World-Space Canvas on the phone screen. Its Event Camera is auto-assigned to WorkbenchCamera.")]
    public Canvas phoneWorldCanvas;
    [Tooltip("Root panel inside the World-Space Canvas to show/fade when viewing the phone. Defaults to phoneWorldCanvas.")]
    public GameObject screenUIRoot;
    [Tooltip("Optional CanvasGroup on screenUIRoot for smooth fade-in/out.")]
    public CanvasGroup screenCanvasGroup;
    [Tooltip("If true, the screen stays visible on the desk (non-interactable). If false, screen UI hides while docked.")]
    public bool keepScreenVisibleOnDesk = false;
    public float screenFadeDuration = 0.2f;

    [Header("Tutorial Page Content")]
    public List<TutorialPageEntry> pages = new List<TutorialPageEntry>();
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public TMP_Text pageIndicatorText;
    [Tooltip("Optional Image component for per-page screenshots/icons.")]
    public Image illustrationImage;

    [Header("Page Navigation Buttons (On World-Space Canvas)")]
    public Button prevButton;
    public Button nextButton;
    public Button closeButton;
    [Tooltip("Optional direct page-jump buttons (Button 0 -> Page 1, Button 1 -> Page 2, etc.).")]
    public Button[] pageShortcutButtons;

    [Header("Visual Affordance (Optional)")]
    [Tooltip("Optional '?' icon or notification dot on the phone that hides after the player opens it once.")]
    public GameObject notificationIndicator;
    [Tooltip("Optional subtle scale punch when hovering over the docked phone in Workbench View.")]
    public bool enableHoverScale = true;
    public float hoverScaleMultiplier = 1.05f;
    public float hoverScaleSpeed = 12f;

    [Header("Dependencies (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    public PauseMenuController pauseMenuController;

    [Header("Events (Audio / VFX Hooks)")]
    public UnityEvent onOpened;
    public UnityEvent onClosed;
    public UnityEvent onPageChanged;

    public bool IsOpen { get; private set; }
    public bool IsTransitioning { get; private set; }
    public bool IsOpenOrTransitioning => IsOpen || IsTransitioning;
    public int CurrentPageIndex { get; private set; }
    public int LastActionFrame { get; private set; } = -1;
    public int LastCloseFrame { get; private set; } = -1;

    private Transform dockParent;
    private Vector3 dockWorldPos;
    private Quaternion dockWorldRot;
    private Vector3 dockLocalScale;
    private Collider[] deviceColliders;
    private GraphicRaycaster[] phoneRaycasters;
    private bool hasOpenedThisSession = false;
    private bool wasInWorkshopMode = false;
    private bool isHoveredOnDesk = false;
    private Sequence flySequence;

    private void Reset()
    {
        if (pages == null || pages.Count == 0)
        {
            pages = TutorialPresetFactory.CreateWorkbenchPhonePages();
        }
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;

        deviceColliders = GetComponentsInChildren<Collider>(true);

        if (phoneWorldCanvas == null)
        {
            phoneWorldCanvas = GetComponentInChildren<Canvas>(true);
        }
        phoneRaycasters = GetComponentsInChildren<GraphicRaycaster>(true);
        if (screenUIRoot == null && phoneWorldCanvas != null)
        {
            screenUIRoot = phoneWorldCanvas.gameObject;
        }
        if (screenCanvasGroup == null && screenUIRoot != null)
        {
            screenCanvasGroup = screenUIRoot.GetComponent<CanvasGroup>();
        }

        if (prevButton != null) prevButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);
        if (closeButton != null) closeButton.onClick.AddListener(() => Close());

        if (pageShortcutButtons != null)
        {
            for (int i = 0; i < pageShortcutButtons.Length; i++)
            {
                if (pageShortcutButtons[i] == null) continue;
                int capturedIndex = i;
                pageShortcutButtons[i].onClick.AddListener(() => GoToPage(capturedIndex));
            }
        }
    }

    private void OnDestroy()
    {
        flySequence?.Kill();
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (pauseMenuController == null) pauseMenuController = FindFirstObjectByType<PauseMenuController>();

        if (pages == null || pages.Count == 0)
        {
            pages = TutorialPresetFactory.CreateWorkbenchPhonePages();
        }

        CaptureDockPose();
        AssignWorldCanvasCamera();
        RefreshPageUI();
        SetScreenInteractable(false, immediate: true);
    }

    public void CaptureDockPose()
    {
        dockParent = transform.parent;
        dockWorldPos = transform.position;
        dockWorldRot = transform.rotation;
        dockLocalScale = transform.localScale;
    }

    private Camera GetWorkbenchCamera()
    {
        if (viewManager != null && viewManager.workbenchCamera != null)
            return viewManager.workbenchCamera;
        return Camera.main;
    }

    private void AssignWorldCanvasCamera()
    {
        if (phoneWorldCanvas == null) return;
        Camera cam = GetWorkbenchCamera();
        if (cam != null)
        {
            phoneWorldCanvas.worldCamera = cam;
        }
    }

    private void Update()
    {
        if (pauseMenuController != null && pauseMenuController.IsPaused)
            return;

        bool inWorkshop = viewManager != null && viewManager.IsInWorkshopMode && !viewManager.IsTransitioning;

        if (!inWorkshop)
        {
            if (IsOpenOrTransitioning)
            {
                Close(instant: true);
            }
            if (isHoveredOnDesk)
            {
                isHoveredOnDesk = false;
                transform.localScale = dockLocalScale;
            }
            wasInWorkshopMode = false;
            return;
        }

        // First frame entering Workbench View
        if (!wasInWorkshopMode)
        {
            wasInWorkshopMode = true;
            AssignWorldCanvasCamera();

            if (autoOpenOnFirstWorkbenchEntry && !HasAlreadyAutoOpened())
            {
                Open(0);
                return;
            }
        }

        if (IsOpen && !IsTransitioning)
        {
            if (closeOnEscape && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }
            if (closeOnSpace && Input.GetKeyDown(KeyCode.Space))
            {
                Close();
                return;
            }
            if (allowArrowKeyNavigation)
            {
                if (Input.GetKeyDown(KeyCode.RightArrow)) NextPage();
                else if (Input.GetKeyDown(KeyCode.LeftArrow)) PreviousPage();
            }
            return;
        }

        if (IsTransitioning) return;

        // Hover & click detection on the docked 3D phone
        UpdateHoverAndClick();
    }

    private bool HasAlreadyAutoOpened()
    {
        if (hasOpenedThisSession) return true;
        if (persistAutoOpenWithPlayerPrefs && PlayerPrefs.GetInt(firstEntryPrefsKey, 0) == 1) return true;
        return false;
    }

    private void UpdateHoverAndClick()
    {
        Camera cam = GetWorkbenchCamera();
        if (cam == null || !cam.isActiveAndEnabled) return;

        bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool hitThisDevice = !pointerOverUI && RaycastHitsThisDevice(cam);

        isHoveredOnDesk = hitThisDevice;

        if (enableHoverScale)
        {
            Vector3 targetScale = isHoveredOnDesk ? dockLocalScale * hoverScaleMultiplier : dockLocalScale;
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * hoverScaleSpeed);
        }

        if (hitThisDevice && Input.GetMouseButtonDown(0))
        {
            Open(CurrentPageIndex);
        }
    }

    private bool RaycastHitsThisDevice(Camera cam)
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (hits == null || hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
                return true;
            // Stop at the first non-trigger solid collider in front of the phone
            if (!hit.collider.isTrigger)
                return false;
        }
        return false;
    }

    public void Open(int pageIndex = 0)
    {
        if (IsOpenOrTransitioning) return;

        // Put down any held 3D workbench tool cleanly so it doesn't float over the phone
        if (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HasHeldTool)
        {
            WorkbenchToolController.Instance.PutDownCurrentTool(instant: false, suppressFrameStamp: true);
        }

        // Put down any currently inspected job/donor item cleanly so it returns to the workbench
        ItemPickupController[] allItems = FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None);
        foreach (ItemPickupController item in allItems)
        {
            if (item != null && item.isPickedUp)
            {
                if (item.isToolModeActive)
                {
                    ToolManager tm = FindFirstObjectByType<ToolManager>();
                    if (tm != null && tm.isToolModeActive) tm.UnequipTool();
                    item.SetToolModeState(false);
                }
                item.TryPutDownItem();
            }
        }

        CaptureDockPose();
        AssignWorldCanvasCamera();

        IsOpen = true;
        IsTransitioning = true;
        LastActionFrame = Time.frameCount;
        isHoveredOnDesk = false;
        hasOpenedThisSession = true;

        if (persistAutoOpenWithPlayerPrefs)
        {
            PlayerPrefs.SetInt(firstEntryPrefsKey, 1);
            PlayerPrefs.Save();
        }
        if (notificationIndicator != null)
        {
            notificationIndicator.SetActive(false);
        }

        // Disable 3D colliders while flying/open so they never block World-Space Canvas button clicks
        SetDeviceCollidersEnabled(false);

        CurrentPageIndex = Mathf.Clamp(pageIndex, 0, Mathf.Max(0, pages.Count - 1));
        RefreshPageUI();

        ComputeTargetViewPose(out Vector3 targetPos, out Quaternion targetRot, out Vector3 targetScale);

        flySequence?.Kill();
        transform.SetParent(null, true);

        flySequence = DOTween.Sequence().SetUpdate(true);
        flySequence.Join(transform.DOMove(targetPos, flyDuration).SetEase(flyInEase));
        flySequence.Join(transform.DORotateQuaternion(targetRot, flyDuration).SetEase(flyInEase));
        flySequence.Join(transform.DOScale(targetScale, flyDuration).SetEase(flyInEase));
        flySequence.OnComplete(() =>
        {
            IsTransitioning = false;
            SetScreenInteractable(true, immediate: false);
        });

        onOpened?.Invoke();
    }

    public void Close(bool instant = false)
    {
        if (!IsOpen && !IsTransitioning) return;

        IsOpen = false;
        LastActionFrame = Time.frameCount;
        LastCloseFrame = Time.frameCount;

        SetScreenInteractable(false, immediate: instant);
        onClosed?.Invoke();

        flySequence?.Kill();

        if (instant || !gameObject.activeInHierarchy || flyDuration <= 0.01f)
        {
            SnapToDockImmediate();
            return;
        }

        IsTransitioning = true;
        flySequence = DOTween.Sequence().SetUpdate(true);
        flySequence.Join(transform.DOMove(dockWorldPos, flyDuration).SetEase(flyOutEase));
        flySequence.Join(transform.DORotateQuaternion(dockWorldRot, flyDuration).SetEase(flyOutEase));
        flySequence.Join(transform.DOScale(dockLocalScale, flyDuration).SetEase(flyOutEase));
        flySequence.OnComplete(SnapToDockImmediate);
    }

    private void SnapToDockImmediate()
    {
        IsTransitioning = false;
        transform.SetParent(dockParent, true);
        transform.SetPositionAndRotation(dockWorldPos, dockWorldRot);
        transform.localScale = dockLocalScale;
        SetDeviceCollidersEnabled(true);
    }

    private void ComputeTargetViewPose(out Vector3 targetPos, out Quaternion targetRot, out Vector3 targetScale)
    {
        targetScale = dockLocalScale * Mathf.Max(0.01f, viewScaleMultiplier);

        if (viewAnchor != null)
        {
            targetPos = viewAnchor.position;
            targetRot = viewAnchor.rotation;
            return;
        }

        Camera cam = GetWorkbenchCamera();
        if (cam != null)
        {
            targetPos = cam.transform.TransformPoint(fallbackCameraLocalPosition);
            targetRot = cam.transform.rotation * Quaternion.Euler(fallbackCameraLocalEuler);
        }
        else
        {
            targetPos = dockWorldPos;
            targetRot = dockWorldRot;
        }
    }

    private void SetDeviceCollidersEnabled(bool enabled)
    {
        if (deviceColliders == null) return;
        foreach (Collider col in deviceColliders)
        {
            if (col != null) col.enabled = enabled;
        }
    }

    private void SetScreenInteractable(bool active, bool immediate)
    {
        if (phoneRaycasters != null)
        {
            for (int i = 0; i < phoneRaycasters.Length; i++)
            {
                if (phoneRaycasters[i] != null) phoneRaycasters[i].enabled = active;
            }
        }

        if (screenUIRoot == null) return;

        if (active)
        {
            screenUIRoot.SetActive(true);
            if (screenCanvasGroup != null)
            {
                screenCanvasGroup.DOKill();
                screenCanvasGroup.interactable = true;
                screenCanvasGroup.blocksRaycasts = true;
                if (immediate)
                {
                    screenCanvasGroup.alpha = 1f;
                }
                else
                {
                    screenCanvasGroup.alpha = 0f;
                    screenCanvasGroup.DOFade(1f, screenFadeDuration).SetUpdate(true);
                }
            }
        }
        else
        {
            if (screenCanvasGroup != null)
            {
                screenCanvasGroup.DOKill();
                screenCanvasGroup.interactable = false;
                screenCanvasGroup.blocksRaycasts = false;

                if (keepScreenVisibleOnDesk)
                {
                    screenCanvasGroup.alpha = 1f;
                    screenUIRoot.SetActive(true);
                }
                else if (immediate || !gameObject.activeInHierarchy)
                {
                    screenCanvasGroup.alpha = 0f;
                    screenUIRoot.SetActive(false);
                }
                else
                {
                    screenCanvasGroup.DOFade(0f, screenFadeDuration * 0.7f)
                        .SetUpdate(true)
                        .OnComplete(() =>
                        {
                            if (!IsOpen && !keepScreenVisibleOnDesk && screenUIRoot != null)
                            {
                                screenUIRoot.SetActive(false);
                            }
                        });
                }
            }
            else if (!keepScreenVisibleOnDesk)
            {
                screenUIRoot.SetActive(false);
            }
        }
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

        if (prevButton != null) prevButton.interactable = CurrentPageIndex > 0;
        if (nextButton != null) nextButton.interactable = CurrentPageIndex < pages.Count - 1;
    }

    [ContextMenu("Load Workbench Phone Default Pages")]
    public void LoadWorkbenchDefaultPages()
    {
        pages = TutorialPresetFactory.CreateWorkbenchPhonePages();
    }
}
