using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Reusable black-screen fade transition panel.
/// Attach to a full-screen black UI Image (or Panel with a CanvasGroup).
/// Fades in from black automatically when the scene starts, and can be reused for fade-outs later.
/// </summary>
public class ScreenFadeTransition : MonoBehaviour
{
    public static ScreenFadeTransition Instance { get; private set; }

    [Header("Target (Assign Either One)")]
    [Tooltip("Optional CanvasGroup on the black panel. Auto-detected on this GameObject if left empty.")]
    public CanvasGroup canvasGroup;
    [Tooltip("Optional black UI Image. Auto-detected on this GameObject if left empty.")]
    public Image fadeImage;

    [Header("Fade Settings")]
    [Tooltip("Automatically start solid black and fade in when the scene loads.")]
    public bool fadeInOnStart = true;
    [Tooltip("Brief hold on solid black before fading in so the first rendered frame settles.")]
    [Min(0f)] public float startHoldSeconds = 0.1f;
    [Tooltip("Duration of the fade-in (black -> clear) in seconds.")]
    [Min(0.05f)] public float fadeInDuration = 0.8f;
    [Tooltip("Default duration of a fade-out (clear -> black) in seconds.")]
    [Min(0.05f)] public float fadeOutDuration = 0.5f;

    private Coroutine activeFade;

    void Awake()
    {
        if (Instance == null || Instance == this) Instance = this;
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (fadeImage == null) fadeImage = GetComponent<Image>();

        if (fadeInOnStart)
        {
            SetAlpha(1f);
        }
    }

    void Start()
    {
        if (fadeInOnStart)
        {
            FadeIn(fadeInDuration, startHoldSeconds);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void FadeIn(float duration = -1f, float delay = 0f, Action onComplete = null)
    {
        float d = duration > 0f ? duration : fadeInDuration;
        StartFade(1f, 0f, d, delay, onComplete);
    }

    public void FadeOut(float duration = -1f, Action onComplete = null, bool disableRaycastsOnComplete = false)
    {
        float d = duration > 0f ? duration : fadeOutDuration;
        StartFade(GetCurrentAlpha(), 1f, d, 0f, () =>
        {
            if (disableRaycastsOnComplete)
            {
                SetRaycastBlocking(false);
            }
            onComplete?.Invoke();
        });
    }

    public void FadeOutAndLoadScene(string sceneName, float duration = -1f)
    {
        FadeOut(duration, () =>
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        });
    }

    /// <summary>
    /// Ensures a UI panel renders in front of this fade overlay (handles both shared and separate Canvases).
    /// </summary>
    public void EnsureBehind(Transform uiRoot)
    {
        if (uiRoot == null) return;

        Canvas fadeCanvas = GetComponentInParent<Canvas>();
        Canvas uiCanvas = uiRoot.GetComponentInParent<Canvas>();

        if (fadeCanvas != null && uiCanvas != null && fadeCanvas.rootCanvas == uiCanvas.rootCanvas)
        {
            uiRoot.SetAsLastSibling();
        }
        else if (fadeCanvas != null && uiCanvas != null && fadeCanvas.sortingOrder >= uiCanvas.sortingOrder)
        {
            fadeCanvas.sortingOrder = uiCanvas.sortingOrder - 1;
        }
    }

    public void SetRaycastBlocking(bool blocking)
    {
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = blocking;
            canvasGroup.interactable = blocking;
        }
        else if (fadeImage != null)
        {
            fadeImage.raycastTarget = blocking;
        }
    }

    private void StartFade(float from, float to, float duration, float delay, Action onComplete)
    {
        if (activeFade != null) StopCoroutine(activeFade);
        activeFade = StartCoroutine(FadeRoutine(from, to, duration, delay, onComplete));
    }

    private IEnumerator FadeRoutine(float from, float to, float duration, float delay, Action onComplete)
    {
        SetAlpha(from);

        // Wait 1 frame so Unity renders the initial black frame before counting down
        yield return null;

        if (delay > 0f)
        {
            yield return new WaitForSecondsRealtime(delay);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            SetAlpha(Mathf.Lerp(from, to, smoothT));
            yield return null;
        }

        SetAlpha(to);
        activeFade = null;
        onComplete?.Invoke();
    }

    private float GetCurrentAlpha()
    {
        if (canvasGroup != null) return canvasGroup.alpha;
        if (fadeImage != null) return fadeImage.color.a;
        return 0f;
    }

    private void SetAlpha(float alpha)
    {
        bool blocking = alpha > 0.01f;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
            canvasGroup.blocksRaycasts = blocking;
            canvasGroup.interactable = blocking;
        }
        else if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = alpha;
            fadeImage.color = c;
            fadeImage.raycastTarget = blocking;
        }
    }
}
