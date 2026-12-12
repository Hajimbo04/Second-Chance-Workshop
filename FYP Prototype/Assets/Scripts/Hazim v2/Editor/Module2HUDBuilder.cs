#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// One-click Unity Editor builder for Module 2 (Guidance HUD, Dynamic Repair Checklists,
/// Workbench View HUD, and Salvage Locker World-Space Terminal).
/// Run via: Tools -> Second Chance UI -> Build Module 2 (Guidance HUD & Checklists)
/// Auto-detects Level 1 vs Level 2 components in the open scene and builds every relevant HUD cleanly.
/// </summary>
public static class Module2HUDBuilder
{
    private static readonly Color ColCrtVoid       = Hex("#06120A");
    private static readonly Color ColHoloTint      = new Color(1f, 1f, 1f, 0.94f);
    private static readonly Color ColSurface1      = Hex("#0B1F12");
    private static readonly Color ColSurface2      = Hex("#102C1A");
    private static readonly Color ColPhosphor      = Hex("#5CFF8A");
    private static readonly Color ColAmber         = Hex("#FFB84D");
    private static readonly Color ColCrimson       = Hex("#FF4D5A");
    private static readonly Color ColTextPrimary   = Hex("#E8FFF0");
    private static readonly Color ColTextSecondary = Hex("#A8D4B5");
    private static readonly Color ColTextMuted     = Hex("#679175");
    private static readonly Color ColBorderSubtle  = new Color(0.3608f, 1f, 0.5412f, 0.24f);
    private static readonly Color ColBannerBg      = new Color(0.3608f, 1f, 0.5412f, 0.16f);

    private static TMP_FontAsset monoFont;
    private static Sprite sprHoloGlass, sprFrameRed, sprCardSubtle, sprKeycap, sprWhite, sprKnob;

    [MenuItem("Tools/Second Chance UI/Build Module 2 (Guidance HUD & Checklists)")]
    public static void BuildAllModule2ForOpenScene()
    {
        LoadAssets();

        var scene = EditorSceneManager.GetActiveScene();
        int builtParts = 0;
        string summary = "";

        // 1. Always-On Gameplay HUD (Objective Pill + Shift Strip + Aim Tooltip Pill)
        BuildGameplayHUD();
        builtParts++;
        summary += "\n• HUD_Canvas (Objective Pill, Shift Strip, Crosshair, Aim Tooltip Pill)";

        // 2. Dynamic Repair Checklist HUD (Electric Box & PC Assembly Close-Up Views)
        bool hasAssembly = Object.FindFirstObjectByType<ElectricBoxAssemblyController>(FindObjectsInactive.Include) != null
                        || Object.FindFirstObjectByType<ElectricBoxCloseupView>(FindObjectsInactive.Include) != null;
        if (hasAssembly)
        {
            BuildRepairChecklistHUD();
            builtParts++;
            summary += "\n• RepairHUD_Canvas (Dynamic Scrollable Electric Box / PC Checklist + ChecklistRow prefab)";
        }

        // 3. Workbench View HUD (Level 2)
        bool hasWorkbench = Object.FindFirstObjectByType<WorkbenchToolController>(FindObjectsInactive.Include) != null
                         || Object.FindFirstObjectByType<JobManager>(FindObjectsInactive.Include) != null;
        if (hasWorkbench)
        {
            BuildWorkbenchHUD();
            builtParts++;
            summary += "\n• WorkbenchHUD_Canvas (Live 5-Step Appliance Checklist, Deliver To Pill, Dynamic Control Strip)";
        }

        // 4. Salvage Locker World-Space Terminal(s)
        int lockersBuilt = BuildSalvageLockerTerminals();
        if (lockersBuilt > 0)
        {
            builtParts += lockersBuilt;
            summary += $"\n• Locker_WorldCanvas on {lockersBuilt} SalvageSpawnerButton(s) (Powered / No Power states)";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[Module2HUDBuilder] Built {builtParts} Module 2 HUD component(s) in '{scene.name}':{summary}");
    }

    // =========================================================================
    // 1. ALWAYS-ON GAMEPLAY HUD (HUD_Canvas)
    // =========================================================================
    private static void BuildGameplayHUD()
    {
        GameObject canvasObj = FindOrCreateOverlayCanvas("HUD_Canvas", 10);
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 2 Gameplay HUD");

        Transform oldRoot = canvasObj.transform.Find("HUDRoot");
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);

        GameplayGuidanceHUD guidance = canvasObj.GetComponent<GameplayGuidanceHUD>();
        if (guidance == null) guidance = Undo.AddComponent<GameplayGuidanceHUD>(canvasObj);

        // Always place ShiftTimerHUD directly on HUD_Canvas so it is guaranteed active (never hijacked from an inactive Watch/Legacy panel)
        ShiftTimerHUD shiftHUD = canvasObj.GetComponent<ShiftTimerHUD>();
        if (shiftHUD == null) shiftHUD = Undo.AddComponent<ShiftTimerHUD>(canvasObj);

        GameObject hudRoot = CreateUIObject("HUDRoot", canvasObj.transform);
        StretchFull(hudRoot.GetComponent<RectTransform>());

        // Crosshair (Center, 6x6)
        GameObject crosshair = CreateUIObject("Crosshair", hudRoot.transform);
        RectTransform chRect = crosshair.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0.5f, 0.5f);
        chRect.anchorMax = new Vector2(0.5f, 0.5f);
        chRect.sizeDelta = new Vector2(6f, 6f);
        Image chImg = crosshair.AddComponent<Image>();
        chImg.sprite = sprKnob;
        chImg.color = new Color(0.91f, 1f, 0.94f, 0.85f);
        chImg.raycastTarget = false;

        // ---- TOP-LEFT OBJECTIVE PILL ----
        GameObject objPill = CreateUIObject("ObjectivePill", hudRoot.transform);
        RectTransform opRect = objPill.GetComponent<RectTransform>();
        opRect.anchorMin = new Vector2(0f, 1f);
        opRect.anchorMax = new Vector2(0f, 1f);
        opRect.pivot = new Vector2(0f, 1f);
        opRect.anchoredPosition = new Vector2(24f, -24f);
        ApplySliced(objPill.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        objPill.GetComponent<Image>().raycastTarget = false;

        VerticalLayoutGroup opVLG = objPill.AddComponent<VerticalLayoutGroup>();
        opVLG.padding = new RectOffset(16, 16, 12, 12);
        opVLG.spacing = 6f;
        opVLG.childControlWidth = true;
        opVLG.childControlHeight = true;
        opVLG.childForceExpandWidth = true;
        opVLG.childForceExpandHeight = false;
        ContentSizeFitter opCSF = objPill.AddComponent<ContentSizeFitter>();
        opCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        opCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Phosphor left accent bar (ignores layout)
        GameObject accent = CreateUIObject("LeftAccent", objPill.transform);
        RectTransform acRect = accent.GetComponent<RectTransform>();
        acRect.anchorMin = new Vector2(0f, 0f);
        acRect.anchorMax = new Vector2(0f, 1f);
        acRect.pivot = new Vector2(0f, 0.5f);
        acRect.sizeDelta = new Vector2(4f, 0f);
        Image acImg = accent.AddComponent<Image>();
        acImg.color = ColPhosphor;
        acImg.raycastTarget = false;
        accent.AddComponent<LayoutElement>().ignoreLayout = true;

        CreateTMP(objPill.transform, "ObjLabel", "OBJECTIVE", 11, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Left);

        GameObject objMainRow = CreateUIObject("ObjMainRow", objPill.transform);
        HorizontalLayoutGroup omHLG = objMainRow.AddComponent<HorizontalLayoutGroup>();
        omHLG.spacing = 16f;
        omHLG.childAlignment = TextAnchor.MiddleLeft;
        omHLG.childControlWidth = true;
        omHLG.childControlHeight = true;
        omHLG.childForceExpandWidth = false;
        AddLE(objMainRow, minW: 240f);

        TMP_Text objTitle = CreateTMP(objMainRow.transform, "ObjTitle", "▸ Repair Electric Box", 16, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        objTitle.textWrappingMode = TextWrappingModes.NoWrap;
        AddLE(objTitle.gameObject, flexW: 1f);

        TMP_Text objCount = CreateTMP(objMainRow.transform, "ObjCount", "0 / 6", 15, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Right);
        objCount.textWrappingMode = TextWrappingModes.NoWrap;

        CreateDivider(objPill.transform);

        TMP_Text objHint = CreateTMP(objPill.transform, "HintRow",
            "<color=#5CFF8A><b>[TAB]</b></color> Watch    <color=#5CFF8A><b>[H]</b></color> Help",
            12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
        objHint.textWrappingMode = TextWrappingModes.NoWrap;

        // ---- TOP-RIGHT SHIFT STRIP ----
        GameObject shiftStrip = CreateUIObject("ShiftStrip", hudRoot.transform);
        RectTransform ssRect = shiftStrip.GetComponent<RectTransform>();
        ssRect.anchorMin = new Vector2(1f, 1f);
        ssRect.anchorMax = new Vector2(1f, 1f);
        ssRect.pivot = new Vector2(1f, 1f);
        ssRect.anchoredPosition = new Vector2(-24f, -24f);
        ApplySliced(shiftStrip.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        shiftStrip.GetComponent<Image>().raycastTarget = false;

        HorizontalLayoutGroup ssHLG = shiftStrip.AddComponent<HorizontalLayoutGroup>();
        ssHLG.padding = new RectOffset(16, 16, 11, 11);
        ssHLG.spacing = 16f;
        ssHLG.childAlignment = TextAnchor.MiddleLeft;
        ssHLG.childControlWidth = true;
        ssHLG.childControlHeight = true;
        ssHLG.childForceExpandWidth = false;
        ContentSizeFitter ssCSF = shiftStrip.AddComponent<ContentSizeFitter>();
        ssCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        ssCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text dayText   = CreateShiftBlock(shiftStrip.transform, "DayCol", "DAY", "Day 1", ColTextPrimary, false, out _);
        CreateVertDivider(shiftStrip.transform, 32f);
        TMP_Text timerText = CreateShiftBlock(shiftStrip.transform, "TimeCol", "TIME", "03:00", ColPhosphor, false, out _);
        CreateVertDivider(shiftStrip.transform, 32f);
        TMP_Text rentText  = CreateShiftBlock(shiftStrip.transform, "RentCol", "RENT QUOTA", "$0 / $50", ColAmber, true, out Image rentFill);

        // ---- BOTTOM-CENTER CONTEXTUAL AIM TOOLTIP PILL ----
        GameObject aimPill = CreateUIObject("AimTooltipPill", hudRoot.transform);
        RectTransform apRect = aimPill.GetComponent<RectTransform>();
        apRect.anchorMin = new Vector2(0.5f, 0f);
        apRect.anchorMax = new Vector2(0.5f, 0f);
        apRect.pivot = new Vector2(0.5f, 0f);
        apRect.anchoredPosition = new Vector2(0f, 34f);
        ApplySliced(aimPill.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        aimPill.GetComponent<Image>().raycastTarget = false;

        HorizontalLayoutGroup apHLG = aimPill.AddComponent<HorizontalLayoutGroup>();
        apHLG.padding = new RectOffset(18, 18, 10, 10);
        apHLG.spacing = 14f;
        apHLG.childAlignment = TextAnchor.MiddleLeft;
        apHLG.childControlWidth = true;
        apHLG.childControlHeight = true;
        apHLG.childForceExpandWidth = false;
        ContentSizeFitter apCSF = aimPill.AddComponent<ContentSizeFitter>();
        apCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        apCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject aimInfo = CreateUIObject("AimInfoCol", aimPill.transform);
        VerticalLayoutGroup aiVLG = aimInfo.AddComponent<VerticalLayoutGroup>();
        aiVLG.spacing = 2f;
        aiVLG.childControlWidth = true;
        aiVLG.childControlHeight = true;

        TMP_Text aimName = CreateTMP(aimInfo.transform, "AimNameText", "Object Name", 15, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        aimName.textWrappingMode = TextWrappingModes.NoWrap;
        TMP_Text aimRole = CreateTMP(aimInfo.transform, "AimRoleText", "Hint", 12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        aimRole.textWrappingMode = TextWrappingModes.NoWrap;

        CreateVertDivider(aimPill.transform, 22f);

        GameObject actionPair = CreateUIObject("ActionPair", aimPill.transform);
        HorizontalLayoutGroup actHLG = actionPair.AddComponent<HorizontalLayoutGroup>();
        actHLG.spacing = 8f;
        actHLG.childAlignment = TextAnchor.MiddleLeft;
        actHLG.childControlWidth = true;
        actHLG.childControlHeight = true;
        actHLG.childForceExpandWidth = false;

        GameObject keyBadge = CreateUIObject("KeycapBadge", actionPair.transform);
        ApplySliced(keyBadge.AddComponent<Image>(), sprKeycap, Color.white);
        keyBadge.GetComponent<Image>().raycastTarget = false;
        HorizontalLayoutGroup kbHLG = keyBadge.AddComponent<HorizontalLayoutGroup>();
        kbHLG.padding = new RectOffset(8, 8, 3, 3);
        kbHLG.childControlWidth = true;
        kbHLG.childControlHeight = true;
        keyBadge.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddLE(keyBadge, minW: 26f, minH: 24f);
        TMP_Text aimKey = CreateTMP(keyBadge.transform, "AimKeyText", "E", 13, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        aimKey.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_Text aimAction = CreateTMP(actionPair.transform, "AimActionText", "Interact", 14, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        aimAction.textWrappingMode = TextWrappingModes.NoWrap;

        aimPill.SetActive(false);

        // Hide legacy floating FPCRaycaster prompt text visually (alpha = 0) while keeping its GameObject active for reading
        FPCRaycaster fpc = Object.FindFirstObjectByType<FPCRaycaster>(FindObjectsInactive.Include);
        if (fpc != null && fpc.interactionPromptText != null)
        {
            Undo.RecordObject(fpc.interactionPromptText, "Mute legacy FPCRaycaster prompt alpha");
            fpc.interactionPromptText.alpha = 0f;
            EditorUtility.SetDirty(fpc.interactionPromptText);
        }

        // Wire GameplayGuidanceHUD
        Undo.RecordObject(guidance, "Wire GameplayGuidanceHUD");
        guidance.hudRoot = hudRoot;
        guidance.objectiveTitleText = objTitle;
        guidance.objectiveCountText = objCount;
        guidance.objectiveHintFooterText = objHint;
        guidance.aimTooltipRoot = aimPill;
        guidance.aimNameText = aimName;
        guidance.aimRoleText = aimRole;
        guidance.aimKeycapBadge = keyBadge;
        guidance.aimKeyText = aimKey;
        guidance.aimActionText = aimAction;
        guidance.fpcRaycaster = fpc;
        EditorUtility.SetDirty(guidance);

        // Wire ShiftTimerHUD
        Undo.RecordObject(shiftHUD, "Wire ShiftTimerHUD");
        shiftHUD.dayTitleText = dayText;
        shiftHUD.timerCountdownText = timerText;
        shiftHUD.rentProgressText = rentText;
        shiftHUD.rentProgressFillImage = rentFill;
        shiftHUD.compactShiftStripFormat = true;
        shiftHUD.normalColor = ColPhosphor;
        EditorUtility.SetDirty(shiftHUD);
    }

    private static TMP_Text CreateShiftBlock(Transform parent, string name, string header, string sample, Color valColor, bool addMiniBar, out Image barFill)
    {
        barFill = null;
        GameObject col = CreateUIObject(name, parent);
        VerticalLayoutGroup vlg = col.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;

        TMP_Text k = CreateTMP(col.transform, "K", header, 10, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Left);
        k.textWrappingMode = TextWrappingModes.NoWrap;
        TMP_Text v = CreateTMP(col.transform, "V", sample, 16, FontStyles.Bold, valColor, TextAlignmentOptions.Left);
        v.textWrappingMode = TextWrappingModes.NoWrap;

        if (addMiniBar)
        {
            GameObject track = CreateUIObject("MiniBarTrack", col.transform);
            ApplySliced(track.AddComponent<Image>(), sprCardSubtle, ColSurface2);
            track.GetComponent<Image>().raycastTarget = false;
            AddLE(track, minW: 96f, prefW: 96f, minH: 6f, prefH: 6f);

            GameObject fill = CreateUIObject("MiniBarFill", track.transform);
            StretchFull(fill.GetComponent<RectTransform>(), 1f);
            barFill = fill.AddComponent<Image>();
            barFill.sprite = sprWhite;
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFill.fillAmount = 0f;
            barFill.color = ColAmber;
            barFill.raycastTarget = false;
        }
        return v;
    }

    // =========================================================================
    // 2. DYNAMIC REPAIR CHECKLIST HUD (RepairHUD_Canvas — Electric Box & PC)
    // =========================================================================
    private static void BuildRepairChecklistHUD()
    {
        GameObject rowPrefab = EnsureChecklistRowPrefab();

        GameObject canvasObj = FindOrCreateOverlayCanvas("RepairHUD_Canvas", 15);
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 2 Repair Checklist HUD");

        Transform oldRoot = canvasObj.transform.Find("RepairHUDRoot");
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);

        AssemblyChecklistHUD checklistHUD = canvasObj.GetComponent<AssemblyChecklistHUD>();
        if (checklistHUD == null) checklistHUD = Undo.AddComponent<AssemblyChecklistHUD>(canvasObj);

        GameObject root = CreateUIObject("RepairHUDRoot", canvasObj.transform);
        StretchFull(root.GetComponent<RectTransform>());

        // Top-Left Dynamic Scrollable Checklist Card
        GameObject card = CreateUIObject("PartsChecklist", root.transform);
        RectTransform cRect = card.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0f, 1f);
        cRect.anchorMax = new Vector2(0f, 1f);
        cRect.pivot = new Vector2(0f, 1f);
        cRect.anchoredPosition = new Vector2(24f, -24f);
        cRect.sizeDelta = new Vector2(300f, 200f);
        ApplySliced(card.AddComponent<Image>(), sprHoloGlass, ColHoloTint);

        VerticalLayoutGroup cVLG = card.AddComponent<VerticalLayoutGroup>();
        cVLG.padding = new RectOffset(16, 16, 14, 14);
        cVLG.spacing = 10f;
        cVLG.childControlWidth = true;
        cVLG.childControlHeight = true;
        cVLG.childForceExpandWidth = true;
        cVLG.childForceExpandHeight = false;
        card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header
        GameObject head = CreateUIObject("Header", card.transform);
        HorizontalLayoutGroup hHLG = head.AddComponent<HorizontalLayoutGroup>();
        hHLG.spacing = 8f;
        hHLG.childAlignment = TextAnchor.MiddleLeft;
        hHLG.childControlWidth = true;
        hHLG.childControlHeight = true;
        hHLG.childForceExpandWidth = false;

        TMP_Text titleTxt = CreateTMP(head.transform, "ChecklistTitle", "ELECTRIC BOX", 15, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        AddLE(titleTxt.gameObject, flexW: 1f);
        TMP_Text countTxt = CreateTMP(head.transform, "ChecklistCount", "0 / 6", 14, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

        CreateDivider(card.transform);

        // ScrollRect (scales cleanly for 8-12+ unique parts!)
        GameObject scrollObj = CreateUIObject("ScrollView", card.transform);
        ScrollRect sr = scrollObj.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 25f;
        AddLE(scrollObj, minH: 90f, prefH: 320f, flexH: 0f);

        GameObject viewport = CreateUIObject("Viewport", scrollObj.transform);
        StretchFull(viewport.GetComponent<RectTransform>());
        viewport.AddComponent<RectMask2D>();
        Image vpImg = viewport.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0.001f); // catches scroll wheel events cleanly

        GameObject rowsContent = CreateUIObject("RowsContent", viewport.transform);
        RectTransform rcRect = rowsContent.GetComponent<RectTransform>();
        rcRect.anchorMin = new Vector2(0f, 1f);
        rcRect.anchorMax = new Vector2(1f, 1f);
        rcRect.pivot = new Vector2(0.5f, 1f);
        rcRect.anchoredPosition = Vector2.zero;
        rcRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup rcVLG = rowsContent.AddComponent<VerticalLayoutGroup>();
        rcVLG.spacing = 8f;
        rcVLG.childControlWidth = true;
        rcVLG.childControlHeight = true;
        rcVLG.childForceExpandWidth = true;
        rcVLG.childForceExpandHeight = false;
        rowsContent.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        sr.viewport = viewport.GetComponent<RectTransform>();
        sr.content = rcRect;

        // Completion Banner
        GameObject banner = CreateUIObject("CompleteBanner", card.transform);
        ApplySliced(banner.AddComponent<Image>(), sprCardSubtle, ColBannerBg);
        HorizontalLayoutGroup bHLG = banner.AddComponent<HorizontalLayoutGroup>();
        bHLG.padding = new RectOffset(10, 10, 8, 8);
        bHLG.childControlWidth = true;
        bHLG.childControlHeight = true;
        TMP_Text bannerTxt = CreateTMP(banner.transform, "CompleteBannerText", "All parts installed — Press [E] to exit", 13, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        banner.SetActive(false);

        // Bottom-Center Control Strip
        TMP_Text stripTxt = CreateBottomControlStrip(root.transform, "<color=#5CFF8A><b>[LMB]</b></color> Install Held Part   ·   <color=#5CFF8A><b>[E]</b></color> Exit View");

        // Wire AssemblyChecklistHUD
        Undo.RecordObject(checklistHUD, "Wire AssemblyChecklistHUD");
        checklistHUD.checklistRoot = root;
        checklistHUD.titleText = titleTxt;
        checklistHUD.countText = countTxt;
        checklistHUD.rowsContent = rowsContent.transform;
        checklistHUD.checklistRowPrefab = rowPrefab;
        checklistHUD.completeBanner = banner;
        checklistHUD.completeBannerText = bannerTxt;
        checklistHUD.bottomControlStripText = stripTxt;
        EditorUtility.SetDirty(checklistHUD);

        root.SetActive(false);
    }

    private static GameObject EnsureChecklistRowPrefab()
    {
        const string folder = "Assets/Prefabs/UI";
        const string prefabPath = folder + "/ChecklistRow.prefab";
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");

        GameObject temp = new GameObject("ChecklistRow", typeof(RectTransform));
        HorizontalLayoutGroup hlg = temp.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject box = CreateUIObject("CheckBox", temp.transform);
        ApplySliced(box.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        box.GetComponent<Image>().raycastTarget = false;
        AddLE(box, minW: 18f, prefW: 18f, minH: 18f, prefH: 18f);

        TMP_Text checkTxt = CreateTMP(box.transform, "CheckText", "✓", 12, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
        StretchFull(checkTxt.rectTransform);

        TMP_Text labelTxt = CreateTMP(temp.transform, "LabelText", "Part Name", 14, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(labelTxt.gameObject, flexW: 1f);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        return saved;
    }

    // =========================================================================
    // 3. WORKBENCH VIEW HUD (WorkbenchHUD_Canvas — Level 2)
    // =========================================================================
    private static void BuildWorkbenchHUD()
    {
        GameObject canvasObj = FindOrCreateOverlayCanvas("WorkbenchHUD_Canvas", 15);
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 2 Workbench HUD");

        Transform oldRoot = canvasObj.transform.Find("WorkbenchHUDRoot");
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);

        WorkbenchGuidanceHUD wbHUD = canvasObj.GetComponent<WorkbenchGuidanceHUD>();
        if (wbHUD == null) wbHUD = Undo.AddComponent<WorkbenchGuidanceHUD>(canvasObj);

        GameObject root = CreateUIObject("WorkbenchHUDRoot", canvasObj.transform);
        StretchFull(root.GetComponent<RectTransform>());

        // Top-Left Column (5-Step Appliance Checklist + Part Sourcing Hint Card below it)
        GameObject leftColumn = CreateUIObject("TopLeftColumn", root.transform);
        RectTransform colRect = leftColumn.GetComponent<RectTransform>();
        colRect.anchorMin = new Vector2(0f, 1f);
        colRect.anchorMax = new Vector2(0f, 1f);
        colRect.pivot = new Vector2(0f, 1f);
        colRect.anchoredPosition = new Vector2(24f, -24f);
        colRect.sizeDelta = new Vector2(300f, 400f);
        VerticalLayoutGroup colVLG = leftColumn.AddComponent<VerticalLayoutGroup>();
        colVLG.spacing = 12f;
        colVLG.childControlWidth = true;
        colVLG.childControlHeight = true;
        colVLG.childForceExpandWidth = true;
        colVLG.childForceExpandHeight = false;
        leftColumn.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Top-Left 5-Step Appliance Checklist
        GameObject card = CreateUIObject("ApplianceChecklist", leftColumn.transform);
        RectTransform cRect = card.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(300f, 200f);
        ApplySliced(card.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        card.GetComponent<Image>().raycastTarget = false;

        VerticalLayoutGroup cVLG = card.AddComponent<VerticalLayoutGroup>();
        cVLG.padding = new RectOffset(16, 16, 14, 14);
        cVLG.spacing = 8f;
        cVLG.childControlWidth = true;
        cVLG.childControlHeight = true;
        cVLG.childForceExpandWidth = true;
        cVLG.childForceExpandHeight = false;
        card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject head = CreateUIObject("Header", card.transform);
        HorizontalLayoutGroup hHLG = head.AddComponent<HorizontalLayoutGroup>();
        hHLG.spacing = 8f;
        hHLG.childAlignment = TextAnchor.MiddleLeft;
        hHLG.childControlWidth = true;
        hHLG.childControlHeight = true;
        hHLG.childForceExpandWidth = false;

        TMP_Text titleTxt = CreateTMP(head.transform, "ChecklistTitle", "APPLIANCE REPAIR", 15, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        AddLE(titleTxt.gameObject, flexW: 1f);
        TMP_Text countTxt = CreateTMP(head.transform, "ChecklistCount", "0 / 5", 14, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

        CreateDivider(card.transform);

        string[] defaultSteps = { "Remove Bolts", "Remove Back Cover", "Replace Broken Part", "Clean Dirt", "Reassemble & Tighten" };
        TMP_Text[] stepLabels = new TMP_Text[5];
        TMP_Text[] stepChecks = new TMP_Text[5];
        Image[] stepBoxes     = new Image[5];

        for (int i = 0; i < 5; i++)
        {
            GameObject row = CreateUIObject($"StepRow_{i + 1}", card.transform);
            HorizontalLayoutGroup rHLG = row.AddComponent<HorizontalLayoutGroup>();
            rHLG.spacing = 10f;
            rHLG.childAlignment = TextAnchor.MiddleLeft;
            rHLG.childControlWidth = true;
            rHLG.childControlHeight = true;
            rHLG.childForceExpandWidth = false;

            GameObject box = CreateUIObject("CheckBox", row.transform);
            Image boxImg = box.AddComponent<Image>();
            ApplySliced(boxImg, sprCardSubtle, ColSurface1);
            boxImg.raycastTarget = false;
            AddLE(box, minW: 18f, prefW: 18f, minH: 18f, prefH: 18f);

            TMP_Text chk = CreateTMP(box.transform, "CheckText", "", 12, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
            StretchFull(chk.rectTransform);

            TMP_Text lbl = CreateTMP(row.transform, "LabelText", defaultSteps[i], 14, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);
            AddLE(lbl.gameObject, flexW: 1f);

            stepBoxes[i]  = boxImg;
            stepChecks[i] = chk;
            stepLabels[i] = lbl;
        }

        // Part Sourcing Hint Card (appears below checklist once back cover is removed until good part is installed)
        GameObject hintCard = CreateUIObject("PartSourceHintCard", leftColumn.transform);
        hintCard.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 110f);
        ApplySliced(hintCard.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        hintCard.GetComponent<Image>().raycastTarget = false;

        VerticalLayoutGroup hcVLG = hintCard.AddComponent<VerticalLayoutGroup>();
        hcVLG.padding = new RectOffset(16, 16, 12, 12);
        hcVLG.spacing = 6f;
        hcVLG.childControlWidth = true;
        hcVLG.childControlHeight = true;
        hcVLG.childForceExpandWidth = true;
        hcVLG.childForceExpandHeight = false;
        hintCard.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text hintTitleTxt = CreateTMP(hintCard.transform, "HintTitle", "▸ NEED A GOOD PART?", 13, FontStyles.Bold, ColAmber, TextAlignmentOptions.Left);
        CreateDivider(hintCard.transform);
        TMP_Text hintBodyTxt = CreateTMP(
            hintCard.transform,
            "HintBody",
            "• <color=#5CFF8A><b>Buy</b></color> from Computer Shop (<color=#FFB84D>$</color>)\n" +
            "• <color=#5CFF8A><b>Salvage</b></color> from Donor Item at Locker (Free)\n" +
            "<color=#A8D4B5>Press <color=#5CFF8A><b>[TAB]</b></color> to open Parts Drawer</color>",
            12.5f,
            FontStyles.Normal,
            ColTextPrimary,
            TextAlignmentOptions.Left
        );
        hintBodyTxt.lineSpacing = 4f;
        hintCard.SetActive(false);

        // Top-Right Column (Shift Timer Card + Deliver To Shop Pill Card)
        GameObject rightColumn = CreateUIObject("TopRightColumn", root.transform);
        RectTransform rcRect = rightColumn.GetComponent<RectTransform>();
        rcRect.anchorMin = new Vector2(1f, 1f);
        rcRect.anchorMax = new Vector2(1f, 1f);
        rcRect.pivot = new Vector2(1f, 1f);
        rcRect.anchoredPosition = new Vector2(-24f, -24f);
        VerticalLayoutGroup rcVLG = rightColumn.AddComponent<VerticalLayoutGroup>();
        rcVLG.spacing = 10f;
        rcVLG.childAlignment = TextAnchor.UpperRight;
        rcVLG.childControlWidth = true;
        rcVLG.childControlHeight = true;
        rcVLG.childForceExpandWidth = false;
        rcVLG.childForceExpandHeight = false;
        ContentSizeFitter rcCSF = rightColumn.AddComponent<ContentSizeFitter>();
        rcCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        rcCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Top-Right Shift Timer Card
        GameObject timerCard = CreateUIObject("WorkbenchShiftTimerCard", rightColumn.transform);
        ApplySliced(timerCard.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        timerCard.GetComponent<Image>().raycastTarget = false;
        HorizontalLayoutGroup tcHLG = timerCard.AddComponent<HorizontalLayoutGroup>();
        tcHLG.padding = new RectOffset(16, 16, 10, 10);
        tcHLG.spacing = 14f;
        tcHLG.childAlignment = TextAnchor.MiddleLeft;
        tcHLG.childControlWidth = true;
        tcHLG.childControlHeight = true;
        tcHLG.childForceExpandWidth = false;
        ContentSizeFitter tcCSF = timerCard.AddComponent<ContentSizeFitter>();
        tcCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        tcCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text wbDayTxt = CreateShiftBlock(timerCard.transform, "DayCol", "SHIFT", "DAY 1", ColTextPrimary, false, out _);
        CreateVertDivider(timerCard.transform, 28f);
        TMP_Text wbTimeTxt = CreateShiftBlock(timerCard.transform, "TimeCol", "TIME LEFT", "03:00", ColPhosphor, false, out _);

        // Top-Right Deliver To Shop Pill Card
        GameObject deliverCard = CreateUIObject("DeliverToCard", rightColumn.transform);
        ApplySliced(deliverCard.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        deliverCard.GetComponent<Image>().raycastTarget = false;

        VerticalLayoutGroup dcVLG = deliverCard.AddComponent<VerticalLayoutGroup>();
        dcVLG.padding = new RectOffset(14, 14, 10, 10);
        dcVLG.spacing = 5f;
        dcVLG.childControlWidth = true;
        dcVLG.childControlHeight = true;
        ContentSizeFitter dcCSF = deliverCard.AddComponent<ContentSizeFitter>();
        dcCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        dcCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateTMP(deliverCard.transform, "DeliverLabel", "DELIVER TO", 10, FontStyles.Bold, ColTextMuted, TextAlignmentOptions.Left);

        GameObject shopPill = CreateUIObject("ShopPill", deliverCard.transform);
        Image shopBg = shopPill.AddComponent<Image>();
        ApplySliced(shopBg, sprCardSubtle, ColSurface2);
        shopBg.raycastTarget = false;
        HorizontalLayoutGroup spHLG = shopPill.AddComponent<HorizontalLayoutGroup>();
        spHLG.padding = new RectOffset(10, 12, 5, 5);
        spHLG.spacing = 7f;
        spHLG.childAlignment = TextAnchor.MiddleLeft;
        spHLG.childControlWidth = true;
        spHLG.childControlHeight = true;

        GameObject dotObj = CreateUIObject("ShopDot", shopPill.transform);
        Image shopDot = dotObj.AddComponent<Image>();
        shopDot.sprite = sprKnob;
        shopDot.color = ColPhosphor;
        shopDot.raycastTarget = false;
        AddLE(dotObj, minW: 9f, prefW: 9f, minH: 9f, prefH: 9f);

        TMP_Text shopTxt = CreateTMP(shopPill.transform, "ShopName", "Shop Name", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        shopTxt.textWrappingMode = TextWrappingModes.NoWrap;

        // Bottom-Center Dynamic Control Strip
        TMP_Text stripTxt = CreateBottomControlStrip(root.transform, "<color=#5CFF8A><b>[LMB Drag]</b></color> Move   ·   <color=#5CFF8A><b>[RMB Drag]</b></color> Rotate   ·   <color=#5CFF8A><b>[E]</b></color> Exit");

        // Wire WorkbenchGuidanceHUD
        Undo.RecordObject(wbHUD, "Wire WorkbenchGuidanceHUD");
        wbHUD.workbenchHudRoot = root;
        wbHUD.workbenchTimerCardRoot = timerCard;
        wbHUD.workbenchDayText = wbDayTxt;
        wbHUD.workbenchTimerText = wbTimeTxt;
        wbHUD.checklistCardRoot = card;
        wbHUD.checklistTitleText = titleTxt;
        wbHUD.checklistCountText = countTxt;
        wbHUD.stepLabelTexts = stepLabels;
        wbHUD.stepCheckTexts = stepChecks;
        wbHUD.stepCheckBoxes = stepBoxes;
        wbHUD.deliverToCardRoot = deliverCard;
        wbHUD.shopPillBackground = shopBg;
        wbHUD.shopPillDot = shopDot;
        wbHUD.shopPillText = shopTxt;
        wbHUD.partSourceHintCardRoot = hintCard;
        wbHUD.partSourceHintTitleText = hintTitleTxt;
        wbHUD.partSourceHintBodyText = hintBodyTxt;
        wbHUD.controlStripText = stripTxt;
        EditorUtility.SetDirty(wbHUD);

        root.SetActive(false);
    }

    // =========================================================================
    // 4. SALVAGE LOCKER WORLD-SPACE TERMINAL (Locker_WorldCanvas)
    // =========================================================================
    private static int BuildSalvageLockerTerminals()
    {
        SalvageSpawnerButton[] buttons = Object.FindObjectsByType<SalvageSpawnerButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int count = 0;

        string[] rarityNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        Color[] rarityColors = { Hex("#E8FFF0"), Hex("#4ADE80"), Hex("#38BDF8"), Hex("#C084FC"), Hex("#FFB84D") };

        foreach (SalvageSpawnerButton btn in buttons)
        {
            if (btn == null || btn.eventOnly || btn.targetToolSpawner != null) continue;

            Undo.RegisterFullObjectHierarchyUndo(btn.gameObject, "Build Module 2 Salvage Locker Terminal");

            Transform oldCanvas = btn.transform.Find("Locker_WorldCanvas");
            if (oldCanvas != null) Undo.DestroyObjectImmediate(oldCanvas.gameObject);

            // Disable legacy raw floating rarityPreviewText GameObject if assigned
            if (btn.rarityPreviewText != null && btn.rarityPreviewText.gameObject != btn.gameObject)
            {
                Undo.RecordObject(btn.rarityPreviewText.gameObject, "Hide legacy floating rarity text");
                btn.rarityPreviewText.gameObject.SetActive(false);
            }

            GameObject canvasObj = new GameObject("Locker_WorldCanvas", typeof(RectTransform), typeof(Canvas));
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create Locker_WorldCanvas");
            canvasObj.transform.SetParent(btn.transform, false);

            Canvas c = canvasObj.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform cRect = canvasObj.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(300f, 240f);
            // Position neatly above the physical button; designer can fine-tune localPosition if rotated
            cRect.localPosition = new Vector3(0f, 0.36f, 0f);
            cRect.localRotation = Quaternion.identity;
            cRect.localScale = Vector3.one * 0.0018f;

            // Framed Terminal Card
            GameObject card = CreateUIObject("TerminalCard", canvasObj.transform);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(290f, 200f);
            Image frameImg = card.AddComponent<Image>();
            ApplySliced(frameImg, sprHoloGlass, ColHoloTint);

            VerticalLayoutGroup cVLG = card.AddComponent<VerticalLayoutGroup>();
            cVLG.padding = new RectOffset(16, 16, 14, 14);
            cVLG.spacing = 8f;
            cVLG.childControlWidth = true;
            cVLG.childControlHeight = true;
            cVLG.childForceExpandWidth = true;
            cVLG.childForceExpandHeight = false;
            card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // State A: No Power
            GameObject noPowerRoot = CreateUIObject("NoPowerState", card.transform);
            VerticalLayoutGroup npVLG = noPowerRoot.AddComponent<VerticalLayoutGroup>();
            npVLG.spacing = 6f;
            npVLG.childControlWidth = true;
            npVLG.childControlHeight = true;
            npVLG.childForceExpandWidth = true;

            TMP_Text npTitle = CreateTMP(noPowerRoot.transform, "NoPowerTitle", "NO POWER", 15, FontStyles.Bold, ColCrimson, TextAlignmentOptions.Left);
            TMP_Text npBody  = CreateTMP(noPowerRoot.transform, "NoPowerBody", "Repair the Electric Box on the left wall to unlock the Salvage Locker.", 13, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);

            // State B: Powered
            GameObject poweredRoot = CreateUIObject("PoweredState", card.transform);
            VerticalLayoutGroup pVLG = poweredRoot.AddComponent<VerticalLayoutGroup>();
            pVLG.spacing = 7f;
            pVLG.childControlWidth = true;
            pVLG.childControlHeight = true;
            pVLG.childForceExpandWidth = true;

            CreateTMP(poweredRoot.transform, "Title", "SALVAGE LOCKER", 15, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);

            GameObject rList = CreateUIObject("RarityList", poweredRoot.transform);
            VerticalLayoutGroup rlVLG = rList.AddComponent<VerticalLayoutGroup>();
            rlVLG.spacing = 5f;
            rlVLG.childControlWidth = true;
            rlVLG.childControlHeight = true;
            rlVLG.childForceExpandWidth = true;

            TMP_Text[] rNames = new TMP_Text[5];
            TMP_Text[] rPcts  = new TMP_Text[5];
            Image[] rDots     = new Image[5];

            for (int i = 0; i < 5; i++)
            {
                GameObject row = CreateUIObject($"RarityRow_{rarityNames[i]}", rList.transform);
                HorizontalLayoutGroup rHLG = row.AddComponent<HorizontalLayoutGroup>();
                rHLG.spacing = 8f;
                rHLG.childAlignment = TextAnchor.MiddleLeft;
                rHLG.childControlWidth = true;
                rHLG.childControlHeight = true;
                rHLG.childForceExpandWidth = false;

                GameObject dotObj = CreateUIObject("Dot", row.transform);
                Image dotImg = dotObj.AddComponent<Image>();
                dotImg.sprite = sprKnob;
                dotImg.color = rarityColors[i];
                dotImg.raycastTarget = false;
                AddLE(dotObj, minW: 8f, prefW: 8f, minH: 8f, prefH: 8f);

                TMP_Text nTxt = CreateTMP(row.transform, "Name", rarityNames[i], 13, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);
                AddLE(nTxt.gameObject, flexW: 1f);
                TMP_Text pTxt = CreateTMP(row.transform, "Percent", i == 0 ? "100.0%" : "0.0%", 13, FontStyles.Bold, i == 0 ? ColTextPrimary : ColTextMuted, TextAlignmentOptions.Right);

                rDots[i]  = dotImg;
                rNames[i] = nTxt;
                rPcts[i]  = pTxt;
            }

            CreateDivider(poweredRoot.transform);
            TMP_Text promptTxt = CreateTMP(poweredRoot.transform, "PromptFooter",
                "<color=#5CFF8A><b>[E]</b></color> or <color=#5CFF8A><b>[LMB]</b></color> Roll Salvage",
                12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);

            noPowerRoot.SetActive(btn.requireElectricBoxPower);
            poweredRoot.SetActive(!btn.requireElectricBoxPower);

            // Wire SalvageSpawnerButton
            Undo.RecordObject(btn, "Wire SalvageSpawnerButton World Terminal");
            btn.terminalFrameImage = frameImg;
            btn.poweredFrameSprite = sprHoloGlass;
            btn.noPowerFrameSprite = sprFrameRed;
            btn.noPowerStateRoot = noPowerRoot;
            btn.noPowerTitleText = npTitle;
            btn.noPowerBodyText = npBody;
            btn.poweredStateRoot = poweredRoot;
            btn.rarityNameTexts = rNames;
            btn.rarityPercentTexts = rPcts;
            btn.rarityDotImages = rDots;
            btn.terminalPromptText = promptTxt;
            btn.rarityPreviewText = null;
            EditorUtility.SetDirty(btn);

            count++;
        }

        return count;
    }

    // ==================== HELPERS ====================
    private static TMP_Text CreateBottomControlStrip(Transform parent, string defaultText)
    {
        GameObject strip = CreateUIObject("BottomControlStrip", parent);
        RectTransform rt = strip.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 24f);
        ApplySliced(strip.AddComponent<Image>(), sprHoloGlass, ColHoloTint);
        strip.GetComponent<Image>().raycastTarget = false;

        HorizontalLayoutGroup hlg = strip.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 10, 10);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        ContentSizeFitter csf = strip.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text txt = CreateTMP(strip.transform, "ControlsText", defaultText, 14, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Center);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        return txt;
    }

    private static GameObject FindOrCreateOverlayCanvas(string canvasName, int sortOrder)
    {
        GameObject existing = GameObject.Find(canvasName);
        if (existing != null && existing.GetComponent<Canvas>() != null) return existing;

        GameObject go = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(go, $"Create {canvasName}");
        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = sortOrder;
        CanvasScaler cs = go.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        return go;
    }

    private static void CreateDivider(Transform parent)
    {
        GameObject div = CreateUIObject("Divider", parent);
        Image img = div.AddComponent<Image>();
        img.color = ColBorderSubtle;
        img.raycastTarget = false;
        AddLE(div, minH: 1f, prefH: 1f);
    }

    private static void CreateVertDivider(Transform parent, float height)
    {
        GameObject div = CreateUIObject("VertDivider", parent);
        Image img = div.AddComponent<Image>();
        img.color = ColBorderSubtle;
        img.raycastTarget = false;
        AddLE(div, minW: 1f, prefW: 1f, minH: height, prefH: height);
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

    private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }

    private static void LoadAssets()
    {
        sprHoloGlass  = FindSprite("ui_holo_glass");
        sprFrameRed   = FindSprite("ui_frame_red");
        sprCardSubtle = FindSprite("ui_card_subtle");
        sprKeycap     = FindSprite("ui_keycap");
        sprWhite      = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sprKnob       = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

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
            if (Path.GetFileNameWithoutExtension(path).Equals(spriteName, System.StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }

    [MenuItem("Tools/Second Chance UI/Create Workbench Digital Clock (3D Prop)")]
    public static void CreateWorkbenchDigitalClockInScene()
    {
        LoadAssets();
        WorkshopViewManager vm = Object.FindFirstObjectByType<WorkshopViewManager>(FindObjectsInactive.Include);
        WorkbenchDigitalClock clock = WorkbenchDigitalClock.EnsureClockOnWorkbench(vm);
        if (clock == null)
        {
            GameObject go = new GameObject("WorkbenchDigitalClock");
            clock = go.AddComponent<WorkbenchDigitalClock>();
        }
        clock.optionalFont = monoFont;
        clock.BuildProceduralClockVisuals();
        Undo.RegisterCreatedObjectUndo(clock.gameObject, "Create Workbench Digital Clock");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = clock.gameObject;
        Debug.Log("[Module2HUDBuilder] Created WorkbenchDigitalClock 3D prop on workbench. You can freely reposition it in the Scene view.");
    }
}
#endif
