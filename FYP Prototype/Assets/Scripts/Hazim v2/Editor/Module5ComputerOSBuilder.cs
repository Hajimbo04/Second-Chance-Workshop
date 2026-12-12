#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// One-click Unity Editor builder for Module 5 (Level 2 Workshop Computer OS).
/// Run via: Tools -> Second Chance UI -> Build Module 5 (Workshop Computer OS)
/// Works inside 'Comp Monitor Canvas' Prefab Mode OR in the open 'Proto_v4 1' scene.
/// Preserves existing ShopUIController partID/price/physicalPrefab data, all 5 app controllers,
/// ComputerUIConfigurator, and FMODComputerOSAudioBridge.
/// </summary>
public static class Module5ComputerOSBuilder
{
    private static readonly Color ColCrtVoid       = Hex("#06120A");
    private static readonly Color ColSidebarBg     = Hex("#08180E");
    private static readonly Color ColSurface1      = Hex("#0B1F12");
    private static readonly Color ColSurface2      = Hex("#102C1A");
    private static readonly Color ColPhosphor      = Hex("#5CFF8A");
    private static readonly Color ColAmber         = Hex("#FFB84D");
    private static readonly Color ColAmberBg       = new Color(1f, 0.7216f, 0.302f, 0.14f);
    private static readonly Color ColCyan          = Hex("#4DF0FF");
    private static readonly Color ColCrimson       = Hex("#FF4D5A");
    private static readonly Color ColTextPrimary   = Hex("#E8FFF0");
    private static readonly Color ColTextSecondary = Hex("#A8D4B5");
    private static readonly Color ColTextMuted     = Hex("#679175");
    private static readonly Color ColBorderSubtle  = new Color(0.3608f, 1f, 0.5412f, 0.24f);
    private static readonly Color ColBorderMid     = new Color(0.3608f, 1f, 0.5412f, 0.52f);

    private static TMP_FontAsset monoFont;
    private static Sprite sprFrameGreen, sprCardSubtle, sprBtnPrimary, sprBtnSecondary, sprBtnHover, sprBtnDanger, sprKeycap, sprScanlines, sprWhite, sprKnob;

    [MenuItem("Tools/Second Chance UI/Build Module 5 (Workshop Computer OS)")]
    public static void BuildModule5ComputerOS()
    {
        LoadAssets();

        // 1. Locate 'Comp Monitor Canvas' (Prefab Stage first, then Selection, then Scene)
        Transform searchRoot = null;
        PrefabStage prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
        GameObject canvasObj = null;

        if (prefabStage != null)
        {
            searchRoot = prefabStage.prefabContentsRoot.transform;
            canvasObj = FindCanvasInRoot(searchRoot, "Comp Monitor Canvas");
            if (canvasObj == null && prefabStage.prefabContentsRoot.GetComponent<Canvas>() != null)
                canvasObj = prefabStage.prefabContentsRoot;
        }

        if (canvasObj == null && Selection.activeGameObject != null)
        {
            Canvas selC = Selection.activeGameObject.GetComponentInParent<Canvas>();
            if (selC != null && selC.gameObject.name.Contains("Comp"))
            {
                canvasObj = selC.gameObject;
                searchRoot = canvasObj.transform.root;
            }
        }

        if (canvasObj == null)
        {
            canvasObj = GameObject.Find("Comp Monitor Canvas");
            if (canvasObj != null) searchRoot = canvasObj.transform.root;
        }

        if (canvasObj == null)
        {
            ComputerOSController os = UnityEngine.Object.FindFirstObjectByType<ComputerOSController>(FindObjectsInactive.Include);
            if (os != null)
            {
                Canvas c = os.GetComponentInParent<Canvas>();
                if (c != null) canvasObj = c.gameObject;
            }
        }

        if (canvasObj == null)
        {
            EditorUtility.DisplayDialog("Comp Monitor Canvas Not Found",
                "Could not find 'Comp Monitor Canvas'.\n\nPlease open your 'Comp Monitor Canvas' prefab or the 'Proto_v4 1' scene, then run this menu again.",
                "OK");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 5 Workshop Computer OS");

        // 2. Host ALL 6 Computer OS controllers directly on Comp Monitor Canvas root (always active!)
        //    so none of them ever get trapped inside inactive _LegacyCompMonitor_Backup or lost cross-scene.
        ComputerOSController osCtrl = GetOrAddOnRoot<ComputerOSController>(canvasObj);

        if (canvasObj.GetComponent<ComputerUIConfigurator>() == null)
            Undo.AddComponent<ComputerUIConfigurator>(canvasObj);

        JobQueueUIController jobUI = GetOrAddOnRoot<JobQueueUIController>(canvasObj);
        ShopUIController shopUI = GetOrAddOnRoot<ShopUIController>(canvasObj);
        UpgradesUIController upgradesUI = GetOrAddOnRoot<UpgradesUIController>(canvasObj);

        // Preserve fallbackBadgeSprite if EcoMilestonesUIController was previously on a child panel
        EcoMilestonesUIController legacyChildEco = FindCompInChildrenExcludingRoot<EcoMilestonesUIController>(canvasObj);
        EcoMilestonesUIController ecoUI = GetOrAddOnRoot<EcoMilestonesUIController>(canvasObj);
        if (legacyChildEco != null && ecoUI.fallbackBadgeSprite == null)
            ecoUI.fallbackBadgeSprite = legacyChildEco.fallbackBadgeSprite;

        WorkshopCustomizationUIController decorUI = GetOrAddOnRoot<WorkshopCustomizationUIController>(canvasObj);

        // If run inside an open scene, warn/disable any duplicate external JobQueueUIController outside Comp Monitor Canvas
        if (prefabStage == null)
        {
            foreach (JobQueueUIController otherJobUI in UnityEngine.Object.FindObjectsByType<JobQueueUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (otherJobUI != null && otherJobUI != jobUI && otherJobUI.gameObject != canvasObj)
                {
                    Undo.RecordObject(otherJobUI, "Disable duplicate external JobQueueUIController");
                    otherJobUI.enabled = false;
                    Debug.Log($"[Module5ComputerOSBuilder] Disabled duplicate external JobQueueUIController on '{otherJobUI.gameObject.name}' so Comp Monitor Canvas owns the Job Board.");
                }
            }
        }

        // 3. Archive legacy children safely
        ArchiveLegacyChildren(canvasObj.transform, "PC_Root", "_LegacyCompMonitor_Backup");

        // 4. Build PC_Root at crisp 960x640 virtual pixels, scaled to fit Comp Monitor Canvas exactly
        const float virtualW = 960f;
        const float virtualH = 640f;
        RectTransform cRect = canvasObj.GetComponent<RectTransform>();
        float canvasW = cRect != null && cRect.rect.width > 0.01f ? cRect.rect.width : virtualW;
        float canvasH = cRect != null && cRect.rect.height > 0.01f ? cRect.rect.height : virtualH;
        float fitScale = Mathf.Min(canvasW / virtualW, canvasH / virtualH);

        GameObject pcRoot = CreateUIObject("PC_Root", canvasObj.transform);
        RectTransform rootRect = pcRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = new Vector2(virtualW, virtualH);
        rootRect.localScale = new Vector3(fitScale, fitScale, 1f);

        ApplySliced(pcRoot.AddComponent<Image>(), sprFrameGreen, Color.white);
        pcRoot.AddComponent<RectMask2D>();

        VerticalLayoutGroup rootVLG = pcRoot.AddComponent<VerticalLayoutGroup>();
        rootVLG.padding = new RectOffset(4, 4, 4, 4);
        rootVLG.spacing = 0f;
        rootVLG.childControlWidth = true;
        rootVLG.childControlHeight = true;
        rootVLG.childForceExpandWidth = true;
        rootVLG.childForceExpandHeight = false;

        // ---- PERSISTENT TOP BAR (H: 46, flexH: 0 so it never stretches vertically) ----
        GameObject topBar = CreateUIObject("TopBar", pcRoot.transform);
        topBar.AddComponent<Image>().color = ColSurface1;
        HorizontalLayoutGroup tbHLG = topBar.AddComponent<HorizontalLayoutGroup>();
        tbHLG.padding = new RectOffset(16, 14, 0, 0);
        tbHLG.spacing = 16f;
        tbHLG.childAlignment = TextAnchor.MiddleLeft;
        tbHLG.childControlWidth = true;
        tbHLG.childControlHeight = true;
        tbHLG.childForceExpandWidth = false;
        tbHLG.childForceExpandHeight = false;
        AddLE(topBar, minH: 46f, prefH: 46f, flexH: 0f);

        TMP_Text brandTitle = CreateTMP(topBar.transform, "BrandTitle", "WORKSHOP PC", 16, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        AddLE(brandTitle.gameObject, flexW: 1f);

        TMP_Text topDay   = CreateTMP(topBar.transform, "TopBarDay",   "Day 2",              13, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Right);
        TMP_Text topCash  = CreateTMP(topBar.transform, "TopBarCash",  "Cash: $120",         13, FontStyles.Bold,   ColAmber,       TextAlignmentOptions.Right);
        TMP_Text topEp    = CreateTMP(topBar.transform, "TopBarEP",    "75 EP",              13, FontStyles.Bold,   ColCyan,        TextAlignmentOptions.Right);
        TMP_Text topLevel = CreateTMP(topBar.transform, "TopBarLevel", "Lvl 1 (Apprentice)", 13, FontStyles.Normal, ColTextMuted,   TextAlignmentOptions.Right);

        // Fixed Top-Right [E] Exit Button (compact, never stretches tall)
        GameObject exitObj = CreateUIObject("ExitButton", topBar.transform);
        ApplySliced(exitObj.AddComponent<Image>(), sprCardSubtle, Color.white);
        Button exitBtn = exitObj.AddComponent<Button>();
        ConfigureHover(exitBtn);
        HorizontalLayoutGroup exHLG = exitObj.AddComponent<HorizontalLayoutGroup>();
        exHLG.padding = new RectOffset(8, 10, 4, 4);
        exHLG.spacing = 6f;
        exHLG.childAlignment = TextAnchor.MiddleCenter;
        exHLG.childControlWidth = true;
        exHLG.childControlHeight = true;
        exHLG.childForceExpandWidth = false;
        exHLG.childForceExpandHeight = false;
        ContentSizeFitter exCSF = exitObj.AddComponent<ContentSizeFitter>();
        exCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        exCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddLE(exitObj, minH: 28f, prefH: 28f, flexH: 0f, flexW: 0f);

        GameObject keyE = CreateUIObject("KeycapE", exitObj.transform);
        ApplySliced(keyE.AddComponent<Image>(), sprKeycap, Color.white);
        AddLE(keyE, minW: 20f, prefW: 20f, flexW: 0f, minH: 20f, prefH: 20f, flexH: 0f);
        TMP_Text keyETxt = CreateTMP(keyE.transform, "Key", "E", 11, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        StretchFull(keyETxt.rectTransform);
        TMP_Text exLbl = CreateTMP(exitObj.transform, "ExitLabel", "Exit", 13, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Left);
        exLbl.textWrappingMode = TextWrappingModes.NoWrap;

        // TopBar bottom divider
        GameObject topDiv = CreateUIObject("TopDivider", pcRoot.transform);
        topDiv.AddComponent<Image>().color = ColBorderMid;
        topDiv.GetComponent<Image>().raycastTarget = false;
        AddLE(topDiv, minH: 1f, prefH: 1f, flexH: 0f);

        // ---- BODY SPLIT (LeftSidebar W:174 fixed | ContentArea FlexW:1) ----
        GameObject bodySplit = CreateUIObject("BodySplit", pcRoot.transform);
        HorizontalLayoutGroup bsHLG = bodySplit.AddComponent<HorizontalLayoutGroup>();
        bsHLG.spacing = 0f;
        bsHLG.childControlWidth = true;
        bsHLG.childControlHeight = true;
        bsHLG.childForceExpandWidth = false;
        bsHLG.childForceExpandHeight = true;
        AddLE(bodySplit, flexH: 1f);

        // Left Sidebar (strictly fixed width 174px, flexW: 0!)
        GameObject sidebar = CreateUIObject("LeftSidebar", bodySplit.transform);
        sidebar.AddComponent<Image>().color = ColSidebarBg;
        VerticalLayoutGroup sbVLG = sidebar.AddComponent<VerticalLayoutGroup>();
        sbVLG.padding = new RectOffset(10, 10, 12, 12);
        sbVLG.spacing = 6f;
        sbVLG.childAlignment = TextAnchor.UpperLeft;
        sbVLG.childControlWidth = true;
        sbVLG.childControlHeight = true;
        sbVLG.childForceExpandWidth = true;
        sbVLG.childForceExpandHeight = false;
        AddLE(sidebar, minW: 174f, prefW: 174f, flexW: 0f);

        Button navHome     = CreateSidebarButton(sidebar.transform, "Nav_Home",          "Home",           out _, isDefaultActive: true);
        Button navJobs     = CreateSidebarButton(sidebar.transform, "Nav_JobBoard",      "Job Board",      out _);
        Button navShop     = CreateSidebarButton(sidebar.transform, "Nav_OnlineShop",    "Online Shop",    out _);
        Button navUpgrades = CreateSidebarButton(sidebar.transform, "Nav_Upgrades",      "Upgrades",       out _);
        Button navEco      = CreateSidebarButton(sidebar.transform, "Nav_EcoMilestones", "Eco Milestones", out GameObject ecoReadyDot, addReadyDot: true);
        Button navDecor    = CreateSidebarButton(sidebar.transform, "Nav_WorkshopDecor", "Workshop Decor", out _);

        // Sidebar vertical divider
        GameObject sideDiv = CreateUIObject("SidebarDivider", bodySplit.transform);
        sideDiv.AddComponent<Image>().color = ColBorderSubtle;
        sideDiv.GetComponent<Image>().raycastTarget = false;
        AddLE(sideDiv, minW: 1f, prefW: 1f, flexW: 0f);

        // Main Content Area (~777 x 585)
        GameObject contentArea = CreateUIObject("ContentArea", bodySplit.transform);
        contentArea.AddComponent<Image>().color = ColCrtVoid;
        AddLE(contentArea, minW: 700f, prefW: 777f, flexW: 1f);

        // ---- BUILD ALL 6 APP PANELS ----
        GameObject panelHome = BuildHomePanel(contentArea.transform,
            out Button tileJobs, out Button tileShop, out Button tileUpgrades, out Button tileEco, out Button tileDecor,
            out TMP_Text subJobs, out TMP_Text subEco, out TMP_Text subDecor);

        GameObject panelJobs     = BuildJobBoardPanel(contentArea.transform, jobUI);
        GameObject panelShop     = BuildOnlineShopPanel(contentArea.transform, shopUI);
        GameObject panelUpgrades = BuildUpgradesPanel(contentArea.transform, upgradesUI);
        GameObject panelEco      = BuildEcoMilestonesPanel(contentArea.transform, ecoUI);
        GameObject panelDecor    = BuildWorkshopDecorPanel(contentArea.transform, decorUI);

        // Auto-assign sliced icons to scene EcoLedgerManager & WorkshopCustomizationManager if present
        AutoAssignSceneIcons();

        // Subtle CRT scanlines overlay
        if (sprScanlines != null)
        {
            GameObject scan = CreateUIObject("ScanlineOverlay", pcRoot.transform);
            StretchFull(scan.GetComponent<RectTransform>(), 4f);
            Image sImg = scan.AddComponent<Image>();
            sImg.sprite = sprScanlines;
            sImg.type = Image.Type.Tiled;
            sImg.color = new Color(1f, 1f, 1f, 0.05f);
            sImg.raycastTarget = false;
            scan.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        // ---- WIRE ComputerOSController ----
        Undo.RecordObject(osCtrl, "Wire ComputerOSController");
        osCtrl.jobUI = jobUI;
        osCtrl.shopUI = shopUI;
        osCtrl.upgradesUI = upgradesUI;
        osCtrl.ecoMilestonesUI = ecoUI;
        osCtrl.customizationUI = decorUI;

        osCtrl.topBarDayText = topDay;
        osCtrl.topBarCashText = topCash;
        osCtrl.topBarEpText = topEp;
        osCtrl.topBarLevelText = topLevel;

        osCtrl.homePanel = panelHome;
        osCtrl.homeTabButton = navHome;
        osCtrl.homeJobTileButton = tileJobs;
        osCtrl.homeShopTileButton = tileShop;
        osCtrl.homeUpgradesTileButton = tileUpgrades;
        osCtrl.homeEcoTileButton = tileEco;
        osCtrl.homeDecorTileButton = tileDecor;
        osCtrl.homeJobsSubtitleText = subJobs;
        osCtrl.homeEcoSubtitleText = subEco;
        osCtrl.homeDecorSubtitleText = subDecor;

        osCtrl.jobBoardTabButton = navJobs;
        osCtrl.shopTabButton = navShop;
        osCtrl.upgradesTabButton = navUpgrades;
        osCtrl.ecoMilestonesTabButton = navEco;
        osCtrl.customizationTabButton = navDecor;
        osCtrl.ecoMilestonesReadyBadge = ecoReadyDot;
        osCtrl.closeAppsButton = exitBtn;
        EditorUtility.SetDirty(osCtrl);

        // Default editor visibility: Home active, 5 apps inactive
        panelHome.SetActive(true);
        panelJobs.SetActive(false);
        panelShop.SetActive(false);
        panelUpgrades.SetActive(false);
        panelEco.SetActive(false);
        panelDecor.SetActive(false);

        Selection.activeGameObject = pcRoot;
        if (prefabStage != null) EditorSceneManager.MarkSceneDirty(prefabStage.scene);
        else EditorSceneManager.MarkSceneDirty(canvasObj.scene);

        Debug.Log($"[Module5ComputerOSBuilder] Successfully built Module 5 Workshop Computer OS inside '{canvasObj.name}' (960x640 @ scale {fitScale:F4}). Old UI safely archived under '_LegacyCompMonitor_Backup'.");
    }

    // ==================== 1. HOME PANEL (3x2 Tile Grid) ====================
    private static GameObject BuildHomePanel(
        Transform parent,
        out Button tileJobs, out Button tileShop, out Button tileUpgrades, out Button tileEco, out Button tileDecor,
        out TMP_Text subJobs, out TMP_Text subEco, out TMP_Text subDecor)
    {
        GameObject panel = CreateAppPanel("Panel_Home", parent);

        CreateTMP(panel.transform, "HomeHeading", "Select an app", 16, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);

        GameObject grid = CreateUIObject("HomeGrid", panel.transform);
        GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 3;
        glg.spacing = new Vector2(12f, 12f);
        glg.cellSize = new Vector2(236f, 118f);
        AddLE(grid, flexH: 1f);

        tileJobs     = CreateHomeTile(grid.transform, "Tile_JobBoard",      "Job Board",      "3 repair requests available", ColPhosphor,    out subJobs);
        tileShop     = CreateHomeTile(grid.transform, "Tile_OnlineShop",    "Online Shop",    "Buy replacement parts",       ColAmber,       out _);
        tileUpgrades = CreateHomeTile(grid.transform, "Tile_Upgrades",      "Upgrades",       "8 workshop perks",            ColTextPrimary, out _);
        tileEco      = CreateHomeTile(grid.transform, "Tile_EcoMilestones", "Eco Milestones", "0 / 6 badges unlocked",       ColCyan,        out subEco);
        tileDecor    = CreateHomeTile(grid.transform, "Tile_WorkshopDecor", "Workshop Decor", "Spend Eco-Points (0 EP)",     ColTextPrimary, out subDecor);

        return panel;
    }

    private static Button CreateHomeTile(Transform parent, string name, string title, string sub, Color titleColor, out TMP_Text subTmp)
    {
        GameObject obj = CreateUIObject(name, parent);
        // Use Color.white so ui_card_subtle's baked dark #0B1F12 fill + crisp green border stay clearly visible
        ApplySliced(obj.AddComponent<Image>(), sprCardSubtle, Color.white);
        Button btn = obj.AddComponent<Button>();
        ConfigureHover(btn);

        VerticalLayoutGroup vlg = obj.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 18, 18);
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.MiddleLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateTMP(obj.transform, "Title", title, 16, FontStyles.Bold, titleColor, TextAlignmentOptions.Left);
        subTmp = CreateTMP(obj.transform, "Subtitle", sub, 12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        return btn;
    }

    // ==================== 2. JOB BOARD PANEL (ActiveJobBar + 3 Equal Cards) ====================
    private static GameObject BuildJobBoardPanel(Transform parent, JobQueueUIController jobUI)
    {
        GameObject panel = CreateAppPanel("Panel_JobBoard", parent);

        // Dedicated Top ActiveJobBar (never hidden behind Workshop Decor!)
        GameObject activeBar = CreateUIObject("ActiveJobBar", panel.transform);
        ApplySliced(activeBar.AddComponent<Image>(), sprCardSubtle, ColAmberBg);
        HorizontalLayoutGroup abHLG = activeBar.AddComponent<HorizontalLayoutGroup>();
        abHLG.padding = new RectOffset(14, 12, 8, 8);
        abHLG.spacing = 12f;
        abHLG.childAlignment = TextAnchor.MiddleLeft;
        abHLG.childControlWidth = true;
        abHLG.childControlHeight = true;
        abHLG.childForceExpandWidth = false;

        TMP_Text activeBarTxt = CreateTMP(activeBar.transform, "ActiveJobBarText", "Active Job: Radio ($75) → Shop", 13, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(activeBarTxt.gameObject, flexW: 1f);

        Button abortBtn = CreateFittedButton(activeBar.transform, "Btn_AbortJob", "Abort Job", sprBtnDanger, ColTextPrimary, 12, 6);
        activeBar.SetActive(false);

        // Select Prompt Header (shown when no active job)
        TMP_Text selectPrompt = CreateTMP(panel.transform, "SelectPromptHeader", "Select a repair request to accept:", 13, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);

        // 3 Equal Ticket Cards
        GameObject jobsGrid = CreateUIObject("JobsGrid", panel.transform);
        HorizontalLayoutGroup jgHLG = jobsGrid.AddComponent<HorizontalLayoutGroup>();
        jgHLG.spacing = 12f;
        jgHLG.childControlWidth = true;
        jgHLG.childControlHeight = true;
        jgHLG.childForceExpandWidth = true;
        jgHLG.childForceExpandHeight = true;
        AddLE(jobsGrid, flexH: 1f);

        JobQueueUIController.JobUIEntry[] entries = new JobQueueUIController.JobUIEntry[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject card = CreateUIObject($"JobCard_{i + 1}", jobsGrid.transform);
            ApplySliced(card.AddComponent<Image>(), sprCardSubtle, Color.white);
            VerticalLayoutGroup cVLG = card.AddComponent<VerticalLayoutGroup>();
            cVLG.padding = new RectOffset(13, 13, 13, 13);
            cVLG.spacing = 8f;
            cVLG.childControlWidth = true;
            cVLG.childControlHeight = true;
            cVLG.childForceExpandWidth = true;
            cVLG.childForceExpandHeight = false;

            // Header Row: Name + $Pay
            GameObject headRow = CreateUIObject("HeaderRow", card.transform);
            HorizontalLayoutGroup hrHLG = headRow.AddComponent<HorizontalLayoutGroup>();
            hrHLG.spacing = 6f;
            hrHLG.childAlignment = TextAnchor.MiddleLeft;
            hrHLG.childControlWidth = true;
            hrHLG.childControlHeight = true;
            hrHLG.childForceExpandWidth = false;

            TMP_Text nameTxt = CreateTMP(headRow.transform, "TitleText", "Item Name", 15, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            AddLE(nameTxt.gameObject, flexW: 1f);
            TMP_Text payTxt = CreateTMP(headRow.transform, "PayText", "$60", 15, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

            // Optional Amber UPCYCLE Tag
            GameObject upTagWrap = CreateUIObject("UpcycleTagRow", card.transform);
            HorizontalLayoutGroup utHLG = upTagWrap.AddComponent<HorizontalLayoutGroup>();
            utHLG.childControlWidth = true;
            utHLG.childControlHeight = true;
            utHLG.childForceExpandWidth = false;

            GameObject upTag = CreateUIObject("UpcycleTag", upTagWrap.transform);
            ApplySliced(upTag.AddComponent<Image>(), sprCardSubtle, ColAmberBg);
            HorizontalLayoutGroup utiHLG = upTag.AddComponent<HorizontalLayoutGroup>();
            utiHLG.padding = new RectOffset(8, 8, 2, 2);
            utiHLG.childControlWidth = true;
            utiHLG.childControlHeight = true;
            upTag.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            TMP_Text utTxt = CreateTMP(upTag.transform, "Label", "UPCYCLE", 10, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center);
            utTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Dark-backed Shop Color Pill
            GameObject pillWrap = CreateUIObject("ShopPillRow", card.transform);
            HorizontalLayoutGroup pwHLG = pillWrap.AddComponent<HorizontalLayoutGroup>();
            pwHLG.childControlWidth = true;
            pwHLG.childControlHeight = true;
            pwHLG.childForceExpandWidth = false;

            GameObject pill = CreateUIObject("ShopPill", pillWrap.transform);
            Image pillBg = pill.AddComponent<Image>();
            ApplySliced(pillBg, sprCardSubtle, ColSurface2);
            HorizontalLayoutGroup pHLG = pill.AddComponent<HorizontalLayoutGroup>();
            pHLG.padding = new RectOffset(8, 10, 4, 4);
            pHLG.spacing = 6f;
            pHLG.childAlignment = TextAnchor.MiddleLeft;
            pHLG.childControlWidth = true;
            pHLG.childControlHeight = true;
            pill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject dotObj = CreateUIObject("ShopDot", pill.transform);
            Image dotImg = dotObj.AddComponent<Image>();
            dotImg.sprite = sprKnob;
            dotImg.color = ColPhosphor;
            dotImg.raycastTarget = false;
            AddLE(dotObj, minW: 8f, prefW: 8f, minH: 8f, prefH: 8f);

            TMP_Text shopTxt = CreateTMP(pill.transform, "ShopPillText", "Shop Name", 11, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            shopTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Dirt %
            TMP_Text dirtTxt = CreateTMP(card.transform, "DirtText", "Dirt: 50%", 11, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);

            // Description (2 lines max, clean)
            TMP_Text descTxt = CreateTMP(card.transform, "DetailsText", "Electronic item needing repair.", 12, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.TopLeft);

            // Dedicated Upcycle Bonus Box (separate VerticalLayoutGroup child — ZERO OVERLAP!)
            GameObject upBox = CreateUIObject("UpcycleBonusBox", card.transform);
            ApplySliced(upBox.AddComponent<Image>(), sprCardSubtle, ColAmberBg);
            HorizontalLayoutGroup ubHLG = upBox.AddComponent<HorizontalLayoutGroup>();
            ubHLG.padding = new RectOffset(9, 9, 7, 7);
            ubHLG.childControlWidth = true;
            ubHLG.childControlHeight = true;
            TMP_Text upBoxTxt = CreateTMP(upBox.transform, "UpcycleBonusText", "Deliver at 95%+ A+ Quality for bonus Cash & EP", 11, FontStyles.Normal, ColAmber, TextAlignmentOptions.Left);

            // Flexible spacer so Accept button always sits neatly at the bottom
            GameObject spacer = CreateUIObject("Spacer", card.transform);
            AddLE(spacer, flexH: 1f);

            // Full-width Accept button
            GameObject accObj = CreateUIObject("Btn_Accept", card.transform);
            ApplySliced(accObj.AddComponent<Image>(), sprBtnPrimary, Color.white);
            Button accBtn = accObj.AddComponent<Button>();
            ConfigureHover(accBtn);
            AddLE(accObj, minH: 36f, prefH: 36f);
            TMP_Text accLbl = CreateTMP(accObj.transform, "AcceptLabel", "Accept", 14, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
            StretchFull(accLbl.rectTransform);

            entries[i] = new JobQueueUIController.JobUIEntry
            {
                titleText = nameTxt,
                payText = payTxt,
                upcycleTag = upTagWrap,
                shopPillBackground = pillBg,
                shopPillDot = dotImg,
                shopPillText = shopTxt,
                dirtText = dirtTxt,
                detailsText = descTxt,
                upcycleBonusBox = upBox,
                upcycleBonusText = upBoxTxt,
                acceptButton = accBtn,
                acceptButtonLabel = accLbl
            };
        }

        Undo.RecordObject(jobUI, "Wire JobQueueUIController");
        jobUI.clipboardPanel = panel;
        jobUI.activeJobBar = activeBar;
        jobUI.activeJobBarText = activeBarTxt;
        jobUI.abortJobButton = abortBtn;
        jobUI.selectPromptHeader = selectPrompt.gameObject;
        jobUI.jobEntries = entries;
        EditorUtility.SetDirty(jobUI);

        return panel;
    }

    // ==================== 3. ONLINE SHOP PANEL (2-Column Grid + Sliced Part Icons) ====================
    private static GameObject BuildOnlineShopPanel(Transform parent, ShopUIController shopUI)
    {
        GameObject panel = CreateAppPanel("Panel_OnlineShop", parent);

        GameObject grid = CreateUIObject("ShopGrid", panel.transform);
        GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.spacing = new Vector2(10f, 10f);
        glg.cellSize = new Vector2(362f, 68f);
        AddLE(grid, flexH: 1f);

        // Preserve existing shopItems (partID, price, physicalPrefab) or create 8 defaults if empty
        string[] defaultIds = { "NewCircuitBoard", "Battery9V", "TunerPCB", "SpeakerDriver", "AudioJack", "Tape_DriveMotor", "HeatingCoil", "SpringLatch" };
        int[] defaultPrices = { 25, 15, 30, 20, 15, 20, 20, 20 };

        ShopItemEntry[] existing = shopUI.shopItems;
        int count = (existing != null && existing.Length > 0) ? existing.Length : defaultIds.Length;
        ShopItemEntry[] updated = new ShopItemEntry[count];

        for (int i = 0; i < count; i++)
        {
            ShopItemEntry src = (existing != null && i < existing.Length && existing[i] != null)
                ? existing[i]
                : new ShopItemEntry { partID = defaultIds[i % defaultIds.Length], price = defaultPrices[i % defaultPrices.Length] };

            Sprite icon = src.partIcon != null ? src.partIcon : MatchPartIcon(src.partID);
            string displayName = ShopUIController.GetDisplayPartName(src.partID, src.displayNameOverride);

            GameObject row = CreateUIObject($"PartRow_{i + 1}", grid.transform);
            ApplySliced(row.AddComponent<Image>(), sprCardSubtle, Color.white);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 8, 8);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            // Icon Box (40x40)
            GameObject iconBox = CreateUIObject("IconBox", row.transform);
            ApplySliced(iconBox.AddComponent<Image>(), sprCardSubtle, ColCrtVoid);
            AddLE(iconBox, minW: 42f, prefW: 42f, minH: 42f, prefH: 42f);

            GameObject iconImgObj = CreateUIObject("IconImage", iconBox.transform);
            StretchFull(iconImgObj.GetComponent<RectTransform>(), 3f);
            Image iconImg = iconImgObj.AddComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // Name + Unit Price
            GameObject infoCol = CreateUIObject("InfoCol", row.transform);
            VerticalLayoutGroup ivlg = infoCol.AddComponent<VerticalLayoutGroup>();
            ivlg.spacing = 2f;
            ivlg.childAlignment = TextAnchor.MiddleLeft;
            ivlg.childControlWidth = true;
            ivlg.childControlHeight = true;
            AddLE(infoCol, flexW: 1f);

            TMP_Text nameTxt = CreateTMP(infoCol.transform, "NameText", displayName, 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_Text unitTxt = CreateTMP(infoCol.transform, "UnitPriceText", $"${src.price} each", 11, FontStyles.Normal, ColAmber, TextAlignmentOptions.Left);

            // Stepper: [-] Qty [+] + Buy ($XX)
            Button minusBtn = CreateSquareStepButton(row.transform, "MinusButton", "-");
            TMP_Text qtyTxt = CreateTMP(row.transform, "QuantityText", "1", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            AddLE(qtyTxt.gameObject, minW: 20f, prefW: 20f);
            Button plusBtn = CreateSquareStepButton(row.transform, "PlusButton", "+");

            GameObject buyObj = CreateUIObject("BuyButton", row.transform);
            ApplySliced(buyObj.AddComponent<Image>(), sprBtnPrimary, Color.white);
            Button buyBtn = buyObj.AddComponent<Button>();
            ConfigureHover(buyBtn);
            AddLE(buyObj, minW: 54f, prefW: 54f, minH: 30f, prefH: 30f);
            TMP_Text buyLbl = CreateTMP(buyObj.transform, "BuyLabel", $"${src.price}", 12, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
            StretchFull(buyLbl.rectTransform);

            src.partIcon = icon;
            src.iconImage = iconImg;
            src.nameText = nameTxt;
            src.unitPriceText = unitTxt;
            src.minusButton = minusBtn;
            src.quantityText = qtyTxt;
            src.plusButton = plusBtn;
            src.buyButton = buyBtn;
            src.buyButtonLabel = buyLbl;
            src.priceText = null;
            updated[i] = src;
        }

        Undo.RecordObject(shopUI, "Wire ShopUIController");
        shopUI.shopPanel = panel;
        shopUI.shopItems = updated;
        shopUI.closeShopButton = null; // Exit lives in persistent TopBar
        shopUI.showQuantityXPrefix = false;
        EditorUtility.SetDirty(shopUI);

        return panel;
    }

    // ==================== 4. UPGRADES PANEL (2-Column Grid + UpgradeCard Prefab) ====================
    private static GameObject BuildUpgradesPanel(Transform parent, UpgradesUIController upgradesUI)
    {
        GameObject cardPrefab = EnsureUpgradeCardPrefab();

        GameObject panel = CreateAppPanel("Panel_Upgrades", parent);

        GameObject grid = CreateUIObject("UpgradesGrid", panel.transform);
        GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.spacing = new Vector2(10f, 10f);
        glg.cellSize = new Vector2(362f, 122f);
        AddLE(grid, flexH: 1f);

        Undo.RecordObject(upgradesUI, "Wire UpgradesUIController");
        upgradesUI.upgradesPanel = panel;
        upgradesUI.manualRows.Clear();
        upgradesUI.listContainer = grid.transform;
        upgradesUI.upgradeCardPrefab = cardPrefab;
        upgradesUI.closeButton = null;
        EditorUtility.SetDirty(upgradesUI);

        return panel;
    }

    private static GameObject EnsureUpgradeCardPrefab()
    {
        const string folder = "Assets/Prefabs/UI";
        const string path = folder + "/UpgradeCard.prefab";
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");

        GameObject card = new GameObject("UpgradeCard", typeof(RectTransform));
        ApplySliced(card.AddComponent<Image>(), sprCardSubtle, Color.white);
        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(12, 12, 10, 10);
        vlg.spacing = 6f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        GameObject head = CreateUIObject("Header", card.transform);
        HorizontalLayoutGroup hlg = head.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        TMP_Text title = CreateTMP(head.transform, "Title", "Upgrade Name", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(title.gameObject, flexW: 1f);

        GameObject tagObj = CreateUIObject("LevelTag", head.transform);
        ApplySliced(tagObj.AddComponent<Image>(), sprCardSubtle, ColAmberBg);
        HorizontalLayoutGroup tHLG = tagObj.AddComponent<HorizontalLayoutGroup>();
        tHLG.padding = new RectOffset(7, 7, 2, 2);
        tHLG.childControlWidth = true;
        tHLG.childControlHeight = true;
        tagObj.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        TMP_Text tagTxt = CreateTMP(tagObj.transform, "LevelTagText", "Lvl 2", 11, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center);
        tagTxt.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_Text desc = CreateTMP(card.transform, "Desc", "Upgrade description goes here.", 11.5f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.TopLeft);
        AddLE(desc.gameObject, flexH: 1f);

        GameObject buyObj = CreateUIObject("BuyButton", card.transform);
        ApplySliced(buyObj.AddComponent<Image>(), sprBtnSecondary, Color.white);
        Button buyBtn = buyObj.AddComponent<Button>();
        ConfigureHover(buyBtn);
        buyObj.AddComponent<CanvasGroup>();
        AddLE(buyObj, minH: 28f, prefH: 28f);
        TMP_Text buyLbl = CreateTMP(buyObj.transform, "Label", "Requires Lvl 2", 12, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
        StretchFull(buyLbl.rectTransform);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(card, path);
        UnityEngine.Object.DestroyImmediate(card);
        return saved;
    }

    // ==================== 5. ECO MILESTONES PANEL (4-Stat KPI Bar + 6 Progress Rows) ====================
    private static GameObject BuildEcoMilestonesPanel(Transform parent, EcoMilestonesUIController ecoUI)
    {
        GameObject panel = CreateAppPanel("Panel_EcoMilestones", parent);

        // Top 4-Stat KPI Bar
        GameObject kpiBar = CreateUIObject("EcoKPIBar", panel.transform);
        HorizontalLayoutGroup kHLG = kpiBar.AddComponent<HorizontalLayoutGroup>();
        kHLG.spacing = 10f;
        kHLG.childControlWidth = true;
        kHLG.childControlHeight = true;
        kHLG.childForceExpandWidth = true;
        kHLG.childForceExpandHeight = true;
        AddLE(kpiBar, minH: 54f, prefH: 54f);

        TMP_Text kEWaste = CreateKpiBox(kpiBar.transform, "E-Waste",   "0.0 kg",  ColCyan);
        TMP_Text kCarbon = CreateKpiBox(kpiBar.transform, "CO2 Saved", "0.0 kg",  ColCyan);
        TMP_Text kLife   = CreateKpiBox(kpiBar.transform, "Lifespan",  "+0.0 yrs", ColCyan);
        TMP_Text kBadges = CreateKpiBox(kpiBar.transform, "Badges",    "0 / 6",   ColPhosphor);

        // 6 Horizontal Milestone Rows
        GameObject list = CreateUIObject("MilestoneList", panel.transform);
        VerticalLayoutGroup lVLG = list.AddComponent<VerticalLayoutGroup>();
        lVLG.spacing = 7f;
        lVLG.childControlWidth = true;
        lVLG.childControlHeight = true;
        lVLG.childForceExpandWidth = true;
        lVLG.childForceExpandHeight = true;
        AddLE(list, flexH: 1f);

        string[] badgeIcons = {
            "icon_eco_landfill_save", "icon_eco_salvage_specialist", "icon_eco_carbon_cutter",
            "icon_eco_second_life", "icon_eco_circular_champion", "icon_eco_sustainability_master"
        };

        EcoMilestonesUIController.MilestoneUIEntry[] entries = new EcoMilestonesUIController.MilestoneUIEntry[6];
        for (int i = 0; i < 6; i++)
        {
            GameObject row = CreateUIObject($"MilestoneRow_{i + 1}", list.transform);
            ApplySliced(row.AddComponent<Image>(), sprCardSubtle, Color.white);
            HorizontalLayoutGroup rHLG = row.AddComponent<HorizontalLayoutGroup>();
            rHLG.padding = new RectOffset(10, 10, 7, 7);
            rHLG.spacing = 10f;
            rHLG.childAlignment = TextAnchor.MiddleLeft;
            rHLG.childControlWidth = true;
            rHLG.childControlHeight = true;
            rHLG.childForceExpandWidth = false;

            // Badge Icon (34x34)
            GameObject iconBox = CreateUIObject("BadgeBox", row.transform);
            ApplySliced(iconBox.AddComponent<Image>(), sprCardSubtle, ColCrtVoid);
            AddLE(iconBox, minW: 36f, prefW: 36f, minH: 36f, prefH: 36f);
            GameObject iconObj = CreateUIObject("BadgeIcon", iconBox.transform);
            StretchFull(iconObj.GetComponent<RectTransform>(), 2f);
            Image badgeImg = iconObj.AddComponent<Image>();
            badgeImg.sprite = FindSprite(badgeIcons[i]);
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;

            // Middle Column: Title + Progress Counter + Filled Bar
            GameObject mid = CreateUIObject("MidCol", row.transform);
            VerticalLayoutGroup mVLG = mid.AddComponent<VerticalLayoutGroup>();
            mVLG.spacing = 5f;
            mVLG.childAlignment = TextAnchor.MiddleLeft;
            mVLG.childControlWidth = true;
            mVLG.childControlHeight = true;
            mVLG.childForceExpandWidth = true;
            AddLE(mid, flexW: 1f);

            GameObject topTxtRow = CreateUIObject("TitleProgressRow", mid.transform);
            HorizontalLayoutGroup tpHLG = topTxtRow.AddComponent<HorizontalLayoutGroup>();
            tpHLG.spacing = 8f;
            tpHLG.childControlWidth = true;
            tpHLG.childControlHeight = true;
            tpHLG.childForceExpandWidth = false;

            TMP_Text titleTxt = CreateTMP(topTxtRow.transform, "Title", $"Milestone {i + 1}", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            AddLE(titleTxt.gameObject, flexW: 1f);
            TMP_Text progTxt = CreateTMP(topTxtRow.transform, "Progress", "0 / 10", 11, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Right);

            GameObject track = CreateUIObject("ProgressTrack", mid.transform);
            ApplySliced(track.AddComponent<Image>(), sprCardSubtle, ColSurface2);
            AddLE(track, minH: 7f, prefH: 7f);
            GameObject fill = CreateUIObject("ProgressFill", track.transform);
            StretchFull(fill.GetComponent<RectTransform>(), 1f);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.sprite = sprWhite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;
            fillImg.color = ColCyan;
            fillImg.raycastTarget = false;

            // Reward
            TMP_Text rewardTxt = CreateTMP(row.transform, "Reward", "+$40 · +50 XP", 11.5f, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);
            AddLE(rewardTxt.gameObject, minW: 118f, prefW: 118f);

            // Claim / Status Button
            GameObject claimObj = CreateUIObject("ClaimButton", row.transform);
            ApplySliced(claimObj.AddComponent<Image>(), sprBtnSecondary, Color.white);
            Button claimBtn = claimObj.AddComponent<Button>();
            ConfigureHover(claimBtn);
            AddLE(claimObj, minW: 108f, prefW: 108f, minH: 28f, prefH: 28f);
            TMP_Text claimLbl = CreateTMP(claimObj.transform, "ClaimLabel", "In Progress", 11, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            claimLbl.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFull(claimLbl.rectTransform);

            entries[i] = new EcoMilestonesUIController.MilestoneUIEntry
            {
                titleText = titleTxt,
                progressText = progTxt,
                progressBarFill = fillImg,
                rewardText = rewardTxt,
                badgeLogoImage = badgeImg,
                claimButton = claimBtn,
                claimButtonLabel = claimLbl
            };
        }

        Undo.RecordObject(ecoUI, "Wire EcoMilestonesUIController");
        ecoUI.milestonesPanel = panel;
        ecoUI.kpiEWasteText = kEWaste;
        ecoUI.kpiCarbonText = kCarbon;
        ecoUI.kpiLifespanText = kLife;
        ecoUI.kpiBadgesText = kBadges;
        ecoUI.milestoneEntries = entries;
        EditorUtility.SetDirty(ecoUI);

        return panel;
    }

    private static TMP_Text CreateKpiBox(Transform parent, string label, string val, Color valColor)
    {
        GameObject box = CreateUIObject($"KPI_{label}", parent);
        ApplySliced(box.AddComponent<Image>(), sprCardSubtle, Color.white);
        VerticalLayoutGroup vlg = box.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 7, 7);
        vlg.spacing = 2f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        CreateTMP(box.transform, "K", label, 10.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
        return CreateTMP(box.transform, "V", val, 15, FontStyles.Bold, valColor, TextAlignmentOptions.Left);
    }

    // ==================== 6. WORKSHOP DECOR PANEL (3x2 Visual Card Grid) ====================
    private static GameObject BuildWorkshopDecorPanel(Transform parent, WorkshopCustomizationUIController decorUI)
    {
        GameObject panel = CreateAppPanel("Panel_WorkshopDecor", parent);

        GameObject headerRow = CreateUIObject("DecorHeader", panel.transform);
        HorizontalLayoutGroup hHLG = headerRow.AddComponent<HorizontalLayoutGroup>();
        hHLG.childControlWidth = true;
        hHLG.childControlHeight = true;
        hHLG.childForceExpandWidth = false;

        TMP_Text sub = CreateTMP(headerRow.transform, "Sub", "Unlock workshop items with Eco-Points", 13, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        AddLE(sub.gameObject, flexW: 1f);
        TMP_Text epBalance = CreateTMP(headerRow.transform, "EcoPointsBalance", "Available: <color=#4DF0FF><b>0 EP</b></color>", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Right);

        GameObject grid = CreateUIObject("DecorGrid", panel.transform);
        GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 3;
        glg.spacing = new Vector2(12f, 12f);
        glg.cellSize = new Vector2(236f, 232f);
        AddLE(grid, flexH: 1f);

        string[] decorIcons = {
            "icon_decor_potted_plant", "icon_decor_eco_poster", "icon_decor_desk_lamp",
            "icon_decor_workshop_rug", "icon_decor_neon_sign", "icon_decor_vintage_radio"
        };

        WorkshopCustomizationUIController.DecorUIEntry[] entries = new WorkshopCustomizationUIController.DecorUIEntry[6];
        for (int i = 0; i < 6; i++)
        {
            GameObject card = CreateUIObject($"DecorCard_{i + 1}", grid.transform);
            ApplySliced(card.AddComponent<Image>(), sprCardSubtle, Color.white);
            VerticalLayoutGroup cVLG = card.AddComponent<VerticalLayoutGroup>();
            cVLG.padding = new RectOffset(12, 12, 12, 12);
            cVLG.spacing = 10f;
            cVLG.childControlWidth = true;
            cVLG.childControlHeight = true;
            cVLG.childForceExpandWidth = true;
            cVLG.childForceExpandHeight = false;

            // Preview Well
            GameObject well = CreateUIObject("PreviewBox", card.transform);
            ApplySliced(well.AddComponent<Image>(), sprCardSubtle, ColCrtVoid);
            AddLE(well, flexH: 1f, minH: 96f);

            GameObject prevObj = CreateUIObject("PreviewImage", well.transform);
            StretchFull(prevObj.GetComponent<RectTransform>(), 8f);
            Image prevImg = prevObj.AddComponent<Image>();
            prevImg.sprite = FindSprite(decorIcons[i]);
            prevImg.preserveAspect = true;
            prevImg.raycastTarget = false;

            TMP_Text nameTxt = CreateTMP(card.transform, "NameText", $"Decor Item {i + 1}", 13, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Full-width single-line Unlock (XX EP) Button
            GameObject actObj = CreateUIObject("ActionButton", card.transform);
            ApplySliced(actObj.AddComponent<Image>(), sprBtnPrimary, Color.white);
            Button actBtn = actObj.AddComponent<Button>();
            ConfigureHover(actBtn);
            actObj.AddComponent<CanvasGroup>();
            AddLE(actObj, minH: 34f, prefH: 34f);

            TMP_Text actLbl = CreateTMP(actObj.transform, "ActionLabel", "Unlock (50 EP)", 12, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
            actLbl.textWrappingMode = TextWrappingModes.NoWrap;
            actLbl.enableAutoSizing = true;
            actLbl.fontSizeMin = 10f;
            actLbl.fontSizeMax = 12.5f;
            StretchFull(actLbl.rectTransform, 6f);

            entries[i] = new WorkshopCustomizationUIController.DecorUIEntry
            {
                nameText = nameTxt,
                statusOrCostText = null,
                previewImage = prevImg,
                actionButton = actBtn,
                actionButtonLabel = actLbl
            };
        }

        Undo.RecordObject(decorUI, "Wire WorkshopCustomizationUIController");
        decorUI.customizationPanel = panel;
        decorUI.ecoPointsBalanceText = epBalance;
        decorUI.decorEntries = entries;
        EditorUtility.SetDirty(decorUI);

        return panel;
    }

    // ==================== AUTO-ASSIGN SCENE ICONS ====================
    private static void AutoAssignSceneIcons()
    {
        EcoLedgerManager eco = UnityEngine.Object.FindFirstObjectByType<EcoLedgerManager>(FindObjectsInactive.Include);
        if (eco != null && eco.milestones != null)
        {
            string[] ecoSprites = {
                "icon_eco_landfill_save", "icon_eco_salvage_specialist", "icon_eco_carbon_cutter",
                "icon_eco_second_life", "icon_eco_circular_champion", "icon_eco_sustainability_master"
            };
            Undo.RecordObject(eco, "Assign Eco Badge Icons");
            for (int i = 0; i < eco.milestones.Count && i < ecoSprites.Length; i++)
            {
                var m = eco.milestones[i];
                if (m.badgeLogo == null)
                {
                    m.badgeLogo = FindSprite(ecoSprites[i]);
                    eco.milestones[i] = m;
                }
            }
            EditorUtility.SetDirty(eco);
        }

        WorkshopCustomizationManager cust = UnityEngine.Object.FindFirstObjectByType<WorkshopCustomizationManager>(FindObjectsInactive.Include);
        if (cust != null && cust.decorCatalog != null)
        {
            string[] decorSprites = {
                "icon_decor_potted_plant", "icon_decor_eco_poster", "icon_decor_desk_lamp",
                "icon_decor_workshop_rug", "icon_decor_neon_sign", "icon_decor_vintage_radio"
            };
            Undo.RecordObject(cust, "Assign Workshop Decor Icons");
            for (int i = 0; i < cust.decorCatalog.Count && i < decorSprites.Length; i++)
            {
                var d = cust.decorCatalog[i];
                if (d.previewIcon == null)
                {
                    d.previewIcon = FindSprite(decorSprites[i]);
                    cust.decorCatalog[i] = d;
                }
            }
            EditorUtility.SetDirty(cust);
        }
    }

    private static Sprite MatchPartIcon(string partID)
    {
        if (string.IsNullOrEmpty(partID)) return FindSprite("icon_part_circuit_board");
        string p = partID.ToLowerInvariant();
        if (p.Contains("battery")) return FindSprite("icon_part_battery_9v");
        if (p.Contains("tuner"))   return FindSprite("icon_part_tuner_pcb");
        if (p.Contains("speaker")) return FindSprite("icon_part_speaker_driver");
        if (p.Contains("jack") || p.Contains("audio")) return FindSprite("icon_part_audio_jack");
        if (p.Contains("motor") || p.Contains("tape")) return FindSprite("icon_part_tape_motor");
        if (p.Contains("coil") || p.Contains("heat"))  return FindSprite("icon_part_heating_coil");
        if (p.Contains("latch") || p.Contains("spring")) return FindSprite("icon_part_spring_latch");
        return FindSprite("icon_part_circuit_board");
    }

    // ==================== HELPERS ====================
    private static GameObject CreateAppPanel(string name, Transform parent)
    {
        GameObject panel = CreateUIObject(name, parent);
        StretchFull(panel.GetComponent<RectTransform>());
        VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 14, 14);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return panel;
    }

    private static Button CreateSidebarButton(Transform parent, string name, string label, out GameObject readyDot, bool addReadyDot = false, bool isDefaultActive = false)
    {
        readyDot = null;
        GameObject obj = CreateUIObject(name, parent);
        Image bg = obj.AddComponent<Image>();
        ApplySliced(bg, sprCardSubtle, isDefaultActive ? new Color(0.3608f, 1f, 0.5412f, 0.22f) : Color.clear);
        Button btn = obj.AddComponent<Button>();

        HorizontalLayoutGroup hlg = obj.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(12, 10, 9, 9);
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        AddLE(obj, minH: 38f, prefH: 38f, flexH: 0f);

        TMP_Text txt = CreateTMP(obj.transform, "Label", label, 13, FontStyles.Bold, isDefaultActive ? ColPhosphor : ColTextSecondary, TextAlignmentOptions.Left);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        AddLE(txt.gameObject, flexW: 1f);

        if (addReadyDot)
        {
            readyDot = CreateUIObject("ReadyBadge", obj.transform);
            Image dot = readyDot.AddComponent<Image>();
            dot.sprite = sprKnob;
            dot.color = ColAmber;
            dot.raycastTarget = false;
            AddLE(readyDot, minW: 8f, prefW: 8f, minH: 8f, prefH: 8f);
            readyDot.SetActive(false);
        }
        return btn;
    }

    private static Button CreateSquareStepButton(Transform parent, string name, string sym)
    {
        GameObject obj = CreateUIObject(name, parent);
        ApplySliced(obj.AddComponent<Image>(), sprCardSubtle, ColSurface2);
        Button btn = obj.AddComponent<Button>();
        ConfigureHover(btn);
        AddLE(obj, minW: 26f, prefW: 26f, minH: 26f, prefH: 26f);
        TMP_Text t = CreateTMP(obj.transform, "Label", sym, 15, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
        StretchFull(t.rectTransform);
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
        TMP_Text t = CreateTMP(obj.transform, "Label", label, 12, FontStyles.Bold, textCol, TextAlignmentOptions.Center);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return btn;
    }

    private static void ArchiveLegacyChildren(Transform canvasT, string newRootName, string backupName)
    {
        Transform prev = canvasT.Find(newRootName);
        if (prev != null) Undo.DestroyObjectImmediate(prev.gameObject);

        Transform backup = canvasT.Find(backupName);
        if (backup == null && canvasT.childCount > 0)
        {
            GameObject bObj = new GameObject(backupName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(bObj, "Create Legacy Backup");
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
                Undo.SetTransformParent(c, backup, "Archive Legacy Comp Monitor UI");
            }
            backup.gameObject.SetActive(false);
        }
    }

    private static GameObject FindCanvasInRoot(Transform root, string targetName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == targetName) return t.gameObject;
        return null;
    }

    private static T GetOrAddOnRoot<T>(GameObject rootObj) where T : Component
    {
        T existing = rootObj.GetComponent<T>();
        return existing != null ? existing : Undo.AddComponent<T>(rootObj);
    }

    private static T FindCompInChildrenExcludingRoot<T>(GameObject rootObj) where T : Component
    {
        foreach (T c in rootObj.GetComponentsInChildren<T>(true))
        {
            if (c.gameObject != rootObj) return c;
        }
        return null;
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
        go.layer = 5; // UI layer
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
        sprFrameGreen   = FindSprite("ui_frame_green");
        sprCardSubtle   = FindSprite("ui_card_subtle");
        sprBtnPrimary   = FindSprite("ui_btn_primary");
        sprBtnSecondary = FindSprite("ui_btn_secondary");
        sprBtnHover     = FindSprite("ui_btn_hover");
        sprBtnDanger    = FindSprite("ui_btn_danger");
        sprKeycap       = FindSprite("ui_keycap");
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
            if (Path.GetFileNameWithoutExtension(path).Equals(spriteName, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }
}
#endif
