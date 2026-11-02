using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[System.Serializable]
public class SaveSlotUIItem
{
    [Tooltip("Primary button to load or save this slot.")]
    public Button mainButton;
    [Tooltip("Text to display slot details like Cash and Carbon Saved.")]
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
    [SerializeField] private Button playButton;
    [SerializeField] private Button levelSelectButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;

    [Header("Level Selection Panel Buttons")]
    [SerializeField] private Button levelSelectionReturnButton;

    [Header("Load Save Panel - Enhanced Slots")]
    [Tooltip("Configure save slots with buttons, info texts, and delete buttons.")]
    [SerializeField] private SaveSlotUIItem[] saveSlots;

    [Header("Load Save Panel Buttons (Legacy / Fallback)")]
    [SerializeField] private Button[] loadSlotButtons;  // Load button 1, 2, 3 (in order)
    [SerializeField] private Button loadReturnButton;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsReturnButton;
    [Tooltip("Optional reference to the AudioSettingsUI component. Auto-located if unassigned.")]
    [SerializeField] private AudioSettingsUI audioSettingsUI;

    [Header("Scenes")]
    [SerializeField] private string gameSceneName = "game_level";

    private System.Action pendingConfirmationAction;

    private void Awake()
    {
        if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
        if (levelSelectButton != null) levelSelectButton.onClick.AddListener(OnLevelSelectClicked);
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
        HideConfirmation();
        ShowPanel(mainPanel);
    }

    // ---- Main panel buttons ----
    public void OnPlayClicked()
    {
        // Auto-save slot is 0. Defaulting to 0 when starting a general "Play" session.
        PlayerPrefs.SetInt("SelectedSaveSlot", 0);
        PlayerPrefs.Save();
        SceneManager.LoadScene(gameSceneName);
    }

    public void OnLevelSelectClicked()
    {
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
        Debug.Log($"[MainMenu] Load slot {slot} selected. Loading Scene...");
        SceneManager.LoadScene(gameSceneName);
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
            }
        );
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
                    if (data != null)
                    {
                        if (slotItem.infoText != null)
                        {
                            slotItem.infoText.text = $"Cash: ${data.playerCash}  |  Carbon Saved: {data.savedCarbonKg:F1} kg";
                        }
                    }
                    else if (slotItem.infoText != null)
                    {
                        slotItem.infoText.text = "Saved Data Available";
                    }

                    if (slotItem.deleteButton != null)
                    {
                        slotItem.deleteButton.interactable = true;
                    }
                }
                else
                {
                    if (slotItem.infoText != null)
                    {
                        slotItem.infoText.text = "<Empty Slot>";
                    }

                    if (slotItem.deleteButton != null)
                    {
                        slotItem.deleteButton.interactable = false;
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
        if (confirmationPanel != null)
        {
            confirmationPanel.SetActive(false);
        }
    }

    // ---- Shared Return button (Load Save + Settings + Level Selection) ----
    public void OnReturnClicked()
    {
        HideConfirmation();
        ShowPanel(mainPanel);
    }

    // ---- Helpers ----
    private void ShowPanel(GameObject target)
    {
        if (mainPanel != null) mainPanel.SetActive(mainPanel == target);
        if (loadSavePanel != null) loadSavePanel.SetActive(loadSavePanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(levelSelectionPanel == target);
    }
}
