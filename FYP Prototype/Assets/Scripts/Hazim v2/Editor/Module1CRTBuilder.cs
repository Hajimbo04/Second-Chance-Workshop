#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// One-click Unity Editor builder for Module 1 (Main Menu CRT).
/// Run via: Tools -> Second Chance UI -> Build Module 1 (Main Menu CRT)
/// Non-destructive: moves existing CRT Canvas children into an inactive backup folder,
/// preserves MainMenuController + MainMenuAudioBridge + SceneLoadingUI, and wires all fields.
/// </summary>
public static class Module1CRTBuilder
{
    // Design Tokens (styles.css & module1.css)
    private static readonly Color ColCrtVoid       = Hex("#06120A");
    private static readonly Color ColSurface1      = Hex("#0B1F12");
    private static readonly Color ColSurface2      = Hex("#102C1A");
    private static readonly Color ColPhosphor      = Hex("#5CFF8A");
    private static readonly Color ColAmber         = Hex("#FFB84D");
    private static readonly Color ColAmberBg       = new Color(1f, 0.7216f, 0.302f, 0.14f);
    private static readonly Color ColCrimson       = Hex("#FF4D5A");
    private static readonly Color ColTextPrimary   = Hex("#E8FFF0");
    private static readonly Color ColTextSecondary = Hex("#A8D4B5");
    private static readonly Color ColTextMuted     = Hex("#679175");
    private static readonly Color ColBorderSubtle  = new Color(0.3608f, 1f, 0.5412f, 0.24f);
    private static readonly Color ColGreenTagBg    = new Color(0.3608f, 1f, 0.5412f, 0.16f);

    private static TMP_FontAsset monoFont;
    private static Sprite sprFrameGreen, sprCardSubtle, sprBtnPrimary, sprBtnSecondary, sprBtnHover, sprBtnDanger, sprKeycap, sprScanlines;
    private static float uiScale = 1f;

    [MenuItem("Tools/Second Chance UI/Build Module 1 (Main Menu CRT)")]
    public static void BuildModule1CRT()
    {
        // 1. Locate "CRT Canvas"
        GameObject canvasObj = GameObject.Find("CRT Canvas");
        if (canvasObj == null && Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<Canvas>() != null)
        {
            canvasObj = Selection.activeGameObject;
        }
        if (canvasObj == null)
        {
            MainMenuController existingMenu = Object.FindFirstObjectByType<MainMenuController>();
            if (existingMenu != null)
            {
                Canvas c = existingMenu.GetComponentInParent<Canvas>();
                if (c != null) canvasObj = c.gameObject;
            }
        }

        if (canvasObj == null)
        {
            EditorUtility.DisplayDialog("CRT Canvas Not Found",
                "Could not find a GameObject named 'CRT Canvas' in the open scene.\n\nPlease open Main_Menu (or select your CRT Canvas) and try again.",
                "OK");
            return;
        }

        LoadAssets();

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        float canvasW = canvasRect != null && canvasRect.rect.width > 0.01f ? canvasRect.rect.width : 900f;
        float canvasH = canvasRect != null && canvasRect.rect.height > 0.01f ? canvasRect.rect.height : 620f;
        const float virtualW = 640f;
        const float virtualH = 480f;
        // Build at classic 4:3 640x480 virtual pixels so text stays large & crisp through retro/pixel shaders
        uiScale = 1f;

        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Module 1 Main Menu CRT");

        // 2. Locate or preserve MainMenuController & SceneLoadingUI
        MainMenuController menuCtrl = canvasObj.GetComponent<MainMenuController>();
        if (menuCtrl == null) menuCtrl = Object.FindFirstObjectByType<MainMenuController>();
        if (menuCtrl == null) menuCtrl = Undo.AddComponent<MainMenuController>(canvasObj);

        SceneLoadingUI loadingUI = canvasObj.GetComponent<SceneLoadingUI>();
        if (loadingUI == null) loadingUI = Object.FindFirstObjectByType<SceneLoadingUI>(FindObjectsInactive.Include);
        if (loadingUI == null) loadingUI = Undo.AddComponent<SceneLoadingUI>(canvasObj);

        // Read existing scene names from MainMenuController before rewiring
        SerializedObject menuSO = new SerializedObject(menuCtrl);
        string level1Scene = menuSO.FindProperty("level1SceneName")?.stringValue;
        string level2Scene = menuSO.FindProperty("level2SceneName")?.stringValue;
        if (string.IsNullOrEmpty(level1Scene)) level1Scene = "Proto_v4";
        if (string.IsNullOrEmpty(level2Scene)) level2Scene = "Proto_v4 1";

        // 3. Remove previous CRT_Root if re-running, and safely archive legacy children
        Transform oldRoot = canvasObj.transform.Find("CRT_Root");
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot.gameObject);
        }

        Transform backup = canvasObj.transform.Find("_LegacyCRT_Backup");
        if (backup == null && canvasObj.transform.childCount > 0)
        {
            GameObject backupObj = new GameObject("_LegacyCRT_Backup", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(backupObj, "Create Legacy Backup");
            backupObj.transform.SetParent(canvasObj.transform, false);
            backup = backupObj.transform;
            backupObj.SetActive(false);
        }

        if (backup != null)
        {
            for (int i = canvasObj.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = canvasObj.transform.GetChild(i);
                if (child == backup) continue;
                Undo.SetTransformParent(child, backup, "Archive Legacy UI");
            }
            backup.gameObject.SetActive(false);
        }

        // 4. Build CRT_Root at fixed 900x620 virtual resolution, scaled to fit CRT Canvas's exact world footprint
        GameObject crtRoot = CreateUIObject("CRT_Root", canvasObj.transform);
        RectTransform crtRect = crtRoot.GetComponent<RectTransform>();
        crtRect.anchorMin = new Vector2(0.5f, 0.5f);
        crtRect.anchorMax = new Vector2(0.5f, 0.5f);
        crtRect.pivot = new Vector2(0.5f, 0.5f);
        crtRect.anchoredPosition = Vector2.zero;
        crtRect.sizeDelta = new Vector2(virtualW, virtualH);
        float fitScale = Mathf.Min(canvasW / virtualW, canvasH / virtualH);
        crtRect.localScale = new Vector3(fitScale, fitScale, 1f);

        Image rootImg = crtRoot.AddComponent<Image>();
        ApplySliced(rootImg, sprFrameGreen, Color.white);
        crtRoot.AddComponent<RectMask2D>();

        // Optional subtle scanlines overlay (placed last after panels)
        GameObject panelMain = BuildMainPanel(crtRoot.transform,
            out Button btnContinue, out Button btnNewGame, out Button btnDaySelect,
            out Button btnLoad, out Button btnSettings, out Button btnExit,
            out TMP_Text bestDayText, out TMP_Text lastSaveMeta, out TMP_Text lastSaveCash);

        GameObject panelDaySelect = BuildDaySelectPanel(crtRoot.transform, level1Scene, level2Scene,
            out LevelSelectionController levelSelCtrl, out Button dayReturnBtn);

        GameObject panelLoadSave = BuildLoadSavePanel(crtRoot.transform,
            out TMP_Text slotCountText, out SaveSlotUIItem[] builtSlots, out Button loadReturnBtn);

        GameObject panelSettings = BuildSettingsPanel(crtRoot.transform,
            out AudioSettingsUI audioSettingsUI, out Button settingsReturnBtn);

        GameObject panelLoading = BuildLoadingPanel(crtRoot.transform,
            out TMP_Text loadStatusText, out TMP_Text loadPctText, out Image loadFillImg);

        GameObject panelConfirm = BuildConfirmationPanel(crtRoot.transform,
            out TMP_Text confirmPromptText, out Button confirmYesBtn, out Button confirmNoBtn);

        if (sprScanlines != null)
        {
            GameObject scanObj = CreateUIObject("ScanlineOverlay", crtRoot.transform);
            StretchFull(scanObj.GetComponent<RectTransform>(), 4f);
            Image scanImg = scanObj.AddComponent<Image>();
            scanImg.sprite = sprScanlines;
            scanImg.type = Image.Type.Tiled;
            scanImg.color = new Color(1f, 1f, 1f, 0.06f);
            scanImg.raycastTarget = false;
        }

        // 5. Wire MainMenuController via SerializedObject
        menuSO.Update();
        SetObj(menuSO, "mainPanel", panelMain);
        SetObj(menuSO, "loadSavePanel", panelLoadSave);
        SetObj(menuSO, "settingsPanel", panelSettings);
        SetObj(menuSO, "levelSelectionPanel", panelDaySelect);
        SetObj(menuSO, "confirmationPanel", panelConfirm);
        SetObj(menuSO, "confirmationPromptText", confirmPromptText);
        SetObj(menuSO, "confirmYesButton", confirmYesBtn);
        SetObj(menuSO, "confirmNoButton", confirmNoBtn);

        SetObj(menuSO, "continueButton", btnContinue);
        SetObj(menuSO, "newGameButton", btnNewGame);
        SetObj(menuSO, "playButton", btnDaySelect);
        SetObj(menuSO, "loadButton", btnLoad);
        SetObj(menuSO, "settingsButton", btnSettings);
        SetObj(menuSO, "exitButton", btnExit);

        SetObj(menuSO, "bestDayText", bestDayText);
        SetObj(menuSO, "lastSaveMetaText", lastSaveMeta);
        SetObj(menuSO, "lastSaveCashText", lastSaveCash);
        SetObj(menuSO, "levelSelectionController", levelSelCtrl);
        SetObj(menuSO, "levelSelectionReturnButton", dayReturnBtn);

        SetObj(menuSO, "slotCountText", slotCountText);
        SerializedProperty slotsProp = menuSO.FindProperty("saveSlots");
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
        SetObj(menuSO, "loadReturnButton", loadReturnBtn);
        SetObj(menuSO, "settingsReturnButton", settingsReturnBtn);
        SetObj(menuSO, "audioSettingsUI", audioSettingsUI);
        menuSO.ApplyModifiedProperties();

        // 6. Wire SceneLoadingUI
        Undo.RecordObject(loadingUI, "Wire SceneLoadingUI");
        loadingUI.loadingPanel = panelLoading;
        loadingUI.panelsToHide = new GameObject[] { panelMain, panelDaySelect, panelLoadSave, panelSettings, panelConfirm };
        loadingUI.progressFillImage = loadFillImg;
        loadingUI.progressSlider = null;
        loadingUI.loadingStatusText = loadStatusText;
        loadingUI.percentageText = loadPctText;
        EditorUtility.SetDirty(loadingUI);

        // Set default editor visibility (Main Screen visible, others hidden)
        panelMain.SetActive(true);
        panelDaySelect.SetActive(false);
        panelLoadSave.SetActive(false);
        panelSettings.SetActive(false);
        panelLoading.SetActive(false);
        panelConfirm.SetActive(false);

        Selection.activeGameObject = crtRoot;
        EditorSceneManager.MarkSceneDirty(canvasObj.scene);

        Debug.Log($"[Module1CRTBuilder] Successfully built Module 1 Main Menu CRT inside '{canvasObj.name}' (Canvas {canvasW:F1}x{canvasH:F1} -> CRT_Root {virtualW}x{virtualH} @ scale {fitScale:F4}). Old UI safely archived under '_LegacyCRT_Backup'.");
    }

    // ==================== PANEL 1: MAIN SCREEN ====================
    private static GameObject BuildMainPanel(
        Transform parent,
        out Button btnContinue, out Button btnNewGame, out Button btnDaySelect,
        out Button btnLoad, out Button btnSettings, out Button btnExit,
        out TMP_Text bestDayText, out TMP_Text lastSaveMeta, out TMP_Text lastSaveCash)
    {
        GameObject panel = CreateRootPanel("Panel_Main", parent);

        // Header (Plain title, no kicker/filler)
        CreateHeader(panel.transform, "SECOND CHANCE WORKSHOP", 26);

        // MainSplit (44% Left Nav | 56% Right Info)
        GameObject split = CreateUIObject("MainSplit", panel.transform);
        HorizontalLayoutGroup splitHLG = split.AddComponent<HorizontalLayoutGroup>();
        splitHLG.spacing = S(20);
        splitHLG.childControlWidth = true;
        splitHLG.childControlHeight = true;
        splitHLG.childForceExpandWidth = true;
        splitHLG.childForceExpandHeight = true;
        AddLE(split, flexH: 1f);

        // Left Column (44%)
        GameObject nav = CreateUIObject("MenuNav", split.transform);
        VerticalLayoutGroup navVLG = nav.AddComponent<VerticalLayoutGroup>();
        navVLG.spacing = S(8);
        navVLG.childAlignment = TextAnchor.MiddleLeft;
        navVLG.childControlWidth = true;
        navVLG.childControlHeight = true;
        navVLG.childForceExpandWidth = true;
        navVLG.childForceExpandHeight = false;
        AddLE(nav, flexW: 0.44f);

        btnContinue = CreateMenuButton(nav.transform, "Btn_Continue", "> Continue", sprBtnPrimary, ColCrtVoid, out _);
        btnContinue.gameObject.AddComponent<CanvasGroup>();
        btnNewGame = CreateMenuButton(nav.transform, "Btn_NewGame", "> New Game", sprBtnSecondary, ColTextPrimary, out _);
        btnDaySelect = CreateMenuButton(nav.transform, "Btn_DaySelect", "> Day Select", sprBtnSecondary, ColTextPrimary, out _);
        btnLoad = CreateMenuButton(nav.transform, "Btn_Load", "> Load", sprBtnSecondary, ColTextPrimary, out _);
        btnSettings = CreateMenuButton(nav.transform, "Btn_Settings", "> Settings", sprBtnSecondary, ColTextPrimary, out _);
        btnExit = CreateMenuButton(nav.transform, "Btn_Exit", "> Exit", sprBtnDanger, ColTextPrimary, out _);

        // Right Column (56%)
        GameObject side = CreateUIObject("SideCol", split.transform);
        VerticalLayoutGroup sideVLG = side.AddComponent<VerticalLayoutGroup>();
        sideVLG.spacing = S(12);
        sideVLG.childAlignment = TextAnchor.MiddleCenter;
        sideVLG.childControlWidth = true;
        sideVLG.childControlHeight = true;
        sideVLG.childForceExpandWidth = true;
        sideVLG.childForceExpandHeight = false;
        AddLE(side, flexW: 0.56f);

        // Best Day Card
        GameObject bestCard = CreateUIObject("BestDayCard", side.transform);
        ApplySliced(bestCard.AddComponent<Image>(), sprFrameGreen, Color.white);
        VerticalLayoutGroup bestVLG = bestCard.AddComponent<VerticalLayoutGroup>();
        bestVLG.padding = Pad(18, 18, 22, 22);
        bestVLG.spacing = S(10);
        bestVLG.childAlignment = TextAnchor.MiddleCenter;
        bestVLG.childControlWidth = true;
        bestVLG.childControlHeight = true;
        bestVLG.childForceExpandWidth = true;
        bestVLG.childForceExpandHeight = false;

        GameObject emblem = CreateUIObject("EmblemBox", bestCard.transform);
        ApplySliced(emblem.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        AddLE(emblem, minW: S(54), prefW: S(54), minH: S(54), prefH: S(54));
        TMP_Text emblemTxt = CreateTMP(emblem.transform, "Icon", "SCW", 16, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        StretchFull(emblemTxt.rectTransform);

        bestDayText = CreateTMP(bestCard.transform, "BestDayText", "Best Day: <color=#FFB84D>Day 1</color>", 17, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);

        // Last Save Box
        GameObject lastBox = CreateUIObject("LastSaveBox", side.transform);
        ApplySliced(lastBox.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        VerticalLayoutGroup lastVLG = lastBox.AddComponent<VerticalLayoutGroup>();
        lastVLG.padding = Pad(14, 14, 11, 11);
        lastVLG.spacing = S(6);
        lastVLG.childControlWidth = true;
        lastVLG.childControlHeight = true;
        lastVLG.childForceExpandWidth = true;
        lastVLG.childForceExpandHeight = false;

        CreateTMP(lastBox.transform, "LastSaveHeader", "Last Save", 12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);

        GameObject lastRow = CreateUIObject("LastSaveRow", lastBox.transform);
        HorizontalLayoutGroup lastRowHLG = lastRow.AddComponent<HorizontalLayoutGroup>();
        lastRowHLG.childControlWidth = true;
        lastRowHLG.childControlHeight = true;
        lastRowHLG.childForceExpandWidth = false;

        lastSaveMeta = CreateTMP(lastRow.transform, "LastSaveMeta", "Slot 1 · Day 1", 14, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);
        AddLE(lastSaveMeta.gameObject, flexW: 1f);
        lastSaveCash = CreateTMP(lastRow.transform, "LastSaveCash", "$0", 14, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

        // Footer
        GameObject footer = CreateFooter(panel.transform);
        CreateTMP(footer.transform, "FooterHint", "<color=#5CFF8A><b>[↑] [↓]</b></color> Move   ·   <color=#5CFF8A><b>[Enter]</b></color> Select", 12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);

        return panel;
    }

    // ==================== PANEL 2: DAY SELECT ====================
    private static GameObject BuildDaySelectPanel(
        Transform parent, string level1Scene, string level2Scene,
        out LevelSelectionController levelSelCtrl, out Button returnBtn)
    {
        GameObject panel = CreateRootPanel("Panel_DaySelect", parent);
        levelSelCtrl = panel.AddComponent<LevelSelectionController>();

        CreateHeader(panel.transform, "DAY SELECT", 22);

        GameObject cards = CreateUIObject("DayCards", panel.transform);
        VerticalLayoutGroup vlg = cards.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = S(12);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        AddLE(cards, flexH: 1f);

        Button playDay1 = CreateDayCard(cards.transform, "Card_Day1", "Day 1", "Tutorial", ColGreenTagBg, ColPhosphor,
            "Sort tools, fix power, build workshop PC", sprBtnPrimary, ColCrtVoid, out TMP_Text day1Lbl);

        Button playDay2 = CreateDayCard(cards.transform, "Card_Day2", "Day 2", "Endless", ColAmberBg, ColAmber,
            "Take jobs, repair items, deliver to shops", sprBtnSecondary, ColTextPrimary, out TMP_Text day2Lbl);
        playDay2.gameObject.AddComponent<CanvasGroup>();

        // High-Contrast Amber Best Day Banner
        GameObject banner = CreateUIObject("BestDayBanner", cards.transform);
        ApplySliced(banner.AddComponent<Image>(), sprCardSubtle, ColAmberBg);
        HorizontalLayoutGroup bHLG = banner.AddComponent<HorizontalLayoutGroup>();
        bHLG.padding = Pad(16, 16, 10, 10);
        bHLG.childControlWidth = true;
        bHLG.childControlHeight = true;
        bHLG.childForceExpandWidth = false;

        TMP_Text bLbl = CreateTMP(banner.transform, "Label", "Best Day", 14, FontStyles.Normal, ColAmber, TextAlignmentOptions.Left);
        AddLE(bLbl.gameObject, flexW: 1f);
        TMP_Text bestDayVal = CreateTMP(banner.transform, "BestDayValue", "Day 1", 14, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

        // Footer
        GameObject footer = CreateFooter(panel.transform);
        returnBtn = CreateFittedButton(footer.transform, "Btn_Return", "[ESC] Return", sprBtnSecondary, ColTextSecondary);

        // Wire LevelSelectionController
        SerializedObject lscSO = new SerializedObject(levelSelCtrl);
        SetObj(lscSO, "levelPanel", panel);
        SetObj(lscSO, "bestDayValueText", bestDayVal);

        SerializedProperty btnsProp = lscSO.FindProperty("levelButtons");
        btnsProp.arraySize = 2;

        SerializedProperty b0 = btnsProp.GetArrayElementAtIndex(0);
        b0.FindPropertyRelative("levelTitle").stringValue = "Play";
        b0.FindPropertyRelative("button").objectReferenceValue = playDay1;
        b0.FindPropertyRelative("sceneName").stringValue = level1Scene;
        b0.FindPropertyRelative("buttonLabel").objectReferenceValue = day1Lbl;
        b0.FindPropertyRelative("requireLevel1Complete").boolValue = false;

        SerializedProperty b1 = btnsProp.GetArrayElementAtIndex(1);
        b1.FindPropertyRelative("levelTitle").stringValue = "Play";
        b1.FindPropertyRelative("button").objectReferenceValue = playDay2;
        b1.FindPropertyRelative("sceneName").stringValue = level2Scene;
        b1.FindPropertyRelative("buttonLabel").objectReferenceValue = day2Lbl;
        b1.FindPropertyRelative("requireLevel1Complete").boolValue = true;
        b1.FindPropertyRelative("lockedSuffix").stringValue = " (Locked)";

        lscSO.ApplyModifiedProperties();

        return panel;
    }

    private static Button CreateDayCard(Transform parent, string name, string dayTitle, string tagText,
        Color tagBg, Color tagCol, string desc, Sprite btnSprite, Color btnTextCol, out TMP_Text playLabel)
    {
        GameObject card = CreateUIObject(name, parent);
        ApplySliced(card.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        HorizontalLayoutGroup hlg = card.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = Pad(16, 16, 14, 14);
        hlg.spacing = S(12);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject info = CreateUIObject("InfoCol", card.transform);
        VerticalLayoutGroup ivlg = info.AddComponent<VerticalLayoutGroup>();
        ivlg.spacing = S(5);
        ivlg.childControlWidth = true;
        ivlg.childControlHeight = true;
        ivlg.childForceExpandWidth = true;
        ivlg.childForceExpandHeight = false;
        AddLE(info, flexW: 1f);

        GameObject titleRow = CreateUIObject("TitleRow", info.transform);
        HorizontalLayoutGroup thlg = titleRow.AddComponent<HorizontalLayoutGroup>();
        thlg.spacing = S(8);
        thlg.childAlignment = TextAnchor.MiddleLeft;
        thlg.childControlWidth = true;
        thlg.childControlHeight = true;
        thlg.childForceExpandWidth = false;

        CreateTMP(titleRow.transform, "DayTitle", dayTitle, 17, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);

        GameObject tagObj = CreateUIObject("Tag", titleRow.transform);
        ApplySliced(tagObj.AddComponent<Image>(), sprCardSubtle, tagBg);
        HorizontalLayoutGroup tagHLG = tagObj.AddComponent<HorizontalLayoutGroup>();
        tagHLG.padding = Pad(8, 8, 3, 3);
        tagHLG.childControlWidth = true;
        tagHLG.childControlHeight = true;
        tagObj.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        TMP_Text tagTmp = CreateTMP(tagObj.transform, "TagText", tagText, 11, FontStyles.Bold, tagCol, TextAlignmentOptions.Center);
        tagTmp.textWrappingMode = TextWrappingModes.NoWrap;

        CreateTMP(info.transform, "Desc", desc, 13, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);

        Button playBtn = CreateFittedButton(card.transform, "Btn_Play", "Play", btnSprite, btnTextCol, 22, 10, out playLabel);
        return playBtn;
    }

    // ==================== PANEL 3: LOAD SAVE ====================
    private static GameObject BuildLoadSavePanel(
        Transform parent, out TMP_Text slotCountText, out SaveSlotUIItem[] slots, out Button returnBtn)
    {
        GameObject panel = CreateRootPanel("Panel_LoadSave", parent);

        // Header with 1 / 3 pill
        GameObject head = CreateHeaderRow(panel.transform, "LOAD SAVE", 22);
        GameObject pill = CreateUIObject("SlotCountPill", head.transform);
        ApplySliced(pill.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        HorizontalLayoutGroup pHLG = pill.AddComponent<HorizontalLayoutGroup>();
        pHLG.padding = Pad(12, 12, 5, 5);
        pHLG.childControlWidth = true;
        pHLG.childControlHeight = true;
        pill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        slotCountText = CreateTMP(pill.transform, "SlotCountText", "0 / 3", 13, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Center);
        slotCountText.textWrappingMode = TextWrappingModes.NoWrap;

        // 3 Horizontal Slot Rows
        GameObject list = CreateUIObject("SlotsList", panel.transform);
        VerticalLayoutGroup vlg = list.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = S(12);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        AddLE(list, flexH: 1f);

        slots = new SaveSlotUIItem[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject row = CreateUIObject($"SlotRow_{i + 1}", list.transform);
            HorizontalLayoutGroup rHLG = row.AddComponent<HorizontalLayoutGroup>();
            rHLG.spacing = S(10);
            rHLG.childControlWidth = true;
            rHLG.childControlHeight = true;
            rHLG.childForceExpandWidth = false;
            rHLG.childForceExpandHeight = true;
            AddLE(row, minH: S(62), prefH: S(64));

            // Main Slot Button
            GameObject slotBtnObj = CreateUIObject("Btn_Slot", row.transform);
            ApplySliced(slotBtnObj.AddComponent<Image>(), sprCardSubtle, ColSurface1);
            Button slotBtn = slotBtnObj.AddComponent<Button>();
            ConfigureButtonTransition(slotBtn);
            HorizontalLayoutGroup sHLG = slotBtnObj.AddComponent<HorizontalLayoutGroup>();
            sHLG.padding = Pad(16, 16, 10, 10);
            sHLG.childAlignment = TextAnchor.MiddleLeft;
            sHLG.childControlWidth = true;
            sHLG.childControlHeight = true;
            sHLG.childForceExpandWidth = false;
            AddLE(slotBtnObj, flexW: 1f);

            GameObject metaCol = CreateUIObject("Meta", slotBtnObj.transform);
            VerticalLayoutGroup mvlg = metaCol.AddComponent<VerticalLayoutGroup>();
            mvlg.spacing = S(3);
            mvlg.childControlWidth = true;
            mvlg.childControlHeight = true;
            AddLE(metaCol, flexW: 1f);

            TMP_Text titleTxt = CreateTMP(metaCol.transform, "SlotTitle", $"Load Slot {i + 1}", 15, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            TMP_Text dayTxt = CreateTMP(metaCol.transform, "SlotDay", "Empty", 12, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            TMP_Text cashTxt = CreateTMP(slotBtnObj.transform, "SlotCash", "", 15, FontStyles.Bold, ColAmber, TextAlignmentOptions.Right);

            // Delete Button
            GameObject delObj = CreateUIObject("Btn_Delete", row.transform);
            ApplySliced(delObj.AddComponent<Image>(), sprBtnDanger, Color.white);
            Button delBtn = delObj.AddComponent<Button>();
            delObj.AddComponent<CanvasGroup>();
            AddLE(delObj, minW: S(56), prefW: S(56));
            TMP_Text delTxt = CreateTMP(delObj.transform, "Label", "×", 20, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            StretchFull(delTxt.rectTransform);

            slots[i] = new SaveSlotUIItem
            {
                mainButton = slotBtn,
                slotTitleText = titleTxt,
                slotDayText = dayTxt,
                slotCashText = cashTxt,
                deleteButton = delBtn
            };
        }

        GameObject footer = CreateFooter(panel.transform);
        returnBtn = CreateFittedButton(footer.transform, "Btn_Return", "[ESC] Return", sprBtnSecondary, ColTextSecondary);

        return panel;
    }

    // ==================== PANEL 4: SETTINGS ====================
    private static GameObject BuildSettingsPanel(
        Transform parent, out AudioSettingsUI audioSettingsUI, out Button returnBtn)
    {
        GameObject panel = CreateRootPanel("Panel_Settings", parent);
        audioSettingsUI = panel.AddComponent<AudioSettingsUI>();

        CreateHeader(panel.transform, "SETTINGS", 22);

        GameObject body = CreateUIObject("SettingsBody", panel.transform);
        VerticalLayoutGroup vlg = body.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = S(16);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        AddLE(body, flexH: 1f);

        Slider sMaster = CreateSliderRow(body.transform, "Master", out TMP_Text valMaster);
        Slider sMusic  = CreateSliderRow(body.transform, "Music",  out TMP_Text valMusic);
        Slider sSfx    = CreateSliderRow(body.transform, "SFX",    out TMP_Text valSfx);

        // Use FMOD Audio ON/OFF Switch Row
        GameObject fmodRow = CreateUIObject("ToggleRow_FMOD", body.transform);
        ApplySliced(fmodRow.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        HorizontalLayoutGroup fHLG = fmodRow.AddComponent<HorizontalLayoutGroup>();
        fHLG.padding = Pad(14, 14, 10, 10);
        fHLG.childAlignment = TextAnchor.MiddleLeft;
        fHLG.childControlWidth = true;
        fHLG.childControlHeight = true;
        fHLG.childForceExpandWidth = false;

        TMP_Text fmodTitle = CreateTMP(fmodRow.transform, "Label", "Use FMOD Audio", 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(fmodTitle.gameObject, flexW: 1f);

        GameObject swObj = CreateUIObject("Btn_FmodSwitch", fmodRow.transform);
        Image swImg = swObj.AddComponent<Image>();
        ApplySliced(swImg, sprCardSubtle, ColPhosphor);
        Button swBtn = swObj.AddComponent<Button>();
        AddLE(swObj, minW: S(64), prefW: S(64), minH: S(30), prefH: S(30));
        TMP_Text swLbl = CreateTMP(swObj.transform, "SwitchLabel", "ON", 13, FontStyles.Bold, ColCrtVoid, TextAlignmentOptions.Center);
        StretchFull(swLbl.rectTransform);

        // Footer: Return (Left) | Spacer | Reset to Defaults (Right, ContentSizeFitter Preferred)
        GameObject footer = CreateFooter(panel.transform);
        returnBtn = CreateFittedButton(footer.transform, "Btn_Return", "[ESC] Return", sprBtnSecondary, ColTextSecondary);

        GameObject spacer = CreateUIObject("Spacer", footer.transform);
        AddLE(spacer, flexW: 1f);

        Button resetBtn = CreateFittedButton(footer.transform, "Btn_ResetDefaults", "Reset to Defaults", sprBtnDanger, ColTextPrimary, 16, 8, out _);

        // Wire AudioSettingsUI
        SerializedObject audioSO = new SerializedObject(audioSettingsUI);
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

        return panel;
    }

    private static Slider CreateSliderRow(Transform parent, string label, out TMP_Text pctText)
    {
        GameObject row = CreateUIObject($"SliderRow_{label}", parent);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = S(14);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        AddLE(row, minH: S(30));

        TMP_Text lbl = CreateTMP(row.transform, "Label", label, 14, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(lbl.gameObject, minW: S(86), prefW: S(86));

        // Build clean UGUI Slider
        GameObject sliderObj = CreateUIObject($"{label}Slider", row.transform);
        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = label == "Music" ? 0.8f : 1f;
        AddLE(sliderObj, flexW: 1f, minH: S(22), prefH: S(22));

        GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
        RectTransform bgR = bgObj.GetComponent<RectTransform>();
        bgR.anchorMin = new Vector2(0f, 0.28f);
        bgR.anchorMax = new Vector2(1f, 0.72f);
        bgR.offsetMin = Vector2.zero;
        bgR.offsetMax = Vector2.zero;
        ApplySliced(bgObj.AddComponent<Image>(), sprCardSubtle, ColSurface2);

        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        RectTransform faR = fillArea.GetComponent<RectTransform>();
        faR.anchorMin = new Vector2(0f, 0.28f);
        faR.anchorMax = new Vector2(1f, 0.72f);
        faR.offsetMin = new Vector2(4f, 0f);
        faR.offsetMax = new Vector2(-4f, 0f);

        GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fillObj.GetComponent<RectTransform>());
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = ColPhosphor;

        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        StretchFull(handleArea.GetComponent<RectTransform>(), 6f);

        GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
        RectTransform hR = handleObj.GetComponent<RectTransform>();
        hR.sizeDelta = new Vector2(S(14), S(20));
        Image hImg = handleObj.AddComponent<Image>();
        hImg.color = ColTextPrimary;

        slider.fillRect = fillObj.GetComponent<RectTransform>();
        slider.handleRect = hR;
        slider.targetGraphic = hImg;

        pctText = CreateTMP(row.transform, "Value", "100%", 14, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Right);
        AddLE(pctText.gameObject, minW: S(54), prefW: S(54));

        return slider;
    }

    // ==================== PANEL 5: LOADING SCREEN ====================
    private static GameObject BuildLoadingPanel(
        Transform parent, out TMP_Text statusText, out TMP_Text pctText, out Image fillImg)
    {
        GameObject panel = CreateRootPanel("Panel_Loading", parent);

        CreateHeader(panel.transform, "LOADING", 22);

        GameObject body = CreateUIObject("LoadingBody", panel.transform);
        VerticalLayoutGroup vlg = body.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = S(10);
        vlg.padding = Pad(12, 12, 0, 0);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        AddLE(body, flexH: 1f);

        // Label + Percentage ABOVE the bar (zero overlap!)
        GameObject progHead = CreateUIObject("ProgressHeader", body.transform);
        HorizontalLayoutGroup pHLG = progHead.AddComponent<HorizontalLayoutGroup>();
        pHLG.childControlWidth = true;
        pHLG.childControlHeight = true;
        pHLG.childForceExpandWidth = false;

        statusText = CreateTMP(progHead.transform, "LoadingStatusText", "Loading...", 15, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Left);
        AddLE(statusText.gameObject, flexW: 1f);
        pctText = CreateTMP(progHead.transform, "PercentageText", "0%", 15, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Right);

        // Bordered Progress Track + Filled Horizontal Bar
        GameObject track = CreateUIObject("ProgressTrack", body.transform);
        ApplySliced(track.AddComponent<Image>(), sprCardSubtle, ColSurface1);
        AddLE(track, minH: S(22), prefH: S(22));

        GameObject fill = CreateUIObject("ProgressFill", track.transform);
        StretchFull(fill.GetComponent<RectTransform>(), 3f);
        fillImg = fill.AddComponent<Image>();
        fillImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 0f;
        fillImg.color = ColPhosphor;

        CreateFooter(panel.transform);

        return panel;
    }

    // ==================== PANEL 6: CONFIRMATION POPUP ====================
    private static GameObject BuildConfirmationPanel(
        Transform parent, out TMP_Text promptText, out Button yesBtn, out Button noBtn)
    {
        GameObject panel = CreateRootPanel("Panel_Confirmation", parent);
        CreateHeader(panel.transform, "CONFIRM ACTION", 20);

        GameObject body = CreateUIObject("ConfirmBody", panel.transform);
        VerticalLayoutGroup vlg = body.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        AddLE(body, flexH: 1f);

        promptText = CreateTMP(body.transform, "PromptText", "Are you sure?", 15, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.Center);

        GameObject footer = CreateFooter(panel.transform);
        noBtn = CreateFittedButton(footer.transform, "Btn_Cancel", "Cancel", sprBtnSecondary, ColTextPrimary, 20, 8, out _);
        GameObject sp = CreateUIObject("Spacer", footer.transform);
        AddLE(sp, flexW: 1f);
        yesBtn = CreateFittedButton(footer.transform, "Btn_Confirm", "Confirm", sprBtnDanger, ColTextPrimary, 20, 8, out _);

        return panel;
    }

    // ==================== UI BUILDER HELPERS ====================
    private static GameObject CreateRootPanel(string name, Transform parent)
    {
        GameObject panel = CreateUIObject(name, parent);
        StretchFull(panel.GetComponent<RectTransform>());
        VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = Pad(24, 24, 22, 22);
        vlg.spacing = S(14);
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return panel;
    }

    private static void CreateHeader(Transform parent, string title, float fontSize)
    {
        CreateHeaderRow(parent, title, fontSize);
    }

    private static GameObject CreateHeaderRow(Transform parent, string title, float fontSize)
    {
        GameObject head = CreateUIObject("Header", parent);
        HorizontalLayoutGroup hlg = head.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.spacing = S(10);
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        TMP_Text titleTmp = CreateTMP(head.transform, "Title", title, fontSize, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        AddLE(titleTmp.gameObject, flexW: 1f);

        // Subtle divider line below header
        GameObject div = CreateUIObject("HeaderDivider", parent);
        Image dImg = div.AddComponent<Image>();
        dImg.color = ColBorderSubtle;
        dImg.raycastTarget = false;
        AddLE(div, minH: 1f, prefH: 1f);

        return head;
    }

    private static GameObject CreateFooter(Transform parent)
    {
        GameObject div = CreateUIObject("FooterDivider", parent);
        Image dImg = div.AddComponent<Image>();
        dImg.color = ColBorderSubtle;
        dImg.raycastTarget = false;
        AddLE(div, minH: 1f, prefH: 1f);

        GameObject footer = CreateUIObject("Footer", parent);
        HorizontalLayoutGroup hlg = footer.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = S(10);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        AddLE(footer, minH: S(36));
        return footer;
    }

    private static Button CreateMenuButton(Transform parent, string name, string label, Sprite bgSprite, Color textCol, out TMP_Text lblTmp)
    {
        GameObject obj = CreateUIObject(name, parent);
        Image img = obj.AddComponent<Image>();
        ApplySliced(img, bgSprite, Color.white);
        Button btn = obj.AddComponent<Button>();
        ConfigureButtonTransition(btn);

        HorizontalLayoutGroup hlg = obj.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = Pad(14, 14, 9, 9);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        AddLE(obj, minH: S(38), prefH: S(40));

        lblTmp = CreateTMP(obj.transform, "Label", label, 17, FontStyles.Bold, textCol, TextAlignmentOptions.Left);
        lblTmp.textWrappingMode = TextWrappingModes.NoWrap;
        return btn;
    }

    private static Button CreateFittedButton(Transform parent, string name, string label, Sprite bgSprite, Color textCol,
        int padH = 14, int padV = 8)
    {
        return CreateFittedButton(parent, name, label, bgSprite, textCol, padH, padV, out _);
    }

    private static Button CreateFittedButton(Transform parent, string name, string label, Sprite bgSprite, Color textCol,
        int padH, int padV, out TMP_Text lblTmp)
    {
        GameObject obj = CreateUIObject(name, parent);
        Image img = obj.AddComponent<Image>();
        ApplySliced(img, bgSprite, Color.white);
        Button btn = obj.AddComponent<Button>();
        ConfigureButtonTransition(btn);

        HorizontalLayoutGroup hlg = obj.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = Pad(padH, padH, padV, padV);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter csf = obj.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        lblTmp = CreateTMP(obj.transform, "Label", label, 14, FontStyles.Bold, textCol, TextAlignmentOptions.Center);
        lblTmp.textWrappingMode = TextWrappingModes.NoWrap;
        return btn;
    }

    private static void ConfigureButtonTransition(Button btn)
    {
        if (sprBtnHover != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            SpriteState ss = btn.spriteState;
            ss.highlightedSprite = sprBtnHover;
            btn.spriteState = ss;
        }
    }

    private static TMP_Text CreateTMP(Transform parent, string name, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        GameObject obj = CreateUIObject(name, parent);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (monoFont != null) tmp.font = monoFont;
        tmp.text = text;
        tmp.fontSize = Mathf.Max(8f, size * uiScale);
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
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void AddLE(GameObject go, float minW = -1, float prefW = -1, float flexW = -1,
        float minH = -1, float prefH = -1, float flexH = -1)
    {
        LayoutElement le = go.AddComponent<LayoutElement>();
        if (minW >= 0) le.minWidth = minW;
        if (prefW >= 0) le.preferredWidth = prefW;
        if (flexW >= 0) le.flexibleWidth = flexW;
        if (minH >= 0) le.minHeight = minH;
        if (prefH >= 0) le.preferredHeight = prefH;
        if (flexH >= 0) le.flexibleHeight = flexH;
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

    private static RectOffset Pad(int l, int r, int t, int b) =>
        new RectOffset(Mathf.RoundToInt(l * uiScale), Mathf.RoundToInt(r * uiScale), Mathf.RoundToInt(t * uiScale), Mathf.RoundToInt(b * uiScale));

    private static float S(float v) => v * uiScale;

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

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

        monoFont = FindFont("SpaceMono-Regular SDF");
        if (monoFont == null) monoFont = TMP_Settings.defaultFontAsset;
    }

    private static Sprite FindSprite(string spriteName)
    {
        string[] guids = AssetDatabase.FindAssets($"{spriteName} t:Sprite");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (System.IO.Path.GetFileNameWithoutExtension(path).Equals(spriteName, System.StringComparison.OrdinalIgnoreCase))
            {
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
        }
        return null;
    }

    private static TMP_FontAsset FindFont(string fontName)
    {
        string[] guids = AssetDatabase.FindAssets($"{fontName} t:TMP_FontAsset");
        if (guids.Length > 0)
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
        return null;
    }
}
#endif
