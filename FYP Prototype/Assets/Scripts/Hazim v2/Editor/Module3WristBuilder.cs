#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// One-click Unity Editor builder for Module 3 (Dual Wrist Holograms: Left Wrist Player Info & Right Wrist Pause).
/// Run via: Tools -> Second Chance UI -> Build Module 3 (Dual Wrist Holograms)
/// Works inside Player Latest Prefab Mode OR in an open scene containing Player Latest.
/// Non-destructive: archives old children into inactive backup folders and preserves all hand poses & FMOD audio bridges.
/// </summary>
public static class Module3WristBuilder
{
    private static readonly Color ColCrtVoid       = Hex("#06120A");
    private static readonly Color ColHoloTint      = new Color(1f, 1f, 1f, 0.94f);
    private static readonly Color ColSurface1      = Hex("#0B1F12");
    private static readonly Color ColSurface2      = Hex("#102C1A");
    private static readonly Color ColPhosphor      = Hex("#5CFF8A");
    private static readonly Color ColAmber         = Hex("#FFB84D");
    private static readonly Color ColCyan          = Hex("#4DF0FF");
    private static readonly Color ColCrimson       = Hex("#FF4D5A");
    private static readonly Color ColTextPrimary   = Hex("#E8FFF0");
    private static readonly Color ColTextSecondary = Hex("#A8D4B5");
    private static readonly Color ColTextMuted     = Hex("#679175");
    private static readonly Color ColBorderSubtle  = new Color(0.3608f, 1f, 0.5412f, 0.24f);
    private static readonly Color ColGreenTagBg    = new Color(0.3608f, 1f, 0.5412f, 0.16f);

    private static TMP_FontAsset monoFont;
    private static Sprite sprHoloGlass, sprCardSubtle, sprBtnPrimary, sprBtnSecondary, sprBtnHover, sprBtnDanger, sprScanlines, sprWhite, sprKnob;

    [MenuItem("Tools/Second Chance UI/Build Module 3 (Dual Wrist Holograms)")]
    public static void BuildModule3WristHolograms()
    {
        LoadAssets();

        // Search inside current Prefab Stage first (ideal for editing Player Latest.prefab), then selected object, then open scene
        Transform searchRoot = null;
        PrefabStage prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefabStage != null)
        {
            searchRoot = prefabStage.prefabContentsRoot.transform;
        }
        else if (Selection.activeGameObject != null)
        {
            searchRoot = Selection.activeGameObject.transform.root;
        }

        GameObject leftCanvas  = FindByName(searchRoot, "Player Info Canvas");
        GameObject rightCanvas = FindByName(searchRoot, "Pause Menu Canvas");

        if (leftCanvas == null && rightCanvas == null)
        {
            EditorUtility.DisplayDialog("Wrist Canvases Not Found",
                "Could not find 'Player Info Canvas' or 'Pause Menu Canvas'.\n\nPlease open the 'Player Latest' prefab (double-click it) or open a scene containing Player Latest, then run this menu again.",
                "OK");
            return;
        }

        int builtCount = 0;
        if (leftCanvas != null)
        {
            BuildLeftWristPlayerInfo(leftCanvas, searchRoot);
            builtCount++;
        }
        if (rightCanvas != null)
        {
            BuildRightWristPause(rightCanvas, searchRoot);
            builtCount++;
        }

        if (prefabStage != null)
        {
            EditorSceneManager.MarkSceneDirty(prefabStage.scene);
        }
        else
        {
            GameObject refObj = leftCanvas != null ? leftCanvas : rightCanvas;
            EditorSceneManager.MarkSceneDirty(refObj.scene);
        }

        Debug.Log($"[Module3WristBuilder] Successfully built {builtCount} wrist hologram canvas(es) (Left={leftCanvas != null}, Right={rightCanvas != null}). Old UI safely archived under inactive backup folders.");
    }

    // =========================================================================
    // LEFT WRIST — PLAYER INFO (TAB)
    // =========================================================================
    private static void BuildLeftWristPlayerInfo(GameObject canvasObj, Transform searchRoot)
    {
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 3 Left Wrist Player Info");

        DiegeticTabUI tabUI = FindComponentInScope<DiegeticTabUI>(canvasObj, searchRoot);
        if (tabUI == null) tabUI = Undo.AddComponent<DiegeticTabUI>(canvasObj);

        // Try to preserve an existing portrait sprite before archiving legacy UI
        Sprite existingPortrait = FindExistingPortraitSprite(canvasObj.transform);

        ArchiveLegacyChildren(canvasObj.transform, "HoloRoot_Left", "_LegacyLeftWrist_Backup");

        // Build at crisp 680x440 virtual resolution, scaled to fit Player Info Canvas exactly
        GameObject holoRoot = CreateScaledHoloRoot("HoloRoot_Left", canvasObj, 680f, 440f, out CanvasGroup holoCG);

        VerticalLayoutGroup rootVLG = holoRoot.AddComponent<VerticalLayoutGroup>();
        rootVLG.padding = new RectOffset(20, 20, 18, 18);
        rootVLG.spacing = 12f;
        rootVLG.childControlWidth = true;
        rootVLG.childControlHeight = true;
        rootVLG.childForceExpandWidth = true;
        rootVLG.childForceExpandHeight = false;

        // ---- HEADER (Portrait | StatsCol | ShiftTimer) ----
        GameObject header = CreateUIObject("Header", holoRoot.transform);
        HorizontalLayoutGroup headHLG = header.AddComponent<HorizontalLayoutGroup>();
        headHLG.spacing = 14f;
        headHLG.childAlignment = TextAnchor.MiddleLeft;
        headHLG.childControlWidth = true;
        headHLG.childControlHeight = true;
        headHLG.childForceExpandWidth = false;
        headHLG.childForceExpandHeight = false;
        AddLE(header, minH: 92f, prefH: 92f, flexH: 0f);

        // Portrait (68x68, flexW: 0)
        GameObject portraitBox = CreateUIObject("Portrait", header.transform);
        ApplySliced(portraitBox.AddComponent<Image>(), sprCardSubtle, Color.white);
        AddLE(portraitBox, minW: 68f, prefW: 68f, flexW: 0f, minH: 68f, prefH: 68f, flexH: 0f);
        if (existingPortrait != null)
        {
            GameObject pImgObj = CreateUIObject("PortraitImage", portraitBox.transform);
            StretchFull(pImgObj.GetComponent<RectTransform>(), 3f);
            Image pImg = pImgObj.AddComponent<Image>();
            pImg.sprite = existingPortrait;
            pImg.preserveAspect = true;
            pImg.raycastTarget = false;
        }
        else
        {
            TMP_Text pTxt = CreateTMP(portraitBox.transform, "PortraitPlaceholder", "TECH\nID", 12, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
            StretchFull(pTxt.rectTransform);
        }

        // Middle Stats Column
        GameObject statsCol = CreateUIObject("StatsCol", header.transform);
        VerticalLayoutGroup statsVLG = statsCol.AddComponent<VerticalLayoutGroup>();
        statsVLG.spacing = 6f;
        statsVLG.childControlWidth = true;
        statsVLG.childControlHeight = true;
        statsVLG.childForceExpandWidth = true;
        statsVLG.childForceExpandHeight = false;
        AddLE(statsCol, flexW: 1f);

        // Row 1: Day | Cash | Tier
        GameObject topRow = CreateUIObject("TopRow", statsCol.transform);
        HorizontalLayoutGroup topHLG = topRow.AddComponent<HorizontalLayoutGroup>();
        topHLG.spacing = 12f;
        topHLG.childAlignment = TextAnchor.MiddleLeft;
        topHLG.childControlWidth = true;
        topHLG.childControlHeight = true;
        topHLG.childForceExpandWidth = false;

        TMP_Text dayText  = CreateTMP(topRow.transform, "DayText", "Day 1", 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        TMP_Text cashText = CreateTMP(topRow.transform, "CashText", "Cash: $0", 14, FontStyles.Bold, ColAmber, TextAlignmentOptions.Left);
        TMP_Text tierText = CreateTMP(topRow.transform, "TierText", "Apprentice", 13, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);

        // Row 2: Rent Quota + Progress Bar
        GameObject quotaRow = CreateUIObject("QuotaRow", statsCol.transform);
        HorizontalLayoutGroup quotaHLG = quotaRow.AddComponent<HorizontalLayoutGroup>();
        quotaHLG.spacing = 10f;
        quotaHLG.childAlignment = TextAnchor.MiddleLeft;
        quotaHLG.childControlWidth = true;
        quotaHLG.childControlHeight = true;
        quotaHLG.childForceExpandWidth = false;

        TMP_Text rentText = CreateTMP(quotaRow.transform, "RentQuotaText", "Rent Quota: $0 / $50", 12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        Image rentFill = CreateProgressBar(quotaRow.transform, "RentBar", 130f, 9f, ColAmber);

        // Row 3: Single-line Job + Shop Pill (with RectMask2D so it NEVER clips into Tasks!)
        GameObject jobRow = CreateUIObject("JobRow", statsCol.transform);
        jobRow.AddComponent<RectMask2D>();
        HorizontalLayoutGroup jobHLG = jobRow.AddComponent<HorizontalLayoutGroup>();
        jobHLG.spacing = 6f;
        jobHLG.childAlignment = TextAnchor.MiddleLeft;
        jobHLG.childControlWidth = true;
        jobHLG.childControlHeight = true;
        jobHLG.childForceExpandWidth = false;
        AddLE(jobRow, minH: 24f, prefH: 24f);

        TMP_Text jobPrefix = CreateTMP(jobRow.transform, "JobPrefix", "Job:", 12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
        jobPrefix.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_Text jobItemTxt = CreateTMP(jobRow.transform, "ActiveJobItemText", "None (Visit PC)", 12, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        jobItemTxt.textWrappingMode = TextWrappingModes.NoWrap;
        jobItemTxt.overflowMode = TextOverflowModes.Ellipsis;

        TMP_Text arrowTxt = CreateTMP(jobRow.transform, "ArrowText", "→", 12, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Center);
        arrowTxt.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject shopPill = CreateUIObject("ShopPill", jobRow.transform);
        Image shopPillBg = shopPill.AddComponent<Image>();
        ApplySliced(shopPillBg, sprCardSubtle, ColSurface2);
        HorizontalLayoutGroup spHLG = shopPill.AddComponent<HorizontalLayoutGroup>();
        spHLG.padding = new RectOffset(8, 8, 3, 3);
        spHLG.spacing = 5f;
        spHLG.childAlignment = TextAnchor.MiddleLeft;
        spHLG.childControlWidth = true;
        spHLG.childControlHeight = true;
        shopPill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject dotObj = CreateUIObject("ShopDot", shopPill.transform);
        Image shopDot = dotObj.AddComponent<Image>();
        shopDot.sprite = sprKnob;
        shopDot.color = ColPhosphor;
        shopDot.raycastTarget = false;
        AddLE(dotObj, minW: 8f, prefW: 8f, minH: 8f, prefH: 8f);

        TMP_Text shopPillTxt = CreateTMP(shopPill.transform, "ShopPillText", "Shop", 11, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        shopPillTxt.textWrappingMode = TextWrappingModes.NoWrap;

        // Right Shift Timer Box (fixed 136px, flexW: 0)
        GameObject timerBox = CreateUIObject("TimerBox", header.transform);
        ApplySliced(timerBox.AddComponent<Image>(), sprCardSubtle, Color.white);
        VerticalLayoutGroup tVLG = timerBox.AddComponent<VerticalLayoutGroup>();
        tVLG.padding = new RectOffset(10, 10, 10, 10);
        tVLG.spacing = 4f;
        tVLG.childAlignment = TextAnchor.MiddleCenter;
        tVLG.childControlWidth = true;
        tVLG.childControlHeight = true;
        AddLE(timerBox, minW: 136f, prefW: 136f, flexW: 0f, minH: 74f, prefH: 74f, flexH: 0f);

        CreateTMP(timerBox.transform, "TimerLabel", "SHIFT TIMER", 10, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Center);
        TMP_Text timerVal = CreateTMP(timerBox.transform, "TimerVal", "03:00", 24, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);

        CreateDivider(holoRoot.transform);

        // ---- BODY (Left ContentPanel | Right TabColumn) ----
        GameObject body = CreateUIObject("Body", holoRoot.transform);
        HorizontalLayoutGroup bodyHLG = body.AddComponent<HorizontalLayoutGroup>();
        bodyHLG.spacing = 12f;
        bodyHLG.childControlWidth = true;
        bodyHLG.childControlHeight = true;
        bodyHLG.childForceExpandWidth = false;
        bodyHLG.childForceExpandHeight = true;
        AddLE(body, flexH: 1f);

        GameObject contentPanel = CreateUIObject("ContentPanel", body.transform);
        ApplySliced(contentPanel.AddComponent<Image>(), sprCardSubtle, Color.white);
        AddLE(contentPanel, minW: 480f, prefW: 516f, flexW: 1f);

        // SubPanel 1 — Tasks
        GameObject sub1 = CreateUIObject("SubPanel1_Tasks", contentPanel.transform);
        StretchFull(sub1.GetComponent<RectTransform>(), 14f);
        sub1.AddComponent<CanvasGroup>();
        VerticalLayoutGroup s1VLG = sub1.AddComponent<VerticalLayoutGroup>();
        s1VLG.spacing = 8f;
        s1VLG.childControlWidth = true;
        s1VLG.childControlHeight = true;
        s1VLG.childForceExpandWidth = true;
        s1VLG.childForceExpandHeight = false;

        CreateTMP(sub1.transform, "TasksHeader", "DAILY TASKS", 12, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Left);
        TMP_Text dailyTasksTxt = CreateTMP(sub1.transform, "DailyTasksText",
            "• Accept a repair job from the PC\n• Repair the item on the Workbench\n• Deliver to the matching colored shop\n• Meet daily rent quota before 00:00",
            14, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.TopLeft);
        dailyTasksTxt.lineSpacing = 10f;
        AddLE(dailyTasksTxt.gameObject, flexH: 1f);

        // SubPanel 2 — Levels & XP Bar
        GameObject sub2 = CreateUIObject("SubPanel2_Levels", contentPanel.transform);
        StretchFull(sub2.GetComponent<RectTransform>(), 14f);
        sub2.AddComponent<CanvasGroup>();
        VerticalLayoutGroup s2VLG = sub2.AddComponent<VerticalLayoutGroup>();
        s2VLG.spacing = 12f;
        s2VLG.childAlignment = TextAnchor.MiddleLeft;
        s2VLG.childControlWidth = true;
        s2VLG.childControlHeight = true;
        s2VLG.childForceExpandWidth = true;
        s2VLG.childForceExpandHeight = false;

        GameObject lvlRow = CreateUIObject("LevelHeaderRow", sub2.transform);
        HorizontalLayoutGroup lvlHLG = lvlRow.AddComponent<HorizontalLayoutGroup>();
        lvlHLG.childAlignment = TextAnchor.MiddleLeft;
        lvlHLG.childControlWidth = true;
        lvlHLG.childControlHeight = true;
        lvlHLG.childForceExpandWidth = false;

        TMP_Text curLevelTxt = CreateTMP(lvlRow.transform, "CurrentLevelText", "Level 1", 18, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        AddLE(curLevelTxt.gameObject, flexW: 1f);

        GameObject tierPill = CreateUIObject("TierPill", lvlRow.transform);
        ApplySliced(tierPill.AddComponent<Image>(), sprCardSubtle, ColGreenTagBg);
        HorizontalLayoutGroup tpHLG = tierPill.AddComponent<HorizontalLayoutGroup>();
        tpHLG.padding = new RectOffset(10, 10, 4, 4);
        tpHLG.childControlWidth = true;
        tpHLG.childControlHeight = true;
        tierPill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        TMP_Text subTierTxt = CreateTMP(tierPill.transform, "TierNameText", "Apprentice", 12, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        subTierTxt.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject xpGroup = CreateUIObject("XPGroup", sub2.transform);
        VerticalLayoutGroup xpVLG = xpGroup.AddComponent<VerticalLayoutGroup>();
        xpVLG.spacing = 5f;
        xpVLG.childControlWidth = true;
        xpVLG.childControlHeight = true;
        xpVLG.childForceExpandWidth = true;

        GameObject xpHead = CreateUIObject("XPHeader", xpGroup.transform);
        HorizontalLayoutGroup xphHLG = xpHead.AddComponent<HorizontalLayoutGroup>();
        xphHLG.childControlWidth = true;
        xphHLG.childControlHeight = true;
        xphHLG.childForceExpandWidth = false;
        TMP_Text xpLbl = CreateTMP(xpHead.transform, "XPLabel", "XP Progress", 13, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        AddLE(xpLbl.gameObject, flexW: 1f);
        TMP_Text curXpTxt = CreateTMP(xpHead.transform, "CurrentXpText", "0 / 100 XP", 13, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

        Image xpBarFill = CreateProgressBar(xpGroup.transform, "XPBar", -1f, 14f, ColPhosphor);

        GameObject unlockBox = CreateUIObject("NextUnlockBox", sub2.transform);
        ApplySliced(unlockBox.AddComponent<Image>(), sprCardSubtle, ColSurface2);
        VerticalLayoutGroup uVLG = unlockBox.AddComponent<VerticalLayoutGroup>();
        uVLG.padding = new RectOffset(12, 12, 10, 10);
        uVLG.spacing = 4f;
        uVLG.childControlWidth = true;
        uVLG.childControlHeight = true;
        CreateTMP(unlockBox.transform, "UnlockLabel", "NEXT UNLOCK", 11, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Left);
        TMP_Text accredTxt = CreateTMP(unlockBox.transform, "AccreditationText", "Spray Paint: LOCKED (Req. Lvl 2)", 13, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);

        // SubPanel 3 — Metrics (Unified Monospace Font! 2x2 KPI Grid + Next Milestone Bar)
        GameObject sub3 = CreateUIObject("SubPanel3_Metrics", contentPanel.transform);
        StretchFull(sub3.GetComponent<RectTransform>(), 14f);
        sub3.AddComponent<CanvasGroup>();
        VerticalLayoutGroup s3VLG = sub3.AddComponent<VerticalLayoutGroup>();
        s3VLG.spacing = 10f;
        s3VLG.childAlignment = TextAnchor.MiddleCenter;
        s3VLG.childControlWidth = true;
        s3VLG.childControlHeight = true;
        s3VLG.childForceExpandWidth = true;
        s3VLG.childForceExpandHeight = false;

        GameObject grid = CreateUIObject("MetricsGrid", sub3.transform);
        GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.spacing = new Vector2(8f, 8f);
        glg.cellSize = new Vector2(236f, 64f);
        AddLE(grid, minH: 136f, prefH: 136f);

        TMP_Text mEWaste  = CreateMetricCard(grid.transform, "E-Waste Prevented", "0.00 kg");
        TMP_Text mCarbon  = CreateMetricCard(grid.transform, "Carbon Saved", "0.00 kg CO2");
        TMP_Text mLife    = CreateMetricCard(grid.transform, "Lifespan Added", "+0.0 yrs");
        TMP_Text mParts   = CreateMetricCard(grid.transform, "Parts Reused / Trashed", "0 / 0");

        GameObject msGroup = CreateUIObject("NextMilestoneGroup", sub3.transform);
        VerticalLayoutGroup msVLG = msGroup.AddComponent<VerticalLayoutGroup>();
        msVLG.spacing = 5f;
        msVLG.childControlWidth = true;
        msVLG.childControlHeight = true;
        msVLG.childForceExpandWidth = true;

        GameObject msHead = CreateUIObject("MilestoneHeader", msGroup.transform);
        HorizontalLayoutGroup mshHLG = msHead.AddComponent<HorizontalLayoutGroup>();
        mshHLG.childControlWidth = true;
        mshHLG.childControlHeight = true;
        mshHLG.childForceExpandWidth = false;

        TMP_Text msTitleTxt = CreateTMP(msHead.transform, "NextMilestoneTitle", "Next: First Landfill Save", 12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        AddLE(msTitleTxt.gameObject, flexW: 1f);
        TMP_Text msValTxt = CreateTMP(msHead.transform, "NextMilestoneVal", "0.0 / 3.0 kg", 12, FontStyles.Bold, ColCyan, TextAlignmentOptions.Right);

        Image msBarFill = CreateProgressBar(msGroup.transform, "MilestoneBar", -1f, 10f, ColCyan);

        // Right Tab Column (strictly fixed 112px width, flexW: 0!)
        GameObject tabCol = CreateUIObject("TabColumn", body.transform);
        VerticalLayoutGroup tabVLG = tabCol.AddComponent<VerticalLayoutGroup>();
        tabVLG.spacing = 8f;
        tabVLG.childControlWidth = true;
        tabVLG.childControlHeight = true;
        tabVLG.childForceExpandWidth = true;
        tabVLG.childForceExpandHeight = true;
        AddLE(tabCol, minW: 112f, prefW: 112f, flexW: 0f);

        Button tab1 = CreateWristTabButton(tabCol.transform, "Tab1_Tasks", "Tasks", true);
        Button tab2 = CreateWristTabButton(tabCol.transform, "Tab2_Levels", "Levels", false);
        Button tab3 = CreateWristTabButton(tabCol.transform, "Tab3_Metrics", "Metrics", false);

        AddScanlines(holoRoot.transform);

        // ---- WIRE DiegeticTabUI (Preserving playerHand, handTransform, hand poses & audio bridge!) ----
        SerializedObject tabSO = new SerializedObject(tabUI);
        tabSO.Update();
        SetObj(tabSO, "mainPanel", holoRoot);
        SetObj(tabSO, "subPanel1", sub1);
        SetObj(tabSO, "subPanel2", sub2);
        SetObj(tabSO, "subPanel3", sub3);
        SetObj(tabSO, "tab1Button", tab1);
        SetObj(tabSO, "tab2Button", tab2);
        SetObj(tabSO, "tab3Button", tab3);
        tabSO.FindProperty("applyActiveTabStyling").boolValue = true;
        tabSO.FindProperty("activeTabBgColor").colorValue = ColPhosphor;
        tabSO.FindProperty("inactiveTabBgColor").colorValue = ColSurface1;
        tabSO.FindProperty("activeTabTextColor").colorValue = ColCrtVoid;
        tabSO.FindProperty("inactiveTabTextColor").colorValue = ColTextSecondary;

        SetObj(tabSO, "shiftTimerCountdownText", timerVal);
        SetObj(tabSO, "currentDayText", dayText);
        SetObj(tabSO, "rentProgressText", rentText);
        SetObj(tabSO, "rentProgressBarFill", rentFill);
        SetObj(tabSO, "totalCashText", cashText);
        SetObj(tabSO, "mainPanelLevelTierText", tierText);

        SetObj(tabSO, "activeJobItemText", jobItemTxt);
        SetObj(tabSO, "activeJobArrowObj", arrowTxt.gameObject);
        SetObj(tabSO, "activeJobShopPill", shopPill);
        SetObj(tabSO, "activeJobShopPillBg", shopPillBg);
        SetObj(tabSO, "activeJobShopPillDot", shopDot);
        SetObj(tabSO, "activeJobShopPillText", shopPillTxt);
        SetObj(tabSO, "activeJobDestinationText", null);

        SetObj(tabSO, "dailyTasksText", dailyTasksTxt);
        SetObj(tabSO, "currentXpText", curXpTxt);
        SetObj(tabSO, "xpProgressBarFill", xpBarFill);
        SetObj(tabSO, "currentLevelText", curLevelTxt);
        SetObj(tabSO, "tierNameText", subTierTxt);
        SetObj(tabSO, "workshopAccreditationText", accredTxt);

        SetObj(tabSO, "metricEWasteText", mEWaste);
        SetObj(tabSO, "metricCarbonText", mCarbon);
        SetObj(tabSO, "metricLifespanText", mLife);
        SetObj(tabSO, "metricPartsRatioText", mParts);
        SetObj(tabSO, "nextMilestoneTitleText", msTitleTxt);
        SetObj(tabSO, "nextMilestoneValueText", msValTxt);
        SetObj(tabSO, "nextMilestoneProgressBarFill", msBarFill);
        SetObj(tabSO, "metricsInfoText", null);
        SetObj(tabSO, "nextMilestoneText", null);

        SetObj(tabSO, "hologramTransform", holoRoot.transform);
        SetObj(tabSO, "hologramCanvasGroup", holoCG);
        tabSO.ApplyModifiedProperties();

        sub1.SetActive(true);
        sub2.SetActive(false);
        sub3.SetActive(false);
    }

    // =========================================================================
    // RIGHT WRIST — PAUSE (ESC)
    // =========================================================================
    private static void BuildRightWristPause(GameObject canvasObj, Transform searchRoot)
    {
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 3 Right Wrist Pause");

        PauseMenuController pauseCtrl = FindComponentInScope<PauseMenuController>(canvasObj, searchRoot);
        if (pauseCtrl == null) pauseCtrl = Undo.AddComponent<PauseMenuController>(canvasObj);

        ArchiveLegacyChildren(canvasObj.transform, "HoloRoot_Right", "_LegacyRightWrist_Backup");

        // Build at crisp 540x460 virtual resolution, scaled to fit Pause Menu Canvas exactly
        GameObject holoRoot = CreateScaledHoloRoot("HoloRoot_Right", canvasObj, 540f, 460f, out CanvasGroup holoCG);

        // ---- 1. Panel_PauseMain ----
        GameObject panelMain = CreatePauseSubPanel("Panel_PauseMain", holoRoot.transform);
        CreateHeader(panelMain.transform, "PAUSED", 22);

        GameObject stackWrap = CreateUIObject("StackCenter", panelMain.transform);
        VerticalLayoutGroup swVLG = stackWrap.AddComponent<VerticalLayoutGroup>();
        swVLG.spacing = 9f;
        swVLG.padding = new RectOffset(80, 80, 0, 0);
        swVLG.childAlignment = TextAnchor.MiddleCenter;
        swVLG.childControlWidth = true;
        swVLG.childControlHeight = true;
        swVLG.childForceExpandWidth = true;
        swVLG.childForceExpandHeight = false;
        AddLE(stackWrap, flexH: 1f);

        Button btnResume   = CreateMenuButton(stackWrap.transform, "Btn_Resume",    "> Resume",    sprBtnPrimary,   ColCrtVoid);
        Button btnSaveSlot = CreateMenuButton(stackWrap.transform, "Btn_SaveSlot",  "> Save Slot", sprBtnSecondary, ColTextPrimary);
        Button btnSettings = CreateMenuButton(stackWrap.transform, "Btn_Settings",  "> Settings",  sprBtnSecondary, ColTextPrimary);
        Button btnMainMenu = CreateMenuButton(stackWrap.transform, "Btn_MainMenu",  "> Main Menu", sprBtnSecondary, ColTextPrimary);
        Button btnExit     = CreateMenuButton(stackWrap.transform, "Btn_ExitGame",  "> Exit Game", sprBtnDanger,    ColTextPrimary);

        GameObject mainFooter = CreateFooter(panelMain.transform);
        CreateTMP(mainFooter.transform, "EscHint", "<color=#5CFF8A><b>[ESC]</b></color> Resume", 13, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);

        // ---- 2. Panel_SaveSlots ----
        GameObject panelSaves = CreatePauseSubPanel("Panel_SaveSlots", holoRoot.transform);
        CreateHeader(panelSaves.transform, "SAVE SLOT", 22);

        GameObject slotsList = CreateUIObject("SlotsList", panelSaves.transform);
        VerticalLayoutGroup slVLG = slotsList.AddComponent<VerticalLayoutGroup>();
        slVLG.spacing = 10f;
        slVLG.childAlignment = TextAnchor.MiddleCenter;
        slVLG.childControlWidth = true;
        slVLG.childControlHeight = true;
        slVLG.childForceExpandWidth = true;
        slVLG.childForceExpandHeight = false;
        AddLE(slotsList, flexH: 1f);

        SaveSlotUIItem[] builtSlots = new SaveSlotUIItem[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject row = CreateUIObject($"SlotRow_{i + 1}", slotsList.transform);
            HorizontalLayoutGroup rHLG = row.AddComponent<HorizontalLayoutGroup>();
            rHLG.spacing = 8f;
            rHLG.childControlWidth = true;
            rHLG.childControlHeight = true;
            rHLG.childForceExpandWidth = false;
            rHLG.childForceExpandHeight = true;
            AddLE(row, minH: 58f, prefH: 60f);

            GameObject sBtnObj = CreateUIObject("Btn_Slot", row.transform);
            ApplySliced(sBtnObj.AddComponent<Image>(), sprCardSubtle, ColSurface1);
            Button sBtn = sBtnObj.AddComponent<Button>();
            ConfigureHover(sBtn);
            HorizontalLayoutGroup sHLG = sBtnObj.AddComponent<HorizontalLayoutGroup>();
            sHLG.padding = new RectOffset(14, 14, 8, 8);
            sHLG.childAlignment = TextAnchor.MiddleLeft;
            sHLG.childControlWidth = true;
            sHLG.childControlHeight = true;
            sHLG.childForceExpandWidth = false;
            AddLE(sBtnObj, flexW: 1f);

            GameObject meta = CreateUIObject("Meta", sBtnObj.transform);
            VerticalLayoutGroup mVLG = meta.AddComponent<VerticalLayoutGroup>();
            mVLG.spacing = 3f;
            mVLG.childControlWidth = true;
            mVLG.childControlHeight = true;
            AddLE(meta, flexW: 1f);

            TMP_Text sTitle = CreateTMP(meta.transform, "SlotTitle", $"Slot {i + 1} — Empty", 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            TMP_Text sDay   = CreateTMP(meta.transform, "SlotDay", "Click to save here", 12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            TMP_Text sCash  = CreateTMP(sBtnObj.transform, "SlotCash", "", 12, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Right);

            GameObject dBtnObj = CreateUIObject("Btn_Delete", row.transform);
            ApplySliced(dBtnObj.AddComponent<Image>(), sprBtnDanger, Color.white);
            Button dBtn = dBtnObj.AddComponent<Button>();
            dBtnObj.AddComponent<CanvasGroup>();
            AddLE(dBtnObj, minW: 50f, prefW: 50f);
            TMP_Text dLbl = CreateTMP(dBtnObj.transform, "Label", "×", 19, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            StretchFull(dLbl.rectTransform);

            builtSlots[i] = new SaveSlotUIItem
            {
                mainButton = sBtn,
                slotTitleText = sTitle,
                slotDayText = sDay,
                slotCashText = sCash,
                deleteButton = dBtn
            };
        }

        GameObject saveFooter = CreateFooter(panelSaves.transform);
        Button saveReturnBtn = CreateFittedButton(saveFooter.transform, "Btn_Return", "[ESC] Return", sprBtnSecondary, ColTextSecondary, 14, 8);

        // ---- 3. Panel_Settings (AudioSettingsUI) ----
        GameObject panelSettings = CreatePauseSubPanel("Panel_Settings", holoRoot.transform);
        AudioSettingsUI audioUI = panelSettings.AddComponent<AudioSettingsUI>();
        CreateHeader(panelSettings.transform, "SETTINGS", 22);

        GameObject setBody = CreateUIObject("SettingsBody", panelSettings.transform);
        VerticalLayoutGroup sbVLG = setBody.AddComponent<VerticalLayoutGroup>();
        sbVLG.spacing = 14f;
        sbVLG.childAlignment = TextAnchor.MiddleCenter;
        sbVLG.childControlWidth = true;
        sbVLG.childControlHeight = true;
        sbVLG.childForceExpandWidth = true;
        sbVLG.childForceExpandHeight = false;
        AddLE(setBody, flexH: 1f);

        Slider sMaster = CreateSliderRow(setBody.transform, "Master", out TMP_Text valMaster);
        Slider sMusic  = CreateSliderRow(setBody.transform, "Music",  out TMP_Text valMusic);
        Slider sSfx    = CreateSliderRow(setBody.transform, "SFX",    out TMP_Text valSfx);

        GameObject fmodRow = CreateUIObject("ToggleRow_FMOD", setBody.transform);
        ApplySliced(fmodRow.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        HorizontalLayoutGroup fHLG = fmodRow.AddComponent<HorizontalLayoutGroup>();
        fHLG.padding = new RectOffset(14, 14, 9, 9);
        fHLG.childAlignment = TextAnchor.MiddleLeft;
        fHLG.childControlWidth = true;
        fHLG.childControlHeight = true;
        fHLG.childForceExpandWidth = false;

        TMP_Text fmodLbl = CreateTMP(fmodRow.transform, "Label", "Use FMOD Audio", 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(fmodLbl.gameObject, flexW: 1f);

        GameObject swObj = CreateUIObject("Btn_FmodSwitch", fmodRow.transform);
        Image swImg = swObj.AddComponent<Image>();
        ApplySliced(swImg, sprCardSubtle, ColPhosphor);
        Button swBtn = swObj.AddComponent<Button>();
        AddLE(swObj, minW: 60f, prefW: 60f, minH: 28f, prefH: 28f);
        TMP_Text swLbl = CreateTMP(swObj.transform, "SwitchLabel", "ON", 13, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
        StretchFull(swLbl.rectTransform);

        GameObject setFooter = CreateFooter(panelSettings.transform);
        Button setReturnBtn = CreateFittedButton(setFooter.transform, "Btn_Return", "[ESC] Return", sprBtnSecondary, ColTextSecondary, 12, 8);
        GameObject setSpacer = CreateUIObject("Spacer", setFooter.transform);
        AddLE(setSpacer, flexW: 1f);
        Button resetBtn = CreateFittedButton(setFooter.transform, "Btn_ResetDefaults", "Reset to Defaults", sprBtnDanger, ColTextPrimary, 14, 8);

        SerializedObject audioSO = new SerializedObject(audioUI);
        SetObj(audioSO, "masterSlider", sMaster);
        SetObj(audioSO, "musicSlider", sMusic);
        SetObj(audioSO, "sfxSlider", sSfx);
        SetObj(audioSO, "masterValueText", valMaster);
        SetObj(audioSO, "musicValueText", valMusic);
        SetObj(audioSO, "sfxValueText", valSfx);
        SetObj(audioSO, "resetDefaultsButton", resetBtn);
        SetObj(audioSO, "backendToggleButton", swBtn);
        SetObj(audioSO, "backendSwitchLabel", swLbl);
        SetObj(audioSO, "backendSwitchBackground", swImg);
        audioSO.ApplyModifiedProperties();

        // ---- 4. Panel_Confirmation ----
        GameObject panelConfirm = CreatePauseSubPanel("Panel_Confirmation", holoRoot.transform);
        CreateHeader(panelConfirm.transform, "CONFIRM", 20);
        GameObject cBody = CreateUIObject("ConfirmBody", panelConfirm.transform);
        VerticalLayoutGroup cbVLG = cBody.AddComponent<VerticalLayoutGroup>();
        cbVLG.childAlignment = TextAnchor.MiddleCenter;
        cbVLG.childControlWidth = true;
        cbVLG.childControlHeight = true;
        AddLE(cBody, flexH: 1f);
        TMP_Text confirmPrompt = CreateTMP(cBody.transform, "PromptText", "Are you sure?", 15, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Center);
        GameObject cFooter = CreateFooter(panelConfirm.transform);
        Button noBtn = CreateFittedButton(cFooter.transform, "Btn_Cancel", "Cancel", sprBtnSecondary, ColTextPrimary, 18, 8);
        GameObject cSp = CreateUIObject("Spacer", cFooter.transform);
        AddLE(cSp, flexW: 1f);
        Button yesBtn = CreateFittedButton(cFooter.transform, "Btn_Confirm", "Confirm", sprBtnDanger, ColTextPrimary, 18, 8);

        AddScanlines(holoRoot.transform);

        // ---- WIRE PauseMenuController (Preserving PlayerHand, handTransform, hand poses & audio bridge!) ----
        SerializedObject pauseSO = new SerializedObject(pauseCtrl);
        pauseSO.Update();
        SetObj(pauseSO, "pauseMenuPanel", panelMain);
        SetObj(pauseSO, "saveSlotPanel", panelSaves);
        SetObj(pauseSO, "settingsPanel", panelSettings);
        SetObj(pauseSO, "confirmationPanel", panelConfirm);
        SetObj(pauseSO, "confirmationPromptText", confirmPrompt);
        SetObj(pauseSO, "confirmYesButton", yesBtn);
        SetObj(pauseSO, "confirmNoButton", noBtn);

        SetObj(pauseSO, "resumeButton", btnResume);
        SetObj(pauseSO, "saveSlotButton", btnSaveSlot);
        SetObj(pauseSO, "settingsButton", btnSettings);
        SetObj(pauseSO, "mainMenuButton", btnMainMenu);
        SetObj(pauseSO, "exitButton", btnExit);

        SerializedProperty slotsProp = pauseSO.FindProperty("saveSlots");
        if (slotsProp != null)
        {
            slotsProp.arraySize = builtSlots.Length;
            for (int i = 0; i < builtSlots.Length; i++)
            {
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("mainButton").objectReferenceValue = builtSlots[i].mainButton;
                elem.FindPropertyRelative("slotTitleText").objectReferenceValue = builtSlots[i].slotTitleText;
                elem.FindPropertyRelative("slotDayText").objectReferenceValue = builtSlots[i].slotDayText;
                elem.FindPropertyRelative("slotCashText").objectReferenceValue = builtSlots[i].slotCashText;
                elem.FindPropertyRelative("infoText").objectReferenceValue = null;
                elem.FindPropertyRelative("deleteButton").objectReferenceValue = builtSlots[i].deleteButton;
            }
        }
        SetObj(pauseSO, "saveSlotReturnButton", saveReturnBtn);
        SetObj(pauseSO, "settingsReturnButton", setReturnBtn);
        SetObj(pauseSO, "audioSettingsUI", audioUI);
        SetObj(pauseSO, "useFmodAudioToggle", null);
        SetObj(pauseSO, "hologramTransform", holoRoot.transform);
        SetObj(pauseSO, "hologramCanvasGroup", holoCG);
        pauseSO.ApplyModifiedProperties();

        panelMain.SetActive(true);
        panelSaves.SetActive(false);
        panelSettings.SetActive(false);
        panelConfirm.SetActive(false);
    }

    // ==================== HELPERS ====================
    private static GameObject CreateScaledHoloRoot(string name, GameObject canvasObj, float virtualW, float virtualH, out CanvasGroup cg)
    {
        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        float canvasW = canvasRect != null && canvasRect.rect.width > 0.01f ? canvasRect.rect.width : virtualW;
        float canvasH = canvasRect != null && canvasRect.rect.height > 0.01f ? canvasRect.rect.height : virtualH;
        float fitScale = Mathf.Min(canvasW / virtualW, canvasH / virtualH);

        GameObject root = CreateUIObject(name, canvasObj.transform);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(virtualW, virtualH);
        rt.localScale = new Vector3(fitScale, fitScale, 1f);

        Image img = root.AddComponent<Image>();
        ApplySliced(img, sprHoloGlass, ColHoloTint);
        cg = root.AddComponent<CanvasGroup>();
        root.AddComponent<RectMask2D>();
        return root;
    }

    private static GameObject CreatePauseSubPanel(string name, Transform parent)
    {
        GameObject panel = CreateUIObject(name, parent);
        StretchFull(panel.GetComponent<RectTransform>());
        VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 20, 20);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return panel;
    }

    private static TMP_Text CreateMetricCard(Transform parent, string title, string defaultVal)
    {
        GameObject card = CreateUIObject($"Metric_{title}", parent);
        ApplySliced(card.AddComponent<Image>(), sprCardSubtle, Color.white);
        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 8, 8);
        vlg.spacing = 4f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        CreateTMP(card.transform, "K", title, 11, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
        return CreateTMP(card.transform, "V", defaultVal, 15, FontStyles.Bold, ColCyan, TextAlignmentOptions.Left);
    }

    private static Image CreateProgressBar(Transform parent, string name, float fixedWidth, float height, Color fillColor)
    {
        GameObject track = CreateUIObject($"{name}Track", parent);
        ApplySliced(track.AddComponent<Image>(), sprCardSubtle, ColSurface2);
        if (fixedWidth > 0f) AddLE(track, minW: fixedWidth, prefW: fixedWidth, minH: height, prefH: height);
        else AddLE(track, minH: height, prefH: height);

        GameObject fill = CreateUIObject($"{name}Fill", track.transform);
        StretchFull(fill.GetComponent<RectTransform>(), 2f);
        Image img = fill.AddComponent<Image>();
        img.sprite = sprWhite;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 0.35f;
        img.color = fillColor;
        img.raycastTarget = false;
        return img;
    }

    private static Button CreateWristTabButton(Transform parent, string name, string label, bool isActive)
    {
        GameObject obj = CreateUIObject(name, parent);
        Image img = obj.AddComponent<Image>();
        // Solid white sprite so active tab renders as bright solid #5CFF8A fill with dark #06120A text (matching blueprint)
        img.sprite = sprWhite;
        img.type = Image.Type.Simple;
        img.color = isActive ? ColPhosphor : ColSurface1;
        Button btn = obj.AddComponent<Button>();
        TMP_Text txt = CreateTMP(obj.transform, "Label", label, 14, isActive ? FontStyles.Bold : FontStyles.Normal,
            isActive ? ColCrtVoid : ColTextSecondary, TextAlignmentOptions.Center);
        StretchFull(txt.rectTransform);
        return btn;
    }

    private static Button CreateMenuButton(Transform parent, string name, string label, Sprite bgSprite, Color textCol)
    {
        GameObject obj = CreateUIObject(name, parent);
        ApplySliced(obj.AddComponent<Image>(), bgSprite, Color.white);
        Button btn = obj.AddComponent<Button>();
        ConfigureHover(btn);
        HorizontalLayoutGroup hlg = obj.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(14, 14, 9, 9);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        AddLE(obj, minH: 40f, prefH: 42f);
        TMP_Text txt = CreateTMP(obj.transform, "Label", label, 16, FontStyles.Bold, textCol, TextAlignmentOptions.Left);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        return btn;
    }

    private static Button CreateFittedButton(Transform parent, string name, string label, Sprite bgSprite, Color textCol, int padH, int padV)
    {
        GameObject obj = CreateUIObject(name, parent);
        ApplySliced(obj.AddComponent<Image>(), bgSprite, Color.white);
        Button btn = obj.AddComponent<Button>();
        ConfigureHover(btn);
        HorizontalLayoutGroup hlg = obj.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(padH, padH, padV, padV);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        ContentSizeFitter csf = obj.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        TMP_Text txt = CreateTMP(obj.transform, "Label", label, 13, FontStyles.Bold, textCol, TextAlignmentOptions.Center);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        return btn;
    }

    private static Slider CreateSliderRow(Transform parent, string label, out TMP_Text pctText)
    {
        GameObject row = CreateUIObject($"SliderRow_{label}", parent);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        AddLE(row, minH: 28f);

        TMP_Text lbl = CreateTMP(row.transform, "Label", label, 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(lbl.gameObject, minW: 76f, prefW: 76f);

        GameObject sliderObj = CreateUIObject($"{label}Slider", row.transform);
        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = label == "Music" ? 0.8f : 1f;
        AddLE(sliderObj, flexW: 1f, minH: 20f, prefH: 20f);

        GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
        RectTransform bgR = bgObj.GetComponent<RectTransform>();
        bgR.anchorMin = new Vector2(0f, 0.28f); bgR.anchorMax = new Vector2(1f, 0.72f);
        bgR.offsetMin = Vector2.zero; bgR.offsetMax = Vector2.zero;
        ApplySliced(bgObj.AddComponent<Image>(), sprCardSubtle, ColSurface2);

        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        RectTransform faR = fillArea.GetComponent<RectTransform>();
        faR.anchorMin = new Vector2(0f, 0.28f); faR.anchorMax = new Vector2(1f, 0.72f);
        faR.offsetMin = new Vector2(4f, 0f); faR.offsetMax = new Vector2(-4f, 0f);
        GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fillObj.GetComponent<RectTransform>());
        fillObj.AddComponent<Image>().color = ColPhosphor;

        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        StretchFull(handleArea.GetComponent<RectTransform>(), 6f);
        GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
        RectTransform hR = handleObj.GetComponent<RectTransform>();
        hR.sizeDelta = new Vector2(12f, 18f);
        Image hImg = handleObj.AddComponent<Image>();
        hImg.color = ColTextPrimary;

        slider.fillRect = fillObj.GetComponent<RectTransform>();
        slider.handleRect = hR;
        slider.targetGraphic = hImg;

        pctText = CreateTMP(row.transform, "Value", "100%", 14, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Right);
        AddLE(pctText.gameObject, minW: 50f, prefW: 50f);
        return slider;
    }

    private static void CreateHeader(Transform parent, string title, float size)
    {
        CreateTMP(parent, "HeaderTitle", title, size, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        CreateDivider(parent);
    }

    private static GameObject CreateFooter(Transform parent)
    {
        CreateDivider(parent);
        GameObject footer = CreateUIObject("Footer", parent);
        HorizontalLayoutGroup hlg = footer.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        AddLE(footer, minH: 34f);
        return footer;
    }

    private static void CreateDivider(Transform parent)
    {
        GameObject div = CreateUIObject("Divider", parent);
        Image dImg = div.AddComponent<Image>();
        dImg.color = ColBorderSubtle;
        dImg.raycastTarget = false;
        AddLE(div, minH: 1f, prefH: 1f);
    }

    private static void AddScanlines(Transform parent)
    {
        if (sprScanlines == null) return;
        GameObject scan = CreateUIObject("ScanlineOverlay", parent);
        StretchFull(scan.GetComponent<RectTransform>(), 4f);
        Image img = scan.AddComponent<Image>();
        img.sprite = sprScanlines;
        img.type = Image.Type.Tiled;
        img.color = new Color(1f, 1f, 1f, 0.05f);
        img.raycastTarget = false;
        LayoutElement le = scan.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
    }

    private static void ArchiveLegacyChildren(Transform canvasT, string newRootName, string backupName)
    {
        Transform prev = canvasT.Find(newRootName);
        if (prev != null) Undo.DestroyObjectImmediate(prev.gameObject);

        Transform backup = canvasT.Find(backupName);
        if (backup == null && canvasT.childCount > 0)
        {
            GameObject bObj = new GameObject(backupName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(bObj, "Create Legacy Wrist Backup");
            bObj.transform.SetParent(canvasT, false);
            backup = bObj.transform;
            bObj.SetActive(false);
        }

        if (backup != null)
        {
            for (int i = canvasT.childCount - 1; i >= 0; i--)
            {
                Transform c = canvasT.GetChild(i);
                if (c == backup) continue;
                Undo.SetTransformParent(c, backup, "Archive Legacy Wrist UI");
            }
            backup.gameObject.SetActive(false);
        }
    }

    private static Sprite FindExistingPortraitSprite(Transform canvasT)
    {
        foreach (Image img in canvasT.GetComponentsInChildren<Image>(true))
        {
            if (img.sprite == null) continue;
            string n = img.gameObject.name.ToLowerInvariant();
            if (n.Contains("portrait") || n.Contains("avatar") || n.Contains("player"))
            {
                return img.sprite;
            }
        }
        return null;
    }

    private static GameObject FindByName(Transform root, string targetName)
    {
        if (root != null)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t.gameObject;
            }
        }
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.gameObject.name == targetName) return c.gameObject;
        }
        return null;
    }

    private static T FindComponentInScope<T>(GameObject canvasObj, Transform searchRoot) where T : Component
    {
        T comp = canvasObj.GetComponent<T>();
        if (comp != null) return comp;
        comp = canvasObj.GetComponentInParent<T>(true);
        if (comp != null) return comp;
        if (searchRoot != null)
        {
            comp = searchRoot.GetComponentInChildren<T>(true);
            if (comp != null) return comp;
        }
        return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
    }

    private static void ConfigureHover(Button btn)
    {
        if (sprBtnHover == null) return;
        btn.transition = Selectable.Transition.SpriteSwap;
        SpriteState ss = btn.spriteState;
        ss.highlightedSprite = sprBtnHover;
        btn.spriteState = ss;
    }

    private static TMP_Text CreateTMP(Transform parent, string name, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        GameObject obj = CreateUIObject(name, parent);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (monoFont != null) tmp.font = monoFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void AddLE(GameObject go, float minW = -1, float prefW = -1, float flexW = -1,
        float minH = -1, float prefH = -1, float flexH = -1)
    {
        LayoutElement le = go.AddComponent<LayoutElement>();
        if (minW >= 0) le.minWidth = minW; if (prefW >= 0) le.preferredWidth = prefW; if (flexW >= 0) le.flexibleWidth = flexW;
        if (minH >= 0) le.minHeight = minH; if (prefH >= 0) le.preferredHeight = prefH; if (flexH >= 0) le.flexibleHeight = flexH;
    }

    private static void ApplySliced(Image img, Sprite sprite, Color color)
    {
        img.sprite = sprite;
        img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
    }

    private static void SetObj(SerializedObject so, string propName, Object val)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.objectReferenceValue = val;
    }

    private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }

    private static void LoadAssets()
    {
        sprHoloGlass    = FindSprite("ui_holo_glass");
        sprCardSubtle   = FindSprite("ui_card_subtle");
        sprBtnPrimary   = FindSprite("ui_btn_primary");
        sprBtnSecondary = FindSprite("ui_btn_secondary");
        sprBtnHover     = FindSprite("ui_btn_hover");
        sprBtnDanger    = FindSprite("ui_btn_danger");
        sprScanlines    = FindSprite("ui_scanlines_tile");
        sprWhite        = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sprKnob         = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        string[] fonts = AssetDatabase.FindAssets("SpaceMono-Regular SDF t:TMP_FontAsset");
        monoFont = fonts.Length > 0
            ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(fonts[0]))
            : TMP_Settings.defaultFontAsset;
    }

    private static Sprite FindSprite(string spriteName)
    {
        string[] guids = AssetDatabase.FindAssets($"{spriteName} t:Sprite");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (System.IO.Path.GetFileNameWithoutExtension(path).Equals(spriteName, System.StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }
}
#endif
