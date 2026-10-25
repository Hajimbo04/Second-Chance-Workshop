using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// Reusable UI animation component that slides a RectTransform panel onto the screen from below.
/// Can be attached to any UI panel (e.g., Repair Summary Panel, Popups, Menus).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UISlidePanel : MonoBehaviour
{
    [Header("Animation Settings")]
    [Tooltip("Time in seconds to complete the slide animation.")]
    public float duration = 0.5f;

    [Tooltip("Easing curve when sliding onto the screen.")]
    public Ease showEase = Ease.OutBack;

    [Tooltip("Easing curve when sliding off the screen.")]
    public Ease hideEase = Ease.InBack;

    [Tooltip("Y offset below original position when hidden. Set to 0 to auto-calculate based on panel height and screen size.")]
    public float offscreenOffsetY = 0f;

    [Tooltip("If true, the animation plays using unscaled time (works even if Time.timeScale = 0).")]
    public bool ignoreTimeScale = true;

    private RectTransform rectTransform;
    private Vector2 originalPosition;
    private Tween activeTween;
    private bool isInitialized = false;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (isInitialized) return;
        rectTransform = GetComponent<RectTransform>();
        originalPosition = rectTransform.anchoredPosition;
        isInitialized = true;
    }

    private float GetCalculatedOffset()
    {
        if (offscreenOffsetY > 0f) return offscreenOffsetY;

        // Auto-calculate offset: panel height + extra margin (or screen height)
        Canvas canvas = GetComponentInParent<Canvas>();
        float canvasHeight = canvas != null ? canvas.GetComponent<RectTransform>().rect.height : Screen.height;
        float panelHeight = rectTransform.rect.height > 0 ? rectTransform.rect.height : 600f;

        return canvasHeight * 0.5f + panelHeight + 100f;
    }

    /// <summary>
    /// Slides the panel into view from below.
    /// </summary>
    public void Show(Action onComplete = null)
    {
        Initialize();

        if (activeTween != null && activeTween.IsActive()) activeTween.Kill();

        gameObject.SetActive(true);

        float offset = GetCalculatedOffset();
        rectTransform.anchoredPosition = new Vector2(originalPosition.x, originalPosition.y - offset);

        activeTween = rectTransform.DOAnchorPos(originalPosition, duration)
            .SetEase(showEase)
            .SetUpdate(ignoreTimeScale)
            .OnComplete(() =>
            {
                onComplete?.Invoke();
            });
    }

    /// <summary>
    /// Slides the panel down off-screen and deactivates the GameObject when finished.
    /// </summary>
    public void Hide(Action onComplete = null)
    {
        Initialize();

        if (activeTween != null && activeTween.IsActive()) activeTween.Kill();

        float offset = GetCalculatedOffset();
        Vector2 targetPos = new Vector2(originalPosition.x, originalPosition.y - offset);

        activeTween = rectTransform.DOAnchorPos(targetPos, duration)
            .SetEase(hideEase)
            .SetUpdate(ignoreTimeScale)
            .OnComplete(() =>
            {
                gameObject.SetActive(false);
                rectTransform.anchoredPosition = originalPosition; // reset position for safety
                onComplete?.Invoke();
            });
    }

    private void OnDestroy()
    {
        if (activeTween != null && activeTween.IsActive()) activeTween.Kill();
    }
}