using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Reusable World-Space (or Screen-Space) async scene loading bar with percentage text.
/// Call SceneLoadingUI.LoadScene(sceneName) from any menu or trigger.
/// </summary>
public class SceneLoadingUI : MonoBehaviour
{
    public static SceneLoadingUI Instance { get; private set; }

    [Header("UI References")]
    [Tooltip("The loading panel GameObject (starts inactive; enabled automatically when loading begins).")]
    public GameObject loadingPanel;

    [Tooltip("Optional menu panels to hide while the loading bar is visible.")]
    public GameObject[] panelsToHide;

    [Tooltip("Optional UI Slider for the progress bar (0 to 1).")]
    public Slider progressSlider;

    [Tooltip("Optional Filled Image for the progress bar (Image Type = Filled).")]
    public Image progressFillImage;

    [Tooltip("Optional status label placed above the progress bar (e.g., 'Loading...' -> 'Ready').")]
    public TMP_Text loadingStatusText;

    [Tooltip("TMP_Text displaying the loading percentage (e.g. '75%').")]
    public TMP_Text percentageText;

    [Header("Display Settings")]
    public string loadingStatusLabel = "Loading...";
    public string readyStatusLabel = "Ready";
    [Tooltip("Format string for percentageText. {0} is replaced with 0-100.")]
    public string percentageFormat = "{0}%";

    [Tooltip("How fast the displayed bar catches up to actual load progress (units per second).")]
    [Min(0.2f)] public float barSmoothSpeed = 2.5f;

    [Tooltip("Brief pause at 100% before activating the new scene so the player sees it finish.")]
    [Min(0f)] public float finishHoldSeconds = 0.15f;

    private bool isLoading = false;

    void Awake()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }
        if (loadingPanel != null && loadingPanel != gameObject)
        {
            loadingPanel.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Loads the target scene asynchronously with the loading UI if present,
    /// otherwise falls back to SceneManager.LoadScene.
    /// </summary>
    public static void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("[SceneLoadingUI] Cannot load empty scene name.");
            return;
        }

        SceneLoadingUI loader = Instance != null
            ? Instance
            : FindFirstObjectByType<SceneLoadingUI>(FindObjectsInactive.Include);

        if (loader != null)
        {
            if (!loader.gameObject.activeSelf) loader.gameObject.SetActive(true);
            loader.BeginLoad(sceneName);
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }
    }

    public void BeginLoad(string sceneName)
    {
        if (isLoading) return;
        isLoading = true;
        Time.timeScale = 1f;

        if (panelsToHide != null)
        {
            foreach (GameObject panel in panelsToHide)
            {
                if (panel != null) panel.SetActive(false);
            }
        }

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        if (loadingStatusText != null)
        {
            loadingStatusText.text = loadingStatusLabel;
        }

        UpdateVisuals(0f);
        StartCoroutine(LoadSceneRoutine(sceneName));
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        // Let Unity render at least 2 frames with the loading panel visible at 0%
        // before LoadSceneAsync begins its heavy scene deserialization.
        yield return null;
        yield return null;

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError($"[SceneLoadingUI] Failed to start async load for scene '{sceneName}'. Check Build Settings.");
            isLoading = false;
            yield break;
        }

        op.allowSceneActivation = false;
        float displayedProgress = 0f;

        while (!op.isDone)
        {
            // Unity's AsyncOperation.progress goes from 0.0 to 0.9 while loading
            float targetProgress = Mathf.Clamp01(op.progress / 0.9f);
            // Cap dt so a heavy load hitch doesn't jump the bar straight from 0% to 100% in a single frame
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, barSmoothSpeed * dt);
            UpdateVisuals(displayedProgress);

            if (op.progress >= 0.9f && displayedProgress >= 0.999f)
            {
                UpdateVisuals(1f);
                if (loadingStatusText != null) loadingStatusText.text = readyStatusLabel;
                if (finishHoldSeconds > 0f)
                {
                    yield return new WaitForSecondsRealtime(finishHoldSeconds);
                }
                op.allowSceneActivation = true;
            }

            yield return null;
        }

        isLoading = false;
    }

    private void UpdateVisuals(float progress01)
    {
        float clamped = Mathf.Clamp01(progress01);

        if (progressSlider != null)
        {
            progressSlider.value = clamped;
        }

        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = clamped;
        }

        if (percentageText != null)
        {
            int percent = Mathf.RoundToInt(clamped * 100f);
            percentageText.text = string.Format(percentageFormat, percent);
        }
    }
}
