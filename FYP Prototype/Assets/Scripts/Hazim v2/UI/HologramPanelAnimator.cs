using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Plays a hologram-style vertical scale + fade popup animation on a UI panel.
/// Attach to any panel GameObject; plays automatically on OnEnable.
/// </summary>
public class HologramPanelAnimator : MonoBehaviour
{
    [Header("Hologram Animation")]
    [SerializeField] private float animDuration = 0.25f;
    [SerializeField] private float collapsedYScaleFactor = 0.05f;
    [Tooltip("Optional CanvasGroup for fade-in/out. Auto-detected on this GameObject if left empty.")]
    [SerializeField] private CanvasGroup canvasGroup;

    private Vector3 originalScale = Vector3.one;
    private bool initialized;

    private void Awake()
    {
        CacheDefaults();
    }

    private void OnEnable()
    {
        CacheDefaults();
        PlayOpen();
    }

    private void OnDisable()
    {
        transform.DOKill();
        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
        }
        transform.localScale = originalScale;
    }

    private void CacheDefaults()
    {
        if (initialized) return;
        originalScale = transform.localScale;
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }
        initialized = true;
    }

    /// <summary>
    /// Plays the hologram open animation (vertical expand + fade in).
    /// </summary>
    public void PlayOpen()
    {
        CacheDefaults();

        transform.DOKill();
        transform.localScale = new Vector3(
            originalScale.x,
            originalScale.y * collapsedYScaleFactor,
            originalScale.z
        );
        transform.DOScale(originalScale, animDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.alpha = 0f;
            canvasGroup.DOFade(1f, animDuration * 0.8f)
                .SetUpdate(true);
        }
    }

    /// <summary>
    /// Plays the hologram close animation (vertical collapse + fade out), then deactivates the panel
    /// or invokes <paramref name="onComplete"/> if provided.
    /// </summary>
    public void PlayClose(Action onComplete = null)
    {
        CacheDefaults();

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.DOFade(0f, animDuration * 0.6f)
                .SetUpdate(true);
        }

        transform.DOKill();
        Vector3 collapsedScale = new Vector3(
            originalScale.x,
            originalScale.y * collapsedYScaleFactor,
            originalScale.z
        );
        transform.DOScale(collapsedScale, animDuration * 0.7f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (onComplete != null)
                {
                    onComplete.Invoke();
                }
                else
                {
                    gameObject.SetActive(false);
                }
            });
    }
}
