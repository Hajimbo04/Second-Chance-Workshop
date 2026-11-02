using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[System.Serializable]
public class LevelButtonItem
{
    [Tooltip("Descriptive name or label for this level in the Inspector (e.g. 'Level 1 - Workshop A').")]
    public string levelTitle = "Level 1";

    [Tooltip("Drag & drop the UI Button here.")]
    public Button button;

    [Tooltip("Exact name of the scene to load (must match Scene Name in Build Settings).")]
    public string sceneName;

    [Tooltip("Optional TextMeshPro text on the button to automatically update with the levelTitle.")]
    public TMP_Text buttonLabel;
}

/// <summary>
/// Controls the Level Selection panel.
/// Allows drag-and-drop assignment of buttons and their target scenes in the Inspector.
/// Can be opened/closed independently or integrated with MainMenuController.
/// </summary>
public class LevelSelectionController : MonoBehaviour
{
    [Header("Panel References")]
    [Tooltip("The root GameObject of the Level Selection Panel (to show/hide). Defaults to this gameObject if unassigned.")]
    [SerializeField] private GameObject levelPanel;

    [Tooltip("Optional: Previous panel to return to when Back/Return is clicked (e.g., Main Menu Panel).")]
    [SerializeField] private GameObject returnPanel;

    [Tooltip("Button to close the Level Selection panel and go back.")]
    [SerializeField] private Button backButton;

    [Header("Level Buttons Setup")]
    [Tooltip("Drag and drop each level button here and specify the scene name to load.")]
    [SerializeField] private LevelButtonItem[] levelButtons;

    private void Awake()
    {
        if (levelPanel == null)
        {
            levelPanel = gameObject;
        }

        // Setup Level Buttons
        if (levelButtons != null)
        {
            foreach (var item in levelButtons)
            {
                if (item == null || item.button == null) continue;

                // Update text label if assigned
                if (item.buttonLabel != null && !string.IsNullOrEmpty(item.levelTitle))
                {
                    item.buttonLabel.text = item.levelTitle;
                }

                // Capture local copy for lambda closure
                string targetScene = item.sceneName;
                item.button.onClick.AddListener(() => LoadLevel(targetScene));
            }
        }

        // Setup Back Button
        if (backButton != null)
        {
            backButton.onClick.AddListener(OnBackClicked);
        }
    }

    /// <summary>
    /// Loads the target scene by name and ensures timeScale is normal.
    /// </summary>
    public void LoadLevel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("[LevelSelectionController] Scene name is empty or not set!");
            return;
        }

        Debug.Log($"[LevelSelectionController] Loading scene: {sceneName}");
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    /// Opens the Level Selection panel.
    /// </summary>
    public void OpenPanel()
    {
        if (levelPanel != null)
        {
            levelPanel.SetActive(true);
        }
    }

    /// <summary>
    /// Closes the Level Selection panel and optionally re-enables the return panel.
    /// </summary>
    public void OnBackClicked()
    {
        if (levelPanel != null)
        {
            levelPanel.SetActive(false);
        }

        if (returnPanel != null)
        {
            returnPanel.SetActive(true);
        }
    }
}

