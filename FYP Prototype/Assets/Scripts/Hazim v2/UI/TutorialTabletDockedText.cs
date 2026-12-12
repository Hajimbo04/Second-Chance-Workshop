using UnityEngine;

/// <summary>
/// Simple standalone script: place any 3D TextMeshPro or label object directly in the scene
/// over the Tutorial Tablet. Automatically hides when the tablet is picked up and shows again
/// when the tablet is put back down.
/// </summary>
public class TutorialTabletDockedText : MonoBehaviour
{
    [Tooltip("Auto-found via WorkbenchTutorialDevice.Instance if left empty.")]
    public WorkbenchTutorialDevice tutorialDevice;

    [Tooltip("Optional child/separate GameObject to toggle active. If left empty (or set to this GameObject), toggles Renderers & Canvases so this script keeps running.")]
    public GameObject targetObject;

    private Renderer[] cachedRenderers;
    private Canvas[] cachedCanvases;
    private bool lastVisibleState = true;
    private bool hasInitialized = false;

    private void Awake()
    {
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedCanvases = GetComponentsInChildren<Canvas>(true);
    }

    private void Start()
    {
        if (tutorialDevice == null)
        {
            tutorialDevice = WorkbenchTutorialDevice.Instance != null
                ? WorkbenchTutorialDevice.Instance
                : FindFirstObjectByType<WorkbenchTutorialDevice>();
        }

        ApplyVisibility(tutorialDevice == null || !tutorialDevice.IsOpenOrTransitioning, force: true);
    }

    private void Update()
    {
        if (tutorialDevice == null)
        {
            tutorialDevice = WorkbenchTutorialDevice.Instance;
            if (tutorialDevice == null) return;
        }

        bool shouldShow = !tutorialDevice.IsOpenOrTransitioning;
        ApplyVisibility(shouldShow, force: false);
    }

    private void ApplyVisibility(bool visible, bool force)
    {
        if (hasInitialized && !force && visible == lastVisibleState)
            return;

        hasInitialized = true;
        lastVisibleState = visible;

        if (targetObject != null && targetObject != gameObject)
        {
            targetObject.SetActive(visible);
            return;
        }

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null)
                    cachedRenderers[i].enabled = visible;
            }
        }

        if (cachedCanvases != null)
        {
            for (int i = 0; i < cachedCanvases.Length; i++)
            {
                if (cachedCanvases[i] != null)
                    cachedCanvases[i].enabled = visible;
            }
        }
    }
}
