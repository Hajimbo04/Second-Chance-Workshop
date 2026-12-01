using UnityEngine;
using DG.Tweening;

public class DiegeticTabUI : MonoBehaviour
{
    [Header("Input & Panel")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] private GameObject uiPanel;

    [Header("Player Hand & Hologram Animation")]
    [Tooltip("GameObject for the player hand, disabled by default and enabled while open.")]
    [SerializeField] private GameObject playerHand;
    [Tooltip("Seconds to wait before disabling playerHand when closing.")]
    [SerializeField] private float handDisableDelay = 0.3f;
    [Tooltip("Transform of the player hand/watch model that raises when opened.")]
    [SerializeField] private Transform handTransform;
    [SerializeField] private float handHiddenLocalY = -1.006f;
    [SerializeField] private float handRaisedLocalY = -0.788f;
    [SerializeField] private float handAnimDuration = 0.3f;

    [Tooltip("Transform of the UI canvas/panel to animate like a hologram popup. Defaults to uiPanel if unassigned.")]
    [SerializeField] private Transform hologramTransform;
    [Tooltip("Optional CanvasGroup on the UI canvas/panel for hologram fade-in/out.")]
    [SerializeField] private CanvasGroup hologramCanvasGroup;
    [SerializeField] private float hologramAnimDuration = 0.25f;

    private bool isOpen;
    private Vector3 hologramOriginalScale = Vector3.one;
    private Coroutine disableHandCoroutine;

    private void Start()
    {
        if (hologramTransform == null && uiPanel != null)
        {
            hologramTransform = uiPanel.transform;
        }

        if (hologramTransform != null)
        {
            hologramOriginalScale = hologramTransform.localScale;
        }

        if (handTransform != null)
        {
            Vector3 pos = handTransform.localPosition;
            pos.y = handHiddenLocalY;
            handTransform.localPosition = pos;
        }

        if (playerHand != null) playerHand.SetActive(false);
        if (uiPanel != null) uiPanel.SetActive(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            SetOpen(!isOpen);
        }
    }

    public void SetOpen(bool open)
    {
        isOpen = open;

        if (playerHand != null)
        {
            if (disableHandCoroutine != null)
            {
                StopCoroutine(disableHandCoroutine);
                disableHandCoroutine = null;
            }

            if (open)
            {
                playerHand.SetActive(true);
            }
            else if (handDisableDelay > 0f && playerHand.activeSelf && gameObject.activeInHierarchy)
            {
                disableHandCoroutine = StartCoroutine(DisableHandAfterDelay());
            }
            else
            {
                playerHand.SetActive(false);
            }
        }

        if (open)
        {
            if (uiPanel != null) uiPanel.SetActive(true);
            PlayOpenAnimations();
        }
        else
        {
            PlayCloseAnimations();
        }
    }

    private void PlayOpenAnimations()
    {
        if (handTransform != null)
        {
            handTransform.DOKill();
            handTransform.DOLocalMoveY(handRaisedLocalY, handAnimDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
        }

        if (hologramTransform != null)
        {
            hologramTransform.DOKill();
            hologramTransform.localScale = new Vector3(hologramOriginalScale.x, hologramOriginalScale.y * 0.05f, hologramOriginalScale.z);
            hologramTransform.DOScale(hologramOriginalScale, hologramAnimDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }

        if (hologramCanvasGroup != null)
        {
            hologramCanvasGroup.DOKill();
            hologramCanvasGroup.alpha = 0f;
            hologramCanvasGroup.DOFade(1f, hologramAnimDuration * 0.8f)
                .SetUpdate(true);
        }
    }

    private void PlayCloseAnimations()
    {
        if (handTransform != null)
        {
            handTransform.DOKill();
            handTransform.DOLocalMoveY(handHiddenLocalY, handAnimDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true);
        }

        if (uiPanel == null || !uiPanel.activeSelf || hologramTransform == null)
        {
            if (uiPanel != null) uiPanel.SetActive(false);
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
            .OnComplete(() =>
            {
                if (uiPanel != null && !isOpen) uiPanel.SetActive(false);
            });
    }

    private System.Collections.IEnumerator DisableHandAfterDelay()
    {
        yield return new WaitForSecondsRealtime(handDisableDelay);
        if (playerHand != null && !isOpen)
        {
            playerHand.SetActive(false);
        }
        disableHandCoroutine = null;
    }
}
