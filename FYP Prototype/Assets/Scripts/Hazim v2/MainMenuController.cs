using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[System.Serializable]
public class SaveSlotUIItem
{
    [Tooltip("Primary button to load or save this slot.")]
    public Button mainButton;
    [Tooltip("Optional slot title text (e.g., 'Load Slot 1').")]
    public TMP_Text slotTitleText;
    [Tooltip("Optional slot day/empty subtitle text (e.g., 'Day 2' or 'Empty').")]
    public TMP_Text slotDayText;
    [Tooltip("Optional right-aligned cash text (e.g., '$30').")]
    public TMP_Text slotCashText;
    [Tooltip("Legacy combined text to display slot details.")]
    public TMP_Text infoText;
    [Tooltip("Optional button to delete this save slot.")]
    public Button deleteButton;
}

/// <summary>
/// Handles Main Menu navigation: panel switching, scene loading, and exit.
/// Attach to the Main Canvas (or an empty GameObject) and drag the panels and buttons in the Inspector.
/// Buttons are wired automatically in code, no OnClick setup needed.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;           // "UI Panel"
    [SerializeField] private GameObject loadSavePanel;       // "Load Save Panel"
    [SerializeField] private GameObject settingsPanel;       // "Settings UI Panel"
    [SerializeField] private GameObject levelSelectionPanel; // "Level Selection Panel"

    [Header("Confirmation Popup")]
    [SerializeField] private GameObject confirmationPanel;
    [SerializeField] private TMP_Text confirmationPromptText;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    [Header("Main Panel Buttons")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button playButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;

    [Header("High Score & Last Save Summary (Module 1)")]
    [Tooltip("Optional TMP_Text on Main Menu displaying the player's best day reached.")]
    [SerializeField] private TMP_Text bestDayText;
    [Tooltip("Optional TMP_Text displaying Last Save slot & day (e.g., 'Slot 1 · Day 2').")]
    [SerializeField] private TMP_Text lastSaveMetaText;
    [Tooltip("Optional TMP_Text displaying Last Save cash (e.g., '$30').")]
    [SerializeField] private TMP_Text lastSaveCashText;
    [Tooltip("Allow pressing Escape on sub-panels (Day Select, Load Save, Settings) to return to Main Screen.")]
    [SerializeField] private bool allowEscapeToReturn = true;

    [Header("Level Selection Panel")]
    [SerializeField] private LevelSelectionController levelSelectionController;
    [SerializeField] private Button levelSelectionReturnButton;

    [Header("Load Save Panel - Enhanced Slots")]
    [Tooltip("Optional pill text showing occupied slot count (e.g., '1 / 3').")]
    [SerializeField] private TMP_Text slotCountText;
    [Tooltip("Configure save slots with buttons, info texts, and delete buttons.")]
    [SerializeField] private SaveSlotUIItem[] saveSlots;

    [Header("Load Save Panel Buttons (Legacy / Fallback)")]
    [SerializeField] private Button[] loadSlotButtons;  // Load button 1, 2, 3 (in order)
    [SerializeField] private Button loadReturnButton;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsReturnButton;
    [Tooltip("Optional reference to the AudioSettingsUI component. Auto-located if unassigned.")]
    [SerializeField] private AudioSettingsUI audioSettingsUI;

    [Header("Scenes (V2-L13)")]
    [SerializeField] private string level1SceneName = "Proto_v4";
    [SerializeField] private string level2SceneName = "Proto_v4 1";
    [SerializeField] private string gameSceneName = "Proto_v4";

    private System.Action pendingConfirmationAction;
    private GameObject panelBeforeConfirmation;

    private void Awake()
    {
        if (continueButton != null) continueButton.onClick.AddListener(OnContinueClicked);
        if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGameClicked);
        if (playButton != null && playButton != newGameButton) playButton.onClick.AddListener(OnPlayClicked);
        if (loadButton != null) loadButton.onClick.AddListener(OnLoadClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);

        // Bind enhanced slots if assigned
        if (saveSlots != null && saveSlots.Length > 0)
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                if (saveSlots[i] == null) continue;
                int slot = i + 1;

                if (saveSlots[i].mainButton != null)
                {
                    saveSlots[i].mainButton.onClick.AddListener(() => OnLoadSlotClicked(slot));
                }

                if (saveSlots[i].deleteButton != null)
                {
                    saveSlots[i].deleteButton.onClick.AddListener(() => PromptDeleteSlot(slot));
                }
            }
        }
        else if (loadSlotButtons != null)
        {
            // Fallback to legacy buttons if enhanced slots are not assigned
            for (int i = 0; i < loadSlotButtons.Length; i++)
            {
                if (loadSlotButtons[i] == null) continue;
                int slot = i + 1;
                loadSlotButtons[i].onClick.AddListener(() => OnLoadSlotClicked(slot));
            }
        }

        if (loadReturnButton != null) loadReturnButton.onClick.AddListener(OnReturnClicked);
        if (settingsReturnButton != null) settingsReturnButton.onClick.AddListener(OnReturnClicked);
        if (levelSelectionReturnButton != null) levelSelectionReturnButton.onClick.AddListener(OnReturnClicked);
        if (levelSelectionController == null && levelSelectionPanel != null)
            levelSelectionController = levelSelectionPanel.GetComponentInChildren<LevelSelectionController>(true);
        if (audioSettingsUI == null && settingsPanel != null) audioSettingsUI = settingsPanel.GetComponentInChildren<AudioSettingsUI>(true);

        // Setup confirmation buttons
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
        // Ensure time scale is normal when hitting the main menu
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        HideConfirmation();
        RefreshMainMenuStatus();
        ShowPanel(mainPanel);
    }

    private void Update()
    {
        if (!allowEscapeToReturn || !Input.GetKeyDown(KeyCode.Escape)) return;

        if (confirmationPanel != null && confirmationPanel.activeSelf)
        {
            HideConfirmation();
            pendingConfirmationAction = null;
            return;
        }

        if ((loadSavePanel != null && loadSavePanel.activeSelf) ||
            (settingsPanel != null && settingsPanel.activeSelf) ||
            (levelSelectionPanel != null && levelSelectionPanel.activeSelf))
        {
            OnReturnClicked();
        }
    }

    public void RefreshMainMenuStatus()
    {
        int bestDay = SaveManager.GetBestDayAcrossAllSlots();
        if (bestDayText != null)
        {
            bestDayText.text = bestDay > 0
                ? $"Best Day: <color=#FFB84D>Day {bestDay}</color>"
                : "Best Day: <color=#FFB84D>--</color>";
        }

        int recentSlot = FindMostRecentSaveSlot();
        bool hasRecentSave = recentSlot >= 0;

        if (continueButton != null)
        {
            continueButton.interactable = hasRecentSave;
            CanvasGroup cg = continueButton.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = hasRecentSave ? 1f : 0.45f;
        }

        if (lastSaveMetaText != null || lastSaveCashText != null)
        {
            if (hasRecentSave)
            {
                WorkshopSaveData data = SaveManager.GetSlotData(recentSlot);
                string slotLabel = recentSlot == 0 ? "Auto-Save" : $"Slot {recentSlot}";
                int day = data != null ? Mathf.Max(1, data.currentDay) : 1;
                int cash = data != null ? data.playerCash : 0;

                if (lastSaveMetaText != null) lastSaveMetaText.text = $"{slotLabel} · Day {day}";
                if (lastSaveCashText != null) lastSaveCashText.text = $"${cash}";
            }
            else
            {
                if (lastSaveMetaText != null) lastSaveMetaText.text = "No Save Found";
                if (lastSaveCashText != null) lastSaveCashText.text = "--";
            }
        }
    }

    private int FindMostRecentSaveSlot()
    {
        int preferred = PlayerPrefs.GetInt("SelectedSaveSlot", 0);
        if (SaveManager.HasSaveFile(preferred)) return preferred;
        if (SaveManager.HasSaveFile(0)) return 0;
        for (int s = 1; s <= 3; s++)
        {
            if (SaveManager.HasSaveFile(s)) return s;
        }
        return -1;
    }

    // ---- Main panel buttons ----
    public void OnContinueClicked()
    {
        int slot = FindMostRecentSaveSlot();
        if (slot < 0)
        {
            Debug.LogWarning("[MainMenu] No save file found to continue.");
            return;
        }

        PlayerPrefs.SetInt("SelectedSaveSlot", slot);
        PlayerPrefs.Save();

        WorkshopSaveData data = SaveManager.GetSlotData(slot);
        bool loadLevel2 = data != null && (data.level1Complete || data.currentDay >= 2);
        string targetScene = loadLevel2 && !string.IsNullOrEmpty(level2SceneName) ? level2SceneName : level1SceneName;
        if (string.IsNullOrEmpty(targetScene)) targetScene = gameSceneName;

        Debug.Log($"[MainMenu] Continuing Slot {slot} in scene '{targetScene}' (Day {(data != null ? data.currentDay : 1)}).");
        HideAllPanelsBeforeLoad();
        Time.timeScale = 1f;
        SceneLoadingUI.LoadScene(targetScene);
    }

    public void OnNewGameClicked()
    {
        SaveManager.DeleteSlot(0);
        PlayerPrefs.SetInt("SelectedSaveSlot", 0);
        PlayerPrefs.Save();
        RefreshMainMenuStatus();
        string targetScene = !string.IsNullOrEmpty(level1SceneName) ? level1SceneName : gameSceneName;
        Debug.Log($"[MainMenu] Starting New Game in '{targetScene}'.");
        HideAllPanelsBeforeLoad();
        Time.timeScale = 1f;
        SceneLoadingUI.LoadScene(targetScene);
    }

    public void OnPlayClicked()
    {
        if (levelSelectionController != null) levelSelectionController.RefreshLevelLockStates();
        ShowPanel(levelSelectionPanel);
    }

    public void OnLoadClicked()
    {
        RefreshSlotDisplays();
        ShowPanel(loadSavePanel);
    }

    public void OnSettingsClicked()
    {
        ShowPanel(settingsPanel);
        if (audioSettingsUI != null) audioSettingsUI.RefreshUI();
    }

    public void OnExitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---- Load Save panel buttons ----
    public void OnLoadSlotClicked(int slot)
    {
        if (!SaveManager.HasSaveFile(slot))
        {
            Debug.Log($"[MainMenu] Save slot {slot} is empty. Starting fresh session in slot {slot}.");
        }

        PlayerPrefs.SetInt("SelectedSaveSlot", slot);
        PlayerPrefs.Save();
        Debug.Log($"[MainMenu] Load slot {slot} selected. Showing Level Selection panel.");
        if (levelSelectionController != null) levelSelectionController.RefreshLevelLockStates();
        ShowPanel(levelSelectionPanel);
    }

    // ---- Delete Slot Confirmation ----
    public void PromptDeleteSlot(int slot)
    {
        ShowConfirmation(
            $"Are you sure you want to delete Save Slot {slot}?\nThis action cannot be undone.",
            () =>
            {
                SaveManager.DeleteSlot(slot);
                RefreshSlotDisplays();
                RefreshMainMenuStatus();
            },
            loadSavePanel
        );
    }

    public void RefreshSlotDisplays()
    {
        if (saveSlots != null && saveSlots.Length > 0)
        {
            int occupiedCount = 0;

            for (int i = 0; i < saveSlots.Length; i++)
            {
                var slotItem = saveSlots[i];
                if (slotItem == null) continue;

                int slot = i + 1;
                bool hasSave = SaveManager.HasSaveFile(slot);
                if (hasSave) occupiedCount++;

                if (slotItem.slotTitleText != null)
                {
                    slotItem.slotTitleText.text = $"Load Slot {slot}";
                }

                if (hasSave)
                {
                    WorkshopSaveData data = SaveManager.GetSlotData(slot);
                    if (data != null)
                    {
                        int day = Mathf.Max(1, data.currentDay);
                        if (slotItem.slotDayText != null) slotItem.slotDayText.text = $"Day {day}";
                        if (slotItem.slotCashText != null) slotItem.slotCashText.text = $"${data.playerCash}";
                        if (slotItem.infoText != null)
                        {
                            slotItem.infoText.text = $"Day {day}  ·  ${data.playerCash}";
                        }
                    }
                    else
                    {
                        if (slotItem.slotDayText != null) slotItem.slotDayText.text = "Saved";
                        if (slotItem.slotCashText != null) slotItem.slotCashText.text = "";
                        if (slotItem.infoText != null) slotItem.infoText.text = "Saved Data Available";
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
                    if (slotItem.slotDayText != null) slotItem.slotDayText.text = "Empty";
                    if (slotItem.slotCashText != null) slotItem.slotCashText.text = "";
                    if (slotItem.infoText != null)
                    {
                        slotItem.infoText.text = "Empty";
                    }

                    if (slotItem.deleteButton != null)
                    {
                        slotItem.deleteButton.interactable = false;
                        CanvasGroup delCg = slotItem.deleteButton.GetComponent<CanvasGroup>();
                        if (delCg != null) delCg.alpha = 0.35f;
                    }
                }
            }

            if (slotCountText != null)
            {
                slotCountText.text = $"{occupiedCount} / {saveSlots.Length}";
            }
        }
    }

    private void ShowConfirmation(string prompt, System.Action onConfirm, GameObject returnToPanel = null)
    {
        pendingConfirmationAction = onConfirm;
        panelBeforeConfirmation = returnToPanel != null ? returnToPanel : loadSavePanel;

        if (confirmationPromptText != null)
        {
            confirmationPromptText.text = prompt;
        }

        if (confirmationPanel != null)
        {
            if (panelBeforeConfirmation != null) panelBeforeConfirmation.SetActive(false);
            confirmationPanel.SetActive(true);
        }
        else
        {
            // If no confirmation panel is assigned in inspector, execute immediately as fallback
            onConfirm?.Invoke();
        }
    }

    private void HideConfirmation()
    {
        if (confirmationPanel != null && confirmationPanel.activeSelf)
        {
            confirmationPanel.SetActive(false);
            if (panelBeforeConfirmation != null) panelBeforeConfirmation.SetActive(true);
        }
    }

    // ---- Shared Return button (Load Save + Settings + Level Selection) ----
    public void OnReturnClicked()
    {
        HideConfirmation();
        ShowPanel(mainPanel);
    }

    // ---- Helpers ----
    private void HideAllPanelsBeforeLoad()
    {
        if (confirmationPanel != null) confirmationPanel.SetActive(false);
        ShowPanel(null);
    }

    private void ShowPanel(GameObject target)
    {
        if (mainPanel != null) mainPanel.SetActive(mainPanel == target);
        if (loadSavePanel != null) loadSavePanel.SetActive(loadSavePanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(levelSelectionPanel == target);
    }
}
