// using System.Collections;
// using UnityEngine;

// public class SlidePanelToggle : MonoBehaviour
// {
//     [Header("Target UI")]
//     public RectTransform targetPanel;

//     [Header("Slide Settings")]
//     public KeyCode toggleKey = KeyCode.Tab;
//     public float hiddenX = -380f;
//     public float shownX = 0f;
//     public float slideDuration = 0.25f;
//     public bool startHidden = true;

//     private bool isOpen;
//     private Coroutine slideCoroutine;

//     private void Start()
//     {
//         isOpen = !startHidden;
//         if (targetPanel != null)
//         {
//             Vector2 pos = targetPanel.anchoredPosition;
//             pos.x = isOpen ? shownX : hiddenX;
//             targetPanel.anchoredPosition = pos;
//         }
//     }

//     private void Update()
//     {
//         if (targetPanel == null) return;

//         if (Input.GetKeyDown(toggleKey))
//         {
//             isOpen = !isOpen;
//             if (slideCoroutine != null) StopCoroutine(slideCoroutine);
//             slideCoroutine = StartCoroutine(SlideTo(isOpen ? shownX : hiddenX));
//         }
//     }

//     private IEnumerator SlideTo(float targetX)
//     {
//         float startX = targetPanel.anchoredPosition.x;
//         float elapsed = 0f;

//         while (elapsed < slideDuration)
//         {
//             elapsed += Time.unscaledDeltaTime;
//             float t = slideDuration > 0f ? Mathf.Clamp01(elapsed / slideDuration) : 1f;
//             float smoothT = Mathf.SmoothStep(0f, 1f, t);

//             Vector2 pos = targetPanel.anchoredPosition;
//             pos.x = Mathf.Lerp(startX, targetX, smoothT);
//             targetPanel.anchoredPosition = pos;
//             yield return null;
//         }

//         Vector2 finalPos = targetPanel.anchoredPosition;
//         finalPos.x = targetX;
//         targetPanel.anchoredPosition = finalPos;
//         slideCoroutine = null;
//     }
// }
