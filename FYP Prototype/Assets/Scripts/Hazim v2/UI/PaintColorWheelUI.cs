using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// 7-color Rainbow Row picker for the 3D Spray Paint Can in Workbench View.
/// Flow:
/// 1. Pick up Spray Paint Can -> WorkbenchHoverTooltip shows "Press [C] to choose color".
/// 2. Press [C] -> Rainbow row appears at the current mouse position; spray can freezes in place.
/// 3. Move mouse & left-click any of the 7 rainbow squares -> applies color, hides row,
///    updates tooltip to "Picked Color", and spray can resumes following the cursor.
/// Auto-builds a clean Screen-Space Overlay UI if no custom panel/buttons are assigned.
/// </summary>
public class PaintColorWheelUI : MonoBehaviour
{
    public static PaintColorWheelUI Instance { get; private set; }

    [System.Serializable]
    public struct PaintSwatch
    {
        public string colorName;
        public Color color;
    }

    [Header("Controls")]
    [Tooltip("Key to toggle the Rainbow Color Row while holding the Spray Paint Can in Workbench View.")]
    [SerializeField] private KeyCode toggleKey = KeyCode.C;

    [Header("Rainbow Swatches (7 Colors)")]
    [SerializeField] private PaintSwatch[] swatches = new PaintSwatch[]
    {
        new PaintSwatch { colorName = "Red",    color = new Color(0.90f, 0.20f, 0.20f, 1f) },
        new PaintSwatch { colorName = "Orange", color = new Color(0.96f, 0.52f, 0.14f, 1f) },
        new PaintSwatch { colorName = "Yellow", color = new Color(0.96f, 0.84f, 0.18f, 1f) },
        new PaintSwatch { colorName = "Green",  color = new Color(0.20f, 0.74f, 0.34f, 1f) },
        new PaintSwatch { colorName = "Blue",   color = new Color(0.18f, 0.50f, 0.92f, 1f) },
        new PaintSwatch { colorName = "Indigo", color = new Color(0.32f, 0.24f, 0.76f, 1f) },
        new PaintSwatch { colorName = "Violet", color = new Color(0.62f, 0.26f, 0.84f, 1f) }
    };

    [Header("Tooltip Messages")]
    [SerializeField] private string chooseColorTooltip = "Press [C] to choose color";
    [SerializeField] private string pickedColorTooltip = "Picked Color";
    [SerializeField] private float pickedTooltipDuration = 1.5f;

    [Header("Optional Custom UI Override (Auto-built if left empty)")]
    [SerializeField] private RectTransform colorRowPanel;
    [SerializeField] private CanvasGroup canvasGroup;
    [Tooltip("Optional custom buttons matching the swatches array. Leave empty to auto-build.")]
    [SerializeField] private Button[] customSwatchButtons;
    [SerializeField] private float animDuration = 0.16f;

    [Header("Auto-Built UI Styling")]
    [SerializeField] private int canvasSortingOrder = 260;
    [SerializeField] private float swatchSize = 44f;
    [SerializeField] private float swatchSpacing = 8f;
    [SerializeField] private float screenEdgePadding = 16f;
    [SerializeField] private Color panelBackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.92f);

    public bool IsOpen => isOpen;
    public int LastCloseFrame { get; private set; } = -1;
    public Color SelectedColor => selectedColor;
    public string ChooseColorTooltip => chooseColorTooltip;

    private Canvas runtimeCanvas;
    private Vector3 originalScale = Vector3.one;
    private bool isOpen;
    private Color selectedColor;
    private Image[] swatchOutlines;
    private int selectedIndex = -1;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Instance = this;

        EnsureColorRowUI();

        selectedColor = SurfacePainting.GlobalPaintColor ?? (swatches.Length > 0 ? swatches[0].color : Color.cyan);
        if (colorRowPanel != null)
        {
            originalScale = colorRowPanel.localScale;
            colorRowPanel.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        WorkbenchToolController.OnToolPickedUp += HandleToolPickedUp;
        WorkbenchToolController.OnToolPutDown += HandleToolPutDown;
    }

    private void OnDisable()
    {
        WorkbenchToolController.OnToolPickedUp -= HandleToolPickedUp;
        WorkbenchToolController.OnToolPutDown -= HandleToolPutDown;
        if (isOpen) Close(instant: true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (runtimeCanvas != null) Destroy(runtimeCanvas.gameObject);
    }

    private void Update()
    {
        bool holdingSprayInWorkbench = IsHoldingSprayPaintInWorkbench();

        if (isOpen && !holdingSprayInWorkbench)
        {
            Close(instant: false);
            return;
        }

        if (holdingSprayInWorkbench && Input.GetKeyDown(toggleKey))
        {
            if (isOpen) Close(instant: false);
            else OpenAtMousePosition();
            return;
        }

        if (isOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close(instant: false);
        }
    }

    private bool IsHoldingSprayPaintInWorkbench()
    {
        WorkshopViewManager view = FindFirstObjectByType<WorkshopViewManager>();
        if (view != null && !view.IsInWorkshopMode) return false;

        if (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HeldTool != null)
        {
            return WorkbenchToolController.Instance.HeldTool.toolKind == WorkbenchToolKind.SprayPaint;
        }

        ToolManager tm = FindFirstObjectByType<ToolManager>();
        return tm != null && tm.activeToolID == 2;
    }

    private void HandleToolPickedUp(WorkbenchPhysicalTool tool)
    {
        if (tool != null && tool.toolKind == WorkbenchToolKind.SprayPaint)
        {
            PushColorToPainters(selectedColor);
        }
        else if (isOpen)
        {
            Close(instant: false);
        }
    }

    private void HandleToolPutDown(WorkbenchPhysicalTool tool)
    {
        if (isOpen)
        {
            Close(instant: false);
        }
    }

    public void OpenAtMousePosition()
    {
        EnsureColorRowUI();
        if (colorRowPanel == null || isOpen) return;

        isOpen = true;
        colorRowPanel.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(colorRowPanel);
        PositionPanelAtScreenPoint(Input.mousePosition);

        Transform t = colorRowPanel.transform;
        t.DOKill();
        t.localScale = originalScale * 0.85f;
        t.DOScale(originalScale, animDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);

        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.alpha = 0f;
            canvasGroup.DOFade(1f, animDuration).SetUpdate(true);
        }
    }

    public void Close(bool instant = false)
    {
        if (!isOpen || colorRowPanel == null) return;

        isOpen = false;
        LastCloseFrame = Time.frameCount;

        Transform t = colorRowPanel.transform;
        t.DOKill();
        if (canvasGroup != null) canvasGroup.DOKill();

        if (instant)
        {
            colorRowPanel.gameObject.SetActive(false);
            return;
        }

        t.DOScale(originalScale * 0.85f, animDuration * 0.7f)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (!isOpen && colorRowPanel != null)
                {
                    colorRowPanel.gameObject.SetActive(false);
                }
            });

        if (canvasGroup != null)
        {
            canvasGroup.DOFade(0f, animDuration * 0.6f).SetUpdate(true);
        }
    }

    public void SelectSwatch(int index)
    {
        if (swatches == null || index < 0 || index >= swatches.Length) return;

        selectedIndex = index;
        selectedColor = swatches[index].color;
        selectedColor.a = 1f;

        PushColorToPainters(selectedColor);
        UpdateSelectionHighlights();

        // Hide the color row so the spray paint can resumes following the cursor
        Close(instant: false);

        // Update tooltip to say "Picked Color" briefly
        if (WorkbenchHoverTooltip.Instance != null)
        {
            WorkbenchHoverTooltip.Instance.ShowTemporaryStatus(pickedColorTooltip, pickedTooltipDuration);
        }
    }

    private void PushColorToPainters(Color color)
    {
        SurfacePainting.GlobalPaintColor = color;
        foreach (SurfacePainting painter in FindObjectsByType<SurfacePainting>(FindObjectsSortMode.None))
        {
            if (painter != null)
            {
                painter.SetPaintColor(color);
            }
        }
    }

    private void UpdateSelectionHighlights()
    {
        if (swatchOutlines == null) return;
        for (int i = 0; i < swatchOutlines.Length; i++)
        {
            if (swatchOutlines[i] != null)
            {
                swatchOutlines[i].color = (i == selectedIndex) ? Color.white : new Color(1f, 1f, 1f, 0.25f);
            }
        }
    }

    private void PositionPanelAtScreenPoint(Vector2 screenPos)
    {
        if (colorRowPanel == null) return;

        float scaleFactor = 1f;
        Canvas parentCanvas = colorRowPanel.GetComponentInParent<Canvas>();
        if (parentCanvas != null) scaleFactor = parentCanvas.scaleFactor;

        Vector2 scaledSize = colorRowPanel.rect.size * scaleFactor;
        float halfW = scaledSize.x * 0.5f;
        float halfH = scaledSize.y * 0.5f;

        // Center horizontally on mousePos, sit slightly above the cursor so it's immediately clickable
        float x = Mathf.Clamp(screenPos.x, halfW + screenEdgePadding, Mathf.Max(halfW + screenEdgePadding, Screen.width - halfW - screenEdgePadding));
        float y = Mathf.Clamp(screenPos.y + halfH + 14f, halfH + screenEdgePadding, Mathf.Max(halfH + screenEdgePadding, Screen.height - halfH - screenEdgePadding));

        colorRowPanel.pivot = new Vector2(0.5f, 0.5f);
        colorRowPanel.position = new Vector3(x, y, 0f);
    }

    private void EnsureColorRowUI()
    {
        if (colorRowPanel != null)
        {
            if (canvasGroup == null)
            {
                canvasGroup = colorRowPanel.GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = colorRowPanel.gameObject.AddComponent<CanvasGroup>();
            }

            if (customSwatchButtons != null && customSwatchButtons.Length > 0)
            {
                int count = Mathf.Min(customSwatchButtons.Length, swatches.Length);
                for (int i = 0; i < count; i++)
                {
                    if (customSwatchButtons[i] == null) continue;
                    int idx = i;
                    customSwatchButtons[i].onClick.RemoveAllListeners();
                    customSwatchButtons[i].onClick.AddListener(() => SelectSwatch(idx));
                    Image img = customSwatchButtons[i].GetComponent<Image>();
                    if (img != null) img.color = swatches[i].color;
                }
            }
            return;
        }

        // Auto-build clean Screen-Space Overlay row of 7 rainbow color squares
        GameObject canvasObj = new GameObject("PaintColorRowCanvas");
        runtimeCanvas = canvasObj.AddComponent<Canvas>();
        runtimeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        runtimeCanvas.sortingOrder = canvasSortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject panelObj = new GameObject("RainbowColorRowPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);
        colorRowPanel = panelObj.AddComponent<RectTransform>();
        colorRowPanel.anchorMin = Vector2.zero;
        colorRowPanel.anchorMax = Vector2.zero;
        colorRowPanel.pivot = new Vector2(0.5f, 0.5f);

        Image bg = panelObj.AddComponent<Image>();
        bg.color = panelBackgroundColor;

        canvasGroup = panelObj.AddComponent<CanvasGroup>();

        HorizontalLayoutGroup layout = panelObj.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = swatchSpacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = panelObj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        swatchOutlines = new Image[swatches.Length];
        for (int i = 0; i < swatches.Length; i++)
        {
            int idx = i;

            GameObject borderObj = new GameObject($"Swatch_{swatches[i].colorName}");
            borderObj.transform.SetParent(panelObj.transform, false);
            RectTransform borderRt = borderObj.AddComponent<RectTransform>();
            borderRt.sizeDelta = new Vector2(swatchSize + 4f, swatchSize + 4f);

            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = new Color(1f, 1f, 1f, 0.25f);
            swatchOutlines[i] = borderImg;

            GameObject btnObj = new GameObject("ColorSquare");
            btnObj.transform.SetParent(borderObj.transform, false);
            RectTransform btnRt = btnObj.AddComponent<RectTransform>();
            btnRt.anchorMin = Vector2.zero;
            btnRt.anchorMax = Vector2.one;
            btnRt.offsetMin = new Vector2(2f, 2f);
            btnRt.offsetMax = new Vector2(-2f, -2f);

            Image swatchImg = btnObj.AddComponent<Image>();
            swatchImg.color = swatches[i].color;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = swatchImg;
            btn.onClick.AddListener(() => SelectSwatch(idx));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(colorRowPanel);
    }
}
