using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles Main Menu navigation: panel switching, scene loading, and exit.
/// Attach to the Main Canvas (or an empty GameObject) and drag the panels and buttons in the Inspector.
/// Buttons are wired automatically in code, no OnClick setup needed.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;      // "UI Panel"
    [SerializeField] private GameObject loadSavePanel;  // "Load Save Panel"
    [SerializeField] private GameObject settingsPanel;  // "Settings UI Panel"

    [Header("Main Panel Buttons")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;

    [Header("Load Save Panel Buttons")]
    [SerializeField] private Button[] loadSlotButtons;  // Load button 1, 2, 3 (in order)
    [SerializeField] private Button loadReturnButton;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsReturnButton;

    [Header("Scenes")]
    [SerializeField] private string gameSceneName = "game_level";

    private void Awake()
    {
        if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
        if (loadButton != null) loadButton.onClick.AddListener(OnLoadClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);

        for (int i = 0; i < loadSlotButtons.Length; i++)
        {
            if (loadSlotButtons[i] == null) continue;
            int slot = i + 1; // capture per-iteration copy
            loadSlotButtons[i].onClick.AddListener(() => OnLoadSlotClicked(slot));
        }

        if (loadReturnButton != null) loadReturnButton.onClick.AddListener(OnReturnClicked);
        if (settingsReturnButton != null) settingsReturnButton.onClick.AddListener(OnReturnClicked);
    }

    private void Start()
    {
        // Ensure time scale is normal when hitting the main menu
        Time.timeScale = 1f;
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

    public void OnLoadClicked()
    {
        ShowPanel(loadSavePanel);
    }

    public void OnSettingsClicked()
    {
        ShowPanel(settingsPanel);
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
        // F19: Pass the selected slot to PlayerPrefs so SaveManager knows which file to load in Awake()
        PlayerPrefs.SetInt("SelectedSaveSlot", slot);
        PlayerPrefs.Save();
        Debug.Log($"[MainMenu] Load slot {slot} selected. Loading Scene...");
        SceneManager.LoadScene(gameSceneName);
    }

    // ---- Shared Return button (Load Save + Settings) ----
    public void OnReturnClicked()
    {
        ShowPanel(mainPanel);
    }

    // ---- Helpers ----
    private void ShowPanel(GameObject target)
    {
        if (mainPanel != null) mainPanel.SetActive(mainPanel == target);
        if (loadSavePanel != null) loadSavePanel.SetActive(loadSavePanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
    }
}