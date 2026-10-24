using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles in-game Pause Menu navigation: open/close with Escape, panel switching,
/// saving, returning to the Main Menu, and exiting.
/// Attach to PauseMenuCanvas (or an empty GameObject) and drag panels/buttons in the Inspector.
/// Buttons are wired in code, no OnClick setup needed.
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pauseMenuPanel;
    [SerializeField] private GameObject saveSlotPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Pause Menu Panel Buttons")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button saveSlotButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;

    [Header("Save Slot Panel Buttons")]
    [SerializeField] private Button[] saveSlotButtons;   // Save button 1, 2, 3 (in order)
    [SerializeField] private Button saveSlotReturnButton;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsReturnButton;

    [Header("Dependencies")]
    [SerializeField] private SaveManager saveManager;
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private WorkshopViewManager viewManager;

    [Header("Settings")]
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
    [SerializeField] private string mainMenuSceneName = "Main_Menu";

    public const int AutoSaveSlot = 0;

    private bool isPaused;
    private bool canMoveBeforePause = true;

    private void Awake()
    {
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (saveSlotButton != null) saveSlotButton.onClick.AddListener(() => ShowPanel(saveSlotPanel));
        if (settingsButton != null) settingsButton.onClick.AddListener(() => ShowPanel(settingsPanel));
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);

        for (int i = 0; i < saveSlotButtons.Length; i++)
        {
            if (saveSlotButtons[i] == null) continue;
            int slot = i + 1; // capture per-iteration copy
            saveSlotButtons[i].onClick.AddListener(() => SaveToSlot(slot));
        }

        if (saveSlotReturnButton != null) saveSlotReturnButton.onClick.AddListener(() => ShowPanel(pauseMenuPanel));
        if (settingsReturnButton != null) settingsReturnButton.onClick.AddListener(() => ShowPanel(pauseMenuPanel));
    }

    private void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        SetPausedState(false);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(pauseKey)) return;

        if (!isPaused)
        {
            // If the player is in Computer Mode, exit computer mode first instead of pausing
            if (viewManager != null && viewManager.IsInComputerMode)
            {
                ComputerOSController os = FindFirstObjectByType<ComputerOSController>();
                if (os != null) os.CloseAndExitComputer();
                else viewManager.ExitComputerMode();
                return;
            }

            Pause();
        }
        else if (pauseMenuPanel != null && pauseMenuPanel.activeSelf)
        {
#if UNITY_EDITOR
            // A15: The Editor force-unlocks the cursor on Esc, so Esc-to-resume would leave it visible.
            // In the Editor, the Resume button must be used. Builds can still resume with Esc.
            return;
#else
            Resume();
#endif
        }
        else
        {
            // Escape from a sub-panel goes back to the main pause panel.
            ShowPanel(pauseMenuPanel);
        }
    }

    // ---- Pause / Resume ----
    public void Pause()
    {
        SetPausedState(true);
    }

    public void Resume()
    {
        SetPausedState(false);

        // A15: let the view manager decide cursor state (open panels / workshop / computer mode).
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void SetPausedState(bool paused)
    {
        if (paused && !isPaused && playerController != null)
            canMoveBeforePause = playerController.canMove;

        isPaused = paused;
        Time.timeScale = paused ? 0f : 1f;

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
            ShowPanel(pauseMenuPanel);
        }
        else
        {
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
            if (saveSlotPanel != null) saveSlotPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }
    }

    // ---- Save ----
    private void SaveToSlot(int slot)
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        
        if (saveManager != null) 
        {
            // F19: Pass the specific slot to the SaveManager
            saveManager.SaveGame(slot);
            Debug.Log($"[PauseMenu] Manually saved game to slot {slot}.");
            ShowPanel(pauseMenuPanel); // Return to main pause menu after saving
        }
    }

    // ---- Main Menu / Exit ----
    private void OnMainMenuClicked()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        
        if (saveManager != null)
        {
            saveManager.SaveGame(AutoSaveSlot);   // auto-save before leaving
        }
        
        Time.timeScale = 1f;        // always restore time before changing scenes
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

    // ---- Helpers ----
    private void ShowPanel(GameObject target)
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(pauseMenuPanel == target);
        if (saveSlotPanel != null) saveSlotPanel.SetActive(saveSlotPanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
    }
}