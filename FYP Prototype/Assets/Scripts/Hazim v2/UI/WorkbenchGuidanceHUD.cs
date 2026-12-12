using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Module 2: Level 2 Workbench View HUD.
/// Displays a Top-Left live 5-step appliance repair checklist, Top-Right Delivery Shop pill,
/// and Bottom-Center Dynamic Control Strip that adapts to the currently held workbench tool.
/// </summary>
public class WorkbenchGuidanceHUD : MonoBehaviour
{
    [Header("Root & Dependencies")]
    public GameObject workbenchHudRoot;
    public WorkshopViewManager viewManager;
    public JobManager jobManager;
    public WorkbenchToolController toolController;

    [Header("Top-Left Appliance Repair Checklist")]
    public GameObject checklistCardRoot;
    public TMP_Text checklistTitleText;
    public TMP_Text checklistCountText;
    [Tooltip("5 step label TMP_Texts in order: 0=Bolts, 1=Back Cover, 2=Broken Part, 3=Clean Dirt, 4=Reassemble.")]
    public TMP_Text[] stepLabelTexts = new TMP_Text[5];
    [Tooltip("Optional 5 checkbox mark TMP_Texts ('✓' or empty) matching stepLabelTexts.")]
    public TMP_Text[] stepCheckTexts = new TMP_Text[5];
    [Tooltip("Optional 5 checkbox background Images matching stepLabelTexts.")]
    public Image[] stepCheckBoxes = new Image[5];

    [Header("Top-Right Shift Timer Card (Workbench View)")]
    [Tooltip("Display the live shift countdown timer on WorkbenchGuidanceHUD while in Workbench View.")]
    public bool showShiftTimerInWorkbench = true;
    [Tooltip("Automatically place a 3D digital clock prop on the workbench if none is already present in the scene.")]
    public bool autoSpawnWorkbenchDigitalClock = true;
    public GameObject workbenchTimerCardRoot;
    public TMP_Text workbenchDayText;
    public TMP_Text workbenchTimerText;

    [Header("Top-Right Delivery Shop Pill")]
    public GameObject deliverToCardRoot;
    public Image shopPillBackground;
    public Image shopPillDot;
    public TMP_Text shopPillText;

    [Header("Part Sourcing Hint Card (Shop vs. Salvage Locker)")]
    [Tooltip("Shown once the back panel is removed until the replacement part is installed.")]
    public bool showPartSourceHint = true;
    public GameObject partSourceHintCardRoot;
    public TMP_Text partSourceHintTitleText;
    public TMP_Text partSourceHintBodyText;
    public string partSourceHintTitle = "▸ NEED A GOOD PART?";
    [TextArea(3, 6)]
    public string partSourceHintBody =
        "• <color=#5CFF8A><b>Buy</b></color> from Computer Shop (<color=#FFB84D>$</color>)\n" +
        "• <color=#5CFF8A><b>Salvage</b></color> from Donor Item at Locker (Free)\n" +
        "<color=#A8D4B5>Press <color=#5CFF8A><b>[TAB]</b></color> to open Parts Drawer</color>";

    [Header("Bottom-Center Dynamic Control Strip")]
    public TMP_Text controlStripText;

    [Header("Colors")]
    public Color completeColor = new Color(0.3608f, 1f, 0.5412f, 1f);     // #5CFF8A
    public Color inProgressColor = new Color(1f, 0.7216f, 0.302f, 1f);    // #FFB84D
    public Color activeTextColor = new Color(0.9098f, 1f, 0.9412f, 1f);   // #E8FFF0
    public Color doneTextColor = new Color(0.4039f, 0.5686f, 0.4588f, 1f); // #679175
    public Color emptyBoxColor = new Color(0.0431f, 0.1216f, 0.0706f, 1f); // #0B1F12
    public Color lowTimeWarningColor = new Color(1f, 0.25f, 0.25f, 1f);    // #FF4040

    private bool hasOpenedCoverOnce = false;
    private GameObject lastTrackedItem = null;
    private ShiftTimerManager shiftTimerManager;
    private float penaltyFlashTimer = 0f;
    private Vector2 originalDeliverCardPos;
    private bool cachedDeliverCardPos = false;
    private bool runtimeTimerCardCreated = false;

    private void OnEnable()
    {
        ShiftTimerManager.OnTimePenaltyApplied += HandleTimePenaltyApplied;
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnTimePenaltyApplied -= HandleTimePenaltyApplied;
    }

    private void HandleTimePenaltyApplied(float seconds)
    {
        penaltyFlashTimer = 1.0f;
    }

    private void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (toolController == null) toolController = WorkbenchToolController.Instance != null ? WorkbenchToolController.Instance : FindFirstObjectByType<WorkbenchToolController>();
        shiftTimerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();

        if (deliverToCardRoot != null)
        {
            RectTransform drt = deliverToCardRoot.GetComponent<RectTransform>();
            if (drt != null)
            {
                originalDeliverCardPos = drt.anchoredPosition;
                cachedDeliverCardPos = true;
            }
        }

        if (autoSpawnWorkbenchDigitalClock)
        {
            WorkbenchDigitalClock.EnsureClockOnWorkbench(viewManager);
        }

        if (workbenchHudRoot != null) workbenchHudRoot.SetActive(false);
    }

    private void Update()
    {
        bool inWorkbench = viewManager != null && viewManager.IsInWorkshopMode && !viewManager.IsTransitioning;
        bool tutorialOpen = WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning;
        bool show = inWorkbench && !tutorialOpen;

        if (workbenchHudRoot != null && workbenchHudRoot.activeSelf != show)
        {
            workbenchHudRoot.SetActive(show);
        }

        if (!show) return;

        UpdateWorkbenchShiftTimer();
        UpdateApplianceChecklistAndShop();
        UpdateDynamicControlStrip();
    }

    private void UpdateWorkbenchShiftTimer()
    {
        if (!showShiftTimerInWorkbench)
        {
            if (workbenchTimerCardRoot != null && workbenchTimerCardRoot.activeSelf)
                workbenchTimerCardRoot.SetActive(false);
            return;
        }

        if (workbenchTimerCardRoot == null)
        {
            EnsureRuntimeWorkbenchTimerCard();
        }
        if (workbenchTimerCardRoot == null) return;

        if (!workbenchTimerCardRoot.activeSelf) workbenchTimerCardRoot.SetActive(true);

        if (shiftTimerManager == null)
        {
            shiftTimerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (shiftTimerManager != null)
        {
            if (workbenchDayText != null)
            {
                int dayNum = shiftTimerManager.CurrentConfig != null ? shiftTimerManager.CurrentConfig.dayNumber : 1;
                workbenchDayText.text = $"DAY {dayNum}";
            }

            if (workbenchTimerText != null)
            {
                float rem = Mathf.Max(0f, shiftTimerManager.TimeRemaining);
                int mins = Mathf.FloorToInt(rem / 60f);
                int secs = Mathf.FloorToInt(rem % 60f);
                workbenchTimerText.text = string.Format("{0:00}:{1:00}", mins, secs);

                if (penaltyFlashTimer > 0f)
                {
                    penaltyFlashTimer -= Time.deltaTime;
                    workbenchTimerText.color = lowTimeWarningColor;
                }
                else if (shiftTimerManager.CurrentState != ShiftTimerManager.ShiftState.NotStarted && shiftTimerManager.IsLowTime && rem > 0f)
                {
                    float sine = (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f;
                    workbenchTimerText.color = Color.Lerp(completeColor, lowTimeWarningColor, sine);
                }
                else
                {
                    workbenchTimerText.color = completeColor;
                }
            }
        }

        // Offset standalone DeliverToCard below the runtime timer card so they never overlap
        if (runtimeTimerCardCreated && deliverToCardRoot != null && cachedDeliverCardPos)
        {
            RectTransform drt = deliverToCardRoot.GetComponent<RectTransform>();
            if (drt != null && deliverToCardRoot.transform.parent == workbenchHudRoot.transform)
            {
                drt.anchoredPosition = new Vector2(originalDeliverCardPos.x, originalDeliverCardPos.y - 78f);
            }
        }
    }

    private void EnsureRuntimeWorkbenchTimerCard()
    {
        if (workbenchTimerCardRoot != null || workbenchHudRoot == null) return;

        GameObject card = new GameObject("WorkbenchShiftTimerCard", typeof(RectTransform));
        card.transform.SetParent(workbenchHudRoot.transform, false);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -24f);

        Image bg = card.AddComponent<Image>();
        Image sourceBg = deliverToCardRoot != null
            ? deliverToCardRoot.GetComponent<Image>()
            : (checklistCardRoot != null ? checklistCardRoot.GetComponent<Image>() : null);
        if (sourceBg != null && sourceBg.sprite != null)
        {
            bg.sprite = sourceBg.sprite;
            bg.type = sourceBg.type;
            bg.color = sourceBg.color;
        }
        else
        {
            bg.color = new Color(0.0431f, 0.1216f, 0.0706f, 0.94f);
        }
        bg.raycastTarget = false;

        HorizontalLayoutGroup hlg = card.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(16, 16, 10, 10);
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_FontAsset sharedFont = checklistTitleText != null ? checklistTitleText.font : (shopPillText != null ? shopPillText.font : null);

        // Day column
        GameObject dayCol = new GameObject("DayCol", typeof(RectTransform));
        dayCol.transform.SetParent(card.transform, false);
        VerticalLayoutGroup dayVlg = dayCol.AddComponent<VerticalLayoutGroup>();
        dayVlg.spacing = 2f;
        dayVlg.childControlWidth = true;
        dayVlg.childControlHeight = true;

        TextMeshProUGUI dayK = CreateRuntimeTimerTMP(dayCol.transform, "K", "SHIFT", 10f, FontStyles.Bold, doneTextColor, sharedFont);
        dayK.textWrappingMode = TextWrappingModes.NoWrap;
        TextMeshProUGUI dayV = CreateRuntimeTimerTMP(dayCol.transform, "V", "DAY 1", 15f, FontStyles.Bold, activeTextColor, sharedFont);
        dayV.textWrappingMode = TextWrappingModes.NoWrap;

        // Vertical divider
        GameObject div = new GameObject("Divider", typeof(RectTransform));
        div.transform.SetParent(card.transform, false);
        Image divImg = div.AddComponent<Image>();
        divImg.color = new Color(0.3608f, 1f, 0.5412f, 0.28f);
        divImg.raycastTarget = false;
        LayoutElement divLe = div.AddComponent<LayoutElement>();
        divLe.minWidth = 1f;
        divLe.preferredWidth = 1f;
        divLe.minHeight = 28f;
        divLe.preferredHeight = 28f;

        // Time column
        GameObject timeCol = new GameObject("TimeCol", typeof(RectTransform));
        timeCol.transform.SetParent(card.transform, false);
        VerticalLayoutGroup timeVlg = timeCol.AddComponent<VerticalLayoutGroup>();
        timeVlg.spacing = 2f;
        timeVlg.childControlWidth = true;
        timeVlg.childControlHeight = true;

        TextMeshProUGUI timeK = CreateRuntimeTimerTMP(timeCol.transform, "K", "TIME LEFT", 10f, FontStyles.Bold, doneTextColor, sharedFont);
        timeK.textWrappingMode = TextWrappingModes.NoWrap;
        TextMeshProUGUI timeV = CreateRuntimeTimerTMP(timeCol.transform, "V", "03:00", 17f, FontStyles.Bold, completeColor, sharedFont);
        timeV.textWrappingMode = TextWrappingModes.NoWrap;

        workbenchTimerCardRoot = card;
        workbenchDayText = dayV;
        workbenchTimerText = timeV;
        runtimeTimerCardCreated = true;
    }

    private static TextMeshProUGUI CreateRuntimeTimerTMP(Transform parent, string name, string text, float size, FontStyles style, Color color, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void UpdateApplianceChecklistAndShop()
    {
        bool hasJob = jobManager != null && jobManager.HasActiveCustomerJob() && jobManager.currentActiveItem != null;

        if (checklistCardRoot != null) checklistCardRoot.SetActive(hasJob);
        if (deliverToCardRoot != null) deliverToCardRoot.SetActive(hasJob && jobManager.CurrentActiveJobData != null);

        if (!hasJob)
        {
            if (partSourceHintCardRoot != null) partSourceHintCardRoot.SetActive(false);
            lastTrackedItem = null;
            hasOpenedCoverOnce = false;
            return;
        }

        GameObject itemObj = jobManager.currentActiveItem;
        if (itemObj != lastTrackedItem)
        {
            lastTrackedItem = itemObj;
            hasOpenedCoverOnce = false;
        }

        ItemData job = jobManager.CurrentActiveJobData;
        string cleanName = job != null ? ShopDeliveryPopupUI.CleanDisplayName(job.itemName) : "APPLIANCE";

        // Update Top-Right Delivery Shop Pill
        if (job != null)
        {
            if (shopPillText != null) shopPillText.text = job.GetDestinationShopDisplayName();
            string hex = job.GetMarkerColorHex();
            if (ColorUtility.TryParseHtmlString($"#{hex}", out Color shopColor))
            {
                if (shopPillDot != null) shopPillDot.color = shopColor;
                if (shopPillBackground != null)
                {
                    shopPillBackground.color = new Color(shopColor.r * 0.22f, shopColor.g * 0.22f, shopColor.b * 0.22f, 0.92f);
                }
            }
        }

        // Inspect live repair state
        ItemStateManager state = itemObj.GetComponent<ItemStateManager>();
        DisassemblyController disasm = itemObj.GetComponent<DisassemblyController>();
        SurfaceCleaning cleaning = itemObj.GetComponent<SurfaceCleaning>();

        bool coverAttached = state == null || state.IsCoverAttached();
        if (!coverAttached) hasOpenedCoverOnce = true;

        int totalBolts = disasm != null ? disasm.totalBolts : 0;
        int removedBolts = (disasm != null && disasm.IsUnscrewing)
            ? Mathf.Clamp(totalBolts - disasm.remainingParts, 0, totalBolts)
            : totalBolts;

        bool step1BoltsDone = hasOpenedCoverOnce || (disasm != null && (!disasm.IsUnscrewing || disasm.remainingParts <= 0));
        bool step2CoverDone = hasOpenedCoverOnce;
        bool step3PartsDone = state != null && state.AreAllInternalPartsInstalled() && (hasOpenedCoverOnce || state.IsPhysicallyAssembled());
        bool step4CleanDone = state == null || state.IsSurfaceCleaned();
        bool step5ReassembleDone = step3PartsDone && state != null && state.IsPhysicallyAssembled();

        int dirtPctLeft = 0;
        if (!step4CleanDone && cleaning != null)
        {
            float req = Mathf.Max(0.01f, cleaning.RequiredCleanProgress);
            dirtPctLeft = Mathf.Clamp(Mathf.RoundToInt((1f - Mathf.Clamp01(cleaning.cleanProgress / req)) * 100f), 1, 100);
        }

        string boltLabel = (totalBolts > 0 && !step1BoltsDone)
            ? $"Remove Bolts ({removedBolts}/{totalBolts})"
            : (totalBolts > 0 ? $"Remove Bolts ({totalBolts}/{totalBolts})" : "Remove Bolts");

        string cleanLabel = step4CleanDone ? "Clean Dirt" : $"Clean Dirt ({dirtPctLeft}% left)";

        string[] labels =
        {
            boltLabel,
            "Remove Back Cover",
            "Replace Broken Part",
            cleanLabel,
            "Reassemble & Tighten"
        };

        bool[] states =
        {
            step1BoltsDone,
            step2CoverDone,
            step3PartsDone,
            step4CleanDone,
            step5ReassembleDone
        };

        int doneCount = 0;
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i]) doneCount++;
            ApplyStepVisual(i, labels[i], states[i]);
        }

        if (checklistTitleText != null) checklistTitleText.text = $"{cleanName.ToUpperInvariant()} REPAIR";
        if (checklistCountText != null)
        {
            checklistCountText.text = $"{doneCount} / {states.Length}";
            checklistCountText.color = doneCount >= states.Length ? completeColor : inProgressColor;
        }

        UpdatePartSourceHintCard(hasOpenedCoverOnce && !step3PartsDone);
    }

    private void UpdatePartSourceHintCard(bool shouldShow)
    {
        bool visible = showPartSourceHint && shouldShow;
        if (visible && partSourceHintCardRoot == null)
        {
            EnsureRuntimePartSourceHintCard();
        }

        if (partSourceHintCardRoot == null) return;

        if (partSourceHintCardRoot.activeSelf != visible)
        {
            partSourceHintCardRoot.SetActive(visible);
        }

        if (!visible) return;

        if (partSourceHintTitleText != null) partSourceHintTitleText.text = partSourceHintTitle;
        if (partSourceHintBodyText != null) partSourceHintBodyText.text = partSourceHintBody;
    }

    /// <summary>
    /// Fallback if WorkbenchHUD_Canvas has not been rebuilt with Module2HUDBuilder yet:
    /// creates a CRT-styled hint card directly below checklistCardRoot at runtime.
    /// </summary>
    private void EnsureRuntimePartSourceHintCard()
    {
        if (partSourceHintCardRoot != null || workbenchHudRoot == null) return;

        GameObject card = new GameObject("PartSourceHintCard", typeof(RectTransform));
        card.transform.SetParent(workbenchHudRoot.transform, false);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);

        float width = 300f;
        float topY = -260f;
        if (checklistCardRoot != null)
        {
            RectTransform checkRt = checklistCardRoot.GetComponent<RectTransform>();
            if (checkRt != null)
            {
                width = Mathf.Max(260f, checkRt.rect.width > 0f ? checkRt.rect.width : checkRt.sizeDelta.x);
                float checkHeight = checkRt.rect.height > 0f ? checkRt.rect.height : 220f;
                topY = checkRt.anchoredPosition.y - checkHeight - 12f;
            }
        }
        rt.anchoredPosition = new Vector2(24f, topY);
        rt.sizeDelta = new Vector2(width, 110f);

        Image bg = card.AddComponent<Image>();
        Image sourceBg = checklistCardRoot != null ? checklistCardRoot.GetComponent<Image>() : null;
        if (sourceBg != null && sourceBg.sprite != null)
        {
            bg.sprite = sourceBg.sprite;
            bg.type = sourceBg.type;
            bg.color = sourceBg.color;
        }
        else
        {
            bg.color = new Color(0.0431f, 0.1216f, 0.0706f, 0.94f);
        }
        bg.raycastTarget = false;

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 12, 12);
        vlg.spacing = 6f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_FontAsset sharedFont = checklistTitleText != null ? checklistTitleText.font : null;

        GameObject titleObj = new GameObject("HintTitle", typeof(RectTransform));
        titleObj.transform.SetParent(card.transform, false);
        TextMeshProUGUI titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) titleTmp.font = sharedFont;
        titleTmp.text = partSourceHintTitle;
        titleTmp.fontSize = 13f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = inProgressColor;
        titleTmp.alignment = TextAlignmentOptions.Left;
        titleTmp.raycastTarget = false;

        GameObject bodyObj = new GameObject("HintBody", typeof(RectTransform));
        bodyObj.transform.SetParent(card.transform, false);
        TextMeshProUGUI bodyTmp = bodyObj.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) bodyTmp.font = sharedFont;
        bodyTmp.text = partSourceHintBody;
        bodyTmp.fontSize = 12.5f;
        bodyTmp.color = activeTextColor;
        bodyTmp.alignment = TextAlignmentOptions.Left;
        bodyTmp.lineSpacing = 4f;
        bodyTmp.raycastTarget = false;

        partSourceHintCardRoot = card;
        partSourceHintTitleText = titleTmp;
        partSourceHintBodyText = bodyTmp;
        card.SetActive(false);
    }

    private void ApplyStepVisual(int index, string label, bool done)
    {
        if (stepLabelTexts != null && index < stepLabelTexts.Length && stepLabelTexts[index] != null)
        {
            stepLabelTexts[index].text = label;
            stepLabelTexts[index].color = done ? doneTextColor : activeTextColor;
            stepLabelTexts[index].fontStyle = done ? FontStyles.Strikethrough : FontStyles.Normal;
        }

        if (stepCheckTexts != null && index < stepCheckTexts.Length && stepCheckTexts[index] != null)
        {
            stepCheckTexts[index].text = done ? "✓" : "";
            stepCheckTexts[index].color = new Color(0.0196f, 0.0706f, 0.0353f, 1f);
        }

        if (stepCheckBoxes != null && index < stepCheckBoxes.Length && stepCheckBoxes[index] != null)
        {
            stepCheckBoxes[index].color = done ? completeColor : emptyBoxColor;
        }
    }

    private void UpdateDynamicControlStrip()
    {
        if (controlStripText == null) return;

        if (toolController == null) toolController = WorkbenchToolController.Instance;
        WorkbenchPhysicalTool held = toolController != null ? toolController.HeldTool : null;

        if (held == null)
        {
            controlStripText.text =
                "<color=#5CFF8A><b>[LMB Drag]</b></color> Move   ·   " +
                "<color=#5CFF8A><b>[RMB Drag]</b></color> Rotate   ·   " +
                "<color=#5CFF8A><b>[Scroll]</b></color> Zoom   ·   " +
                "<color=#5CFF8A><b>[SPACE]</b></color> Put Down   ·   " +
                "<color=#5CFF8A><b>[TAB]</b></color> Parts Drawer   ·   " +
                "<color=#5CFF8A><b>[E]</b></color> Exit";
            return;
        }

        switch (held.toolKind)
        {
            case WorkbenchToolKind.Screwdriver:
                controlStripText.text =
                    "<color=#5CFF8A><b>[Hold LMB]</b></color> Unscrew / Tighten Bolt   ·   " +
                    "<color=#5CFF8A><b>[RMB Drag]</b></color> Rotate Item   ·   " +
                    "<color=#5CFF8A><b>[SPACE]</b></color> Return Screwdriver   ·   " +
                    "<color=#5CFF8A><b>[E]</b></color> Exit";
                break;

            case WorkbenchToolKind.CleaningCloth:
                controlStripText.text =
                    "<color=#5CFF8A><b>[LMB Drag]</b></color> Scrub Dirt   ·   " +
                    "<color=#5CFF8A><b>[RMB Drag]</b></color> Rotate Item   ·   " +
                    "<color=#5CFF8A><b>[SPACE]</b></color> Put Down Cloth   ·   " +
                    "<color=#5CFF8A><b>[E]</b></color> Exit";
                break;

            case WorkbenchToolKind.SprayPaint:
                controlStripText.text =
                    "<color=#5CFF8A><b>[Hold LMB]</b></color> Spray Paint   ·   " +
                    "<color=#5CFF8A><b>[C]</b></color> Color Wheel   ·   " +
                    "<color=#5CFF8A><b>[RMB Drag]</b></color> Rotate Item   ·   " +
                    "<color=#5CFF8A><b>[SPACE]</b></color> Put Down Can   ·   " +
                    "<color=#5CFF8A><b>[E]</b></color> Exit";
                break;
        }
    }
}
