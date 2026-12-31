using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using DG.Tweening;

public class PauseMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pauseMenuPanel;
    [SerializeField] private GameObject saveSlotPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Confirmation Popup")]
    [SerializeField] private GameObject confirmationPanel;
    [SerializeField] private TMP_Text confirmationPromptText;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    [Header("Pause Menu Panel Buttons")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button retryDayButton;
    [Tooltip("If Retry Day Button is unassigned, automatically create a matching sibling button below Resume.")]
    [SerializeField] private bool autoCreateRetryButtonIfMissing = true;
    [SerializeField] private Button saveSlotButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;

    [Header("Save Slot Panel - Enhanced Slots")]
    [Tooltip("Configure save slots with buttons, info texts, and delete buttons.")]
    [SerializeField] private SaveSlotUIItem[] saveSlots;

    [Header("Save Slot Panel Buttons (Legacy / Fallback)")]
    [SerializeField] private Button[] saveSlotButtons;
    [SerializeField] private Button saveSlotReturnButton;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsReturnButton;
    [Tooltip("Optional reference to the AudioSettingsUI component. Auto-located if unassigned.")]
    [SerializeField] private AudioSettingsUI audioSettingsUI;
    [Tooltip("Checkbox to toggle between FMOD Audio (checked) and Unity Native Audio (unchecked).")]
    [SerializeField] private Toggle useFmodAudioToggle;

    [Header("Dependencies")]
    [SerializeField] private SaveManager saveManager;
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private WorkshopViewManager viewManager;

    [Header("Settings")]
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
    [SerializeField] private string mainMenuSceneName = "Main_Menu";

    [Header("Cyberpunk Hand & Hologram Animation")]
    [Tooltip("GameObject for the player right hand, kept active during gameplay and reused for the pause menu.")]
    [SerializeField] private GameObject PlayerHand;
    [Tooltip("Transform of the player right hand/watch model.")]
    [SerializeField] private Transform handTransform;

    [Header("Gameplay Hand Pose (Default)")]
    [Tooltip("If true, captures handTransform's initial localPosition and localEulerAngles on Start() as the default gameplay pose.")]
    [SerializeField] private bool useInitialTransformAsGameplayPose = true;
    [Tooltip("Default local position during gameplay (used when useInitialTransformAsGameplayPose is false).")]
    [SerializeField] private Vector3 gameplayLocalPosition;
    [Tooltip("Default local Euler rotation during gameplay (used when useInitialTransformAsGameplayPose is false).")]
    [SerializeField] private Vector3 gameplayLocalEulerAngles;

    [Header("Pause Hand Pose")]
    [Tooltip("Local Euler rotation of the right hand when raised for the pause menu.")]
    [SerializeField] private Vector3 pauseLocalEulerAngles;
    [Tooltip("Optional: override local X and Z when raised for the pause menu. If false, keeps gameplay local X and Z.")]
    [SerializeField] private bool overridePauseLocalXZ = false;
    [SerializeField] private float pauseLocalX = 0f;
    [SerializeField] private float pauseLocalZ = 0f;
    [SerializeField] private float handHiddenLocalY = -1.006f;
    [SerializeField] private float handRaisedLocalY = -0.788f;
    [Tooltip("Duration for the hand to dip down before swapping pose.")]
    [SerializeField] private float handDipDuration = 0.15f;
    [Tooltip("Duration for the hand to raise up into the target pose.")]
    [SerializeField] private float handAnimDuration = 0.3f;

    [Tooltip("Transform of the pause canvas/panel to animate like a hologram popup. Defaults to pauseMenuPanel if unassigned.")]
    [SerializeField] private Transform hologramTransform;
    [Tooltip("Optional CanvasGroup on the pause canvas/panel for hologram fade-in/out.")]
    [SerializeField] private CanvasGroup hologramCanvasGroup;
    [SerializeField] private float hologramAnimDuration = 0.25f;

    public const int AutoSaveSlot = 0;

    private bool isPaused;
    public bool IsPaused => isPaused;
    private bool canMoveBeforePause = true;
    private System.Action pendingConfirmationAction;
    private GameObject panelBeforeConfirmation;
    private Vector3 hologramOriginalScale = Vector3.one;
    private Sequence handSequence;
    private ElectricBoxCloseupView[] electricBoxCloseupViews;
    private bool wasInCloseupView;

    private void Awake()
    {
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        EnsureAndWireRetryButton();
        if (saveSlotButton != null) saveSlotButton.onClick.AddListener(OnOpenSaveSlotPanel);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);

        if (saveSlots != null && saveSlots.Length > 0)
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                if (saveSlots[i] == null) continue;
                int slot = i + 1;

                if (saveSlots[i].mainButton != null)
                {
                    saveSlots[i].mainButton.onClick.AddListener(() => OnSaveSlotClicked(slot));
                }

                if (saveSlots[i].deleteButton != null)
                {
                    saveSlots[i].deleteButton.onClick.AddListener(() => PromptDeleteSlot(slot));
                }
            }
        }
        else if (saveSlotButtons != null)
        {
            for (int i = 0; i < saveSlotButtons.Length; i++)
            {
                if (saveSlotButtons[i] == null) continue;
                int slot = i + 1;
                saveSlotButtons[i].onClick.AddListener(() => OnSaveSlotClicked(slot));
            }
        }

        if (saveSlotReturnButton != null) saveSlotReturnButton.onClick.AddListener(() => ShowPanel(pauseMenuPanel));
        if (settingsReturnButton != null) settingsReturnButton.onClick.AddListener(() => ShowPanel(pauseMenuPanel));
        if (audioSettingsUI == null && settingsPanel != null) audioSettingsUI = settingsPanel.GetComponentInChildren<AudioSettingsUI>(true);
        if (useFmodAudioToggle != null) useFmodAudioToggle.onValueChanged.AddListener(OnFmodAudioToggleChanged);

        if (confirmYesButton != null)
        {
            confirmYesButton.onClick.AddListener(() =>
            {
                HideConfirmation();
                pendingConfirmationAction?.Invoke();
                pendingConfirmationAction = null;
            });
        }

        if (confirmNoButton != null)
        {
            confirmNoButton.onClick.AddListener(() =>
            {
                HideConfirmation();
                pendingConfirmationAction = null;
            });
        }
    }

    private void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        electricBoxCloseupViews = FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None);

        if (hologramTransform == null && pauseMenuPanel != null)
        {
            hologramTransform = pauseMenuPanel.transform;
        }

        if (hologramTransform != null)
        {
            hologramOriginalScale = hologramTransform.localScale;
        }

        if (PlayerHand != null)
        {
            PlayerHand.SetActive(true);
        }

        if (handTransform != null)
        {
            if (useInitialTransformAsGameplayPose)
            {
                gameplayLocalPosition = handTransform.localPosition;
                gameplayLocalEulerAngles = handTransform.localEulerAngles;
            }
            else
            {
                handTransform.localPosition = gameplayLocalPosition;
                handTransform.localEulerAngles = gameplayLocalEulerAngles;
            }
        }

        wasInCloseupView = IsInCloseupView();
        if (wasInCloseupView && handTransform != null)
        {
            ApplyGameplayPoseAtHiddenY();
        }

        HideConfirmation();
        SetPausedState(false, immediate: true);
    }

    private void Update()
    {
        if (!isPaused)
        {
            UpdateCloseupHandVisibility();
        }
#if UNITY_EDITOR
        else if (handTransform != null && (handSequence == null || !handSequence.IsActive() || !handSequence.IsPlaying()))
        {
            ApplyPausePoseAtRaisedY();
        }
#endif

        if (!Input.GetKeyDown(pauseKey)) return;

        if (!isPaused)
        {
            if (viewManager != null && ((viewManager.winPopupPanel != null && viewManager.winPopupPanel.activeInHierarchy) || (viewManager.losePopupPanel != null && viewManager.losePopupPanel.activeInHierarchy)))
            {
                return;
            }

            if (TutorialPopupUI.Instance != null && (TutorialPopupUI.Instance.IsOpen || TutorialPopupUI.Instance.LastCloseFrame == Time.frameCount))
            {
                if (TutorialPopupUI.Instance.IsOpen) TutorialPopupUI.Instance.Close();
                return;
            }

            if (WorkbenchTutorialDevice.Instance != null && (WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning || WorkbenchTutorialDevice.Instance.LastCloseFrame == Time.frameCount))
            {
                if (WorkbenchTutorialDevice.Instance.IsOpen) WorkbenchTutorialDevice.Instance.Close();
                return;
            }

            if (ShopDeliveryPopupUI.Instance != null && (ShopDeliveryPopupUI.Instance.IsEcoDetailsOpen || ShopDeliveryPopupUI.Instance.LastEcoDetailsCloseFrame == Time.frameCount))
            {
                if (ShopDeliveryPopupUI.Instance.IsEcoDetailsOpen) ShopDeliveryPopupUI.Instance.CloseEcoDetails();
                return;
            }

            if (PaintColorWheelUI.Instance != null && (PaintColorWheelUI.Instance.IsOpen || PaintColorWheelUI.Instance.LastCloseFrame == Time.frameCount))
            {
                if (PaintColorWheelUI.Instance.IsOpen) PaintColorWheelUI.Instance.Close();
                return;
            }

            if (viewManager != null && viewManager.LastComputerExitFrame == Time.frameCount)
            {
                return;
            }

            if (viewManager != null && viewManager.IsInComputerMode)
            {
                ComputerOSController os = FindFirstObjectByType<ComputerOSController>();
                if (os != null) os.CloseAndExitComputer();
                else viewManager.ExitComputerMode();
                return;
            }

            foreach (ElectricBoxCloseupView closeupView in FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None))
            {
                if (closeupView != null && closeupView.IsActive)
                {
                    closeupView.ExitView();
                    return;
                }
            }

            Pause();
        }
        else if (confirmationPanel != null && confirmationPanel.activeSelf)
        {
            HideConfirmation();
        }
        else if (pauseMenuPanel != null && pauseMenuPanel.activeSelf)
        {
            Resume();
        }
        else
        {
            ShowPanel(pauseMenuPanel);
        }
    }

    public void Pause()
    {
        SetPausedState(true);
    }

    public void Resume()
    {
        SetPausedState(false);

        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void SetPausedState(bool paused, bool immediate = false)
    {
        if (paused && !isPaused && playerController != null)
            canMoveBeforePause = playerController.canMove;

        isPaused = paused;
        Time.timeScale = paused ? 0f : 1f;

        if (PlayerHand != null && !PlayerHand.activeSelf)
        {
            PlayerHand.SetActive(true);
        }

        if (playerController != null)
        {
            playerController.canMove = paused ? false : canMoveBeforePause;
            playerController.LockCursor(!paused);
        }
        else
        {
            Cursor.visible = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        }

        if (paused)
        {
            if (hologramTransform != null && hologramTransform != transform && !hologramTransform.gameObject.activeSelf)
            {
                hologramTransform.gameObject.SetActive(true);
            }
            HideConfirmation();
            ShowPanel(pauseMenuPanel);
            PlayOpenAnimations();
        }
        else
        {
            HideConfirmation();
            if (immediate)
            {
                HideAllPanels();
            }
            else
            {
                PlayCloseAnimations();
            }
        }
    }

    private void OnOpenSaveSlotPanel()
    {
        RefreshSlotDisplays();
        ShowPanel(saveSlotPanel);
    }

    private void OnSaveSlotClicked(int slot)
    {
        if (SaveManager.HasSaveFile(slot))
        {
            ShowConfirmation(
                $"Save Slot {slot} already contains saved data.\nDo you want to overwrite it?",
                () => SaveToSlot(slot)
            );
        }
        else
        {
            SaveToSlot(slot);
        }
    }

    private void PromptDeleteSlot(int slot)
    {
        ShowConfirmation(
            $"Are you sure you want to delete Save Slot {slot}?\nThis action cannot be undone.",
            () =>
            {
                SaveManager.DeleteSlot(slot);
                RefreshSlotDisplays();
            }
        );
    }

    private void SaveToSlot(int slot)
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        
        if (saveManager != null) 
        {
            saveManager.SaveGame(slot);
            Debug.Log($"[PauseMenu] Manually saved game to slot {slot}.");
            RefreshSlotDisplays();
            ShowPanel(pauseMenuPanel);
        }
    }

    public void RefreshSlotDisplays()
    {
        if (saveSlots != null && saveSlots.Length > 0)
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                var slotItem = saveSlots[i];
                if (slotItem == null) continue;

                int slot = i + 1;
                bool hasSave = SaveManager.HasSaveFile(slot);

                if (hasSave)
                {
                    WorkshopSaveData data = SaveManager.GetSlotData(slot);
                    int day = data != null ? Mathf.Max(1, data.currentDay) : 1;
                    int cash = data != null ? data.playerCash : 0;

                    if (slotItem.slotTitleText != null) slotItem.slotTitleText.text = $"Slot {slot} — Day {day}";
                    if (slotItem.slotDayText != null) slotItem.slotDayText.text = $"Cash: ${cash}";
                    if (slotItem.slotCashText != null) slotItem.slotCashText.text = "SAVE";
                    if (slotItem.infoText != null)
                    {
                        slotItem.infoText.text = $"Slot {slot} — Day {day} · ${cash}";
                    }

                    if (slotItem.deleteButton != null)
                    {
                        slotItem.deleteButton.interactable = true;
                        CanvasGroup delCg = slotItem.deleteButton.GetComponent<CanvasGroup>();
                        if (delCg != null) delCg.alpha = 1f;
                    }
                }
                else
                {
                    if (slotItem.slotTitleText != null) slotItem.slotTitleText.text = $"Slot {slot} — Empty";
                    if (slotItem.slotDayText != null) slotItem.slotDayText.text = "Click to save here";
                    if (slotItem.slotCashText != null) slotItem.slotCashText.text = "";
                    if (slotItem.infoText != null)
                    {
                        slotItem.infoText.text = $"Slot {slot} — Empty";
                    }

                    if (slotItem.deleteButton != null)
                    {
                        slotItem.deleteButton.interactable = false;
                        CanvasGroup delCg = slotItem.deleteButton.GetComponent<CanvasGroup>();
                        if (delCg != null) delCg.alpha = 0.35f;
                    }
                }
            }
        }
    }

    private void ShowConfirmation(string prompt, System.Action onConfirm)
    {
        pendingConfirmationAction = onConfirm;

        if (confirmationPromptText != null)
        {
            confirmationPromptText.text = prompt;
        }

        if (confirmationPanel != null)
        {
            panelBeforeConfirmation = (saveSlotPanel != null && saveSlotPanel.activeSelf)
                ? saveSlotPanel
                : pauseMenuPanel;
            if (saveSlotPanel != null) saveSlotPanel.SetActive(false);
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
            confirmationPanel.SetActive(true);
        }
        else
        {
            onConfirm?.Invoke();
        }
    }

    private void HideConfirmation()
    {
        if (confirmationPanel != null && confirmationPanel.activeSelf)
        {
            confirmationPanel.SetActive(false);
            GameObject returnPanel = panelBeforeConfirmation != null ? panelBeforeConfirmation : saveSlotPanel;
            if (returnPanel != null) returnPanel.SetActive(true);
            panelBeforeConfirmation = null;
        }
    }

    private void EnsureAndWireRetryButton()
    {
        if (retryDayButton == null && autoCreateRetryButtonIfMissing && resumeButton != null)
        {
            Transform parent = resumeButton.transform.parent;
            if (parent != null)
            {
                GameObject clone = Instantiate(resumeButton.gameObject, parent);
                clone.name = "RetryDayButton";
                clone.transform.SetSiblingIndex(resumeButton.transform.GetSiblingIndex() + 1);
                retryDayButton = clone.GetComponent<Button>();
                if (retryDayButton != null)
                {
                    retryDayButton.onClick.RemoveAllListeners();
                    TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
                    if (label != null) label.text = "Retry Day";
                }
            }
        }

        if (retryDayButton != null)
        {
            retryDayButton.onClick.AddListener(OnRetryDayClicked);
        }
    }

    private void OnRetryDayClicked()
    {
        ShowConfirmation(
            "Retry current day from the beginning?\nUnsaved progress from this shift will be reset.",
            ExecuteRetryDay
        );
    }

    private void ExecuteRetryDay()
    {
        Time.timeScale = 1f;
        ShiftTimerManager timer = ShiftTimerManager.Instance != null
            ? ShiftTimerManager.Instance
            : FindFirstObjectByType<ShiftTimerManager>();
        if (timer != null)
        {
            timer.RetryCurrentDay();
        }
    }

    private void OnMainMenuClicked()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        
        if (saveManager != null)
        {
            saveManager.SaveGame();  
        }
        
        Time.timeScale = 1f;        
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OnExitClicked()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnEnable()
    {
        AudioManager.OnAudioBackendChanged += OnAudioBackendChanged;
        RefreshFmodToggle();
    }

    private void OnDisable()
    {
        AudioManager.OnAudioBackendChanged -= OnAudioBackendChanged;
    }

    private void OnSettingsClicked()
    {
        ShowPanel(settingsPanel);
        if (audioSettingsUI != null) audioSettingsUI.RefreshUI();
        RefreshFmodToggle();
    }

    private void OnFmodAudioToggleChanged(bool useFmod)
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SetAudioBackend(useFmod ? AudioBackend.FMOD : AudioBackend.UnityNative);
    }

    private void OnAudioBackendChanged(AudioBackend backend)
    {
        RefreshFmodToggle();
    }

    private void RefreshFmodToggle()
    {
        if (useFmodAudioToggle == null || AudioManager.Instance == null) return;
        useFmodAudioToggle.SetIsOnWithoutNotify(AudioManager.Instance.CurrentBackend == AudioBackend.FMOD);
    }

    private void OnDestroy()
    {
        KillHandTweens();
    }

    private void KillHandTweens()
    {
        if (handSequence != null && handSequence.IsActive())
        {
            handSequence.Kill();
        }
        handSequence = null;

        if (handTransform != null)
        {
            handTransform.DOKill();
        }
    }

    private void ApplyPausePoseAtHiddenY()
    {
        if (handTransform == null) return;
        float targetX = overridePauseLocalXZ ? pauseLocalX : gameplayLocalPosition.x;
        float targetZ = overridePauseLocalXZ ? pauseLocalZ : gameplayLocalPosition.z;
        handTransform.localPosition = new Vector3(targetX, handHiddenLocalY, targetZ);
        handTransform.localEulerAngles = pauseLocalEulerAngles;
    }

    private void ApplyPausePoseAtRaisedY()
    {
        if (handTransform == null) return;
        float targetX = overridePauseLocalXZ ? pauseLocalX : gameplayLocalPosition.x;
        float targetZ = overridePauseLocalXZ ? pauseLocalZ : gameplayLocalPosition.z;
        handTransform.localPosition = new Vector3(targetX, handRaisedLocalY, targetZ);
        handTransform.localEulerAngles = pauseLocalEulerAngles;
    }

    private void ApplyGameplayPoseAtHiddenY()
    {
        if (handTransform == null) return;
        handTransform.localPosition = new Vector3(gameplayLocalPosition.x, handHiddenLocalY, gameplayLocalPosition.z);
        handTransform.localEulerAngles = gameplayLocalEulerAngles;
    }

    [ContextMenu("Hand Pose/Copy Hand's Current Pose -> Gameplay Pose")]
    private void CopyCurrentPoseToGameplay()
    {
        if (handTransform == null) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Copy Gameplay Hand Pose");
#endif
        useInitialTransformAsGameplayPose = false;
        gameplayLocalPosition = handTransform.localPosition;
        gameplayLocalEulerAngles = handTransform.localEulerAngles;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("Hand Pose/Copy Hand's Current Pose -> Pause Pose")]
    private void CopyCurrentPoseToPause()
    {
        if (handTransform == null) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Copy Pause Hand Pose");
#endif
        overridePauseLocalXZ = true;
        pauseLocalX = handTransform.localPosition.x;
        handRaisedLocalY = handTransform.localPosition.y;
        pauseLocalZ = handTransform.localPosition.z;
        pauseLocalEulerAngles = handTransform.localEulerAngles;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("Hand Pose/Preview Gameplay Pose")]
    private void PreviewGameplayPose()
    {
        if (handTransform == null) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(handTransform, "Preview Gameplay Hand Pose");
#endif
        handTransform.localPosition = gameplayLocalPosition;
        handTransform.localEulerAngles = gameplayLocalEulerAngles;
    }

    [ContextMenu("Hand Pose/Preview Pause Pose")]
    private void PreviewPausePose()
    {
        if (handTransform == null) return;
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(handTransform, "Preview Pause Hand Pose");
#endif
        ApplyPausePoseAtRaisedY();
    }

    private bool IsInCloseupView()
    {
        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
        {
            return true;
        }

        if (electricBoxCloseupViews != null)
        {
            for (int i = 0; i < electricBoxCloseupViews.Length; i++)
            {
                ElectricBoxCloseupView closeup = electricBoxCloseupViews[i];
                if (closeup != null && (closeup.IsActive || closeup.IsTransitioning))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void UpdateCloseupHandVisibility()
    {
        bool inCloseup = IsInCloseupView();
        if (inCloseup == wasInCloseupView) return;

        wasInCloseupView = inCloseup;
        AnimateHandForCloseup(inCloseup);
    }

    private void AnimateHandForCloseup(bool inCloseup)
    {
        if (handTransform == null) return;

        KillHandTweens();
        handSequence = DOTween.Sequence().SetUpdate(true);

        if (inCloseup)
        {
            handSequence.Append(
                handTransform.DOLocalMoveY(handHiddenLocalY, handDipDuration)
                    .SetEase(Ease.InCubic)
            );
        }
        else
        {
            ApplyGameplayPoseAtHiddenY();
            handSequence.Append(
                handTransform.DOLocalMoveY(gameplayLocalPosition.y, handAnimDuration)
                    .SetEase(Ease.OutCubic)
            );
        }
    }

    private void PlayOpenAnimations()
    {
        float hologramDelay = 0f;

        if (handTransform != null)
        {
            KillHandTweens();
            handSequence = DOTween.Sequence().SetUpdate(true);

            bool needsDip = Mathf.Abs(handTransform.localPosition.y - handHiddenLocalY) > 0.005f;
            if (needsDip && handDipDuration > 0f)
            {
                handSequence.Append(
                    handTransform.DOLocalMoveY(handHiddenLocalY, handDipDuration)
                        .SetEase(Ease.InCubic)
                );
                hologramDelay = handDipDuration;
            }

            handSequence.AppendCallback(ApplyPausePoseAtHiddenY);
            handSequence.Append(
                handTransform.DOLocalMoveY(handRaisedLocalY, handAnimDuration)
                    .SetEase(Ease.OutCubic)
            );
        }

        if (hologramTransform != null)
        {
            hologramTransform.DOKill();
            hologramTransform.localScale = new Vector3(hologramOriginalScale.x, hologramOriginalScale.y * 0.05f, hologramOriginalScale.z);
            hologramTransform.DOScale(hologramOriginalScale, hologramAnimDuration)
                .SetDelay(hologramDelay)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }

        if (hologramCanvasGroup != null)
        {
            hologramCanvasGroup.DOKill();
            hologramCanvasGroup.alpha = 0f;
            hologramCanvasGroup.DOFade(1f, hologramAnimDuration * 0.8f)
                .SetDelay(hologramDelay)
                .SetUpdate(true);
        }
    }

    private void PlayCloseAnimations()
    {
        if (handTransform != null)
        {
            KillHandTweens();
            handSequence = DOTween.Sequence().SetUpdate(true);

            bool needsDip = Mathf.Abs(handTransform.localPosition.y - handHiddenLocalY) > 0.005f;
            if (needsDip && handDipDuration > 0f)
            {
                handSequence.Append(
                    handTransform.DOLocalMoveY(handHiddenLocalY, handDipDuration)
                        .SetEase(Ease.InCubic)
                );
            }

            handSequence.AppendCallback(ApplyGameplayPoseAtHiddenY);

            wasInCloseupView = IsInCloseupView();
            if (!wasInCloseupView)
            {
                handSequence.Append(
                    handTransform.DOLocalMoveY(gameplayLocalPosition.y, handAnimDuration)
                        .SetEase(Ease.OutCubic)
                );
            }
        }

        bool anyPanelActive = (pauseMenuPanel != null && pauseMenuPanel.activeSelf) ||
                              (saveSlotPanel != null && saveSlotPanel.activeSelf) ||
                              (settingsPanel != null && settingsPanel.activeSelf);

        if (!anyPanelActive || hologramTransform == null)
        {
            HideAllPanels();
            return;
        }

        if (hologramCanvasGroup != null)
        {
            hologramCanvasGroup.DOKill();
            hologramCanvasGroup.DOFade(0f, hologramAnimDuration * 0.6f)
                .SetUpdate(true);
        }

        hologramTransform.DOKill();
        Vector3 collapsedScale = new Vector3(hologramOriginalScale.x, hologramOriginalScale.y * 0.05f, hologramOriginalScale.z);
        hologramTransform.DOScale(collapsedScale, hologramAnimDuration * 0.7f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(HideAllPanels);
    }

    private void HideAllPanels()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (saveSlotPanel != null) saveSlotPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (hologramCanvasGroup != null)
        {
            hologramCanvasGroup.DOKill();
            hologramCanvasGroup.alpha = 0f;
        }
        if (hologramTransform != null && hologramTransform != transform)
        {
            hologramTransform.DOKill();
            hologramTransform.gameObject.SetActive(false);
        }
    }

    private void ShowPanel(GameObject target)
    {
        HideConfirmation();
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(pauseMenuPanel == target);
        if (saveSlotPanel != null) saveSlotPanel.SetActive(saveSlotPanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
    }
}