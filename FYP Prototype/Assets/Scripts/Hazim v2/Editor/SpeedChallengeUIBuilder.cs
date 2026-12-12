#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Standalone Unity Editor builder for the Disassembly & Reassembly Speed Challenge UI.
/// Matches the Second Chance Workbench Control Strip CRT/Phosphor visual style
/// (ui_holo_glass, SpaceMono-Regular SDF, #0B1F12 surface, #5CFF8A phosphor accent).
/// Run via: Tools -> Second Chance UI -> Build Speed Challenge UI (Workbench CRT Style)
/// Lives on its own Canvas (SpeedChallengeHUD_Canvas) so you can freely reposition the badges
/// in the Scene view without Module2HUDBuilder overwriting them.
/// </summary>
public static class SpeedChallengeUIBuilder
{
    private static readonly Color ColHoloTint      = new Color(1f, 1f, 1f, 0.94f);
    private static readonly Color ColSurfaceDark   = Hex("#06120A");
    private static readonly Color ColSurface1      = Hex("#0B1F12");
    private static readonly Color ColPhosphor      = Hex("#5CFF8A");
    private static readonly Color ColTextPrimary   = Hex("#E8FFF0");
    private static readonly Color ColBarTrack      = new Color(0.0431f, 0.1216f, 0.0706f, 0.95f);

    private static TMP_FontAsset monoFont;
    private static Sprite sprHoloGlass;
    private static Sprite sprWhite;

    [MenuItem("Tools/Second Chance UI/Build Speed Challenge UI (Workbench CRT Style)")]
    public static void BuildSpeedChallengeUI()
    {
        LoadAssets();

        var scene = EditorSceneManager.GetActiveScene();
        GameObject canvasObj = FindOrCreateOverlayCanvas("SpeedChallengeHUD_Canvas", 25);
        Undo.RegisterFullObjectHierarchyUndo(canvasObj, "Build Speed Challenge UI");

        // Remove previous generated badges if rebuilding
        DestroyChildIfExists(canvasObj.transform, "DisassemblySpeedBadge");
        DestroyChildIfExists(canvasObj.transform, "ReassemblySpeedBadge");

        // 1. Disassembly Speed Badge
        var disRefs = BuildSpeedBadgeCard(
            canvasObj.transform,
            "DisassemblySpeedBadge",
            "▸ DISASSEMBLY SPEED BONUS",
            "16.0s",
            new Vector2(0f, -24f)
        );

        // 2. Reassembly Speed Badge
        var reasmRefs = BuildSpeedBadgeCard(
            canvasObj.transform,
            "ReassemblySpeedBadge",
            "▸ REASSEMBLY SPEED BONUS",
            "20.0s",
            new Vector2(0f, -24f)
        );

        // Auto-wire DisassemblySpeedChallenge in open scene
        int wiredCount = 0;
        DisassemblySpeedChallenge disChallenge = Object.FindFirstObjectByType<DisassemblySpeedChallenge>(FindObjectsInactive.Include);
        if (disChallenge != null)
        {
            Undo.RecordObject(disChallenge, "Wire DisassemblySpeedChallenge UI");
            disChallenge.badgeRoot = disRefs.root;
            disChallenge.titleLabelText = disRefs.titleText;
            disChallenge.speedTimerText = disRefs.timerText;
            disChallenge.timerFillBar = disRefs.fillBar;
            disChallenge.badgeBorderImage = disRefs.accentBar;
            disChallenge.successNoticeText = null;
            EditorUtility.SetDirty(disChallenge);
            wiredCount++;
        }

        // Auto-wire ReassemblySpeedChallenge in open scene
        ReassemblySpeedChallenge reasmChallenge = Object.FindFirstObjectByType<ReassemblySpeedChallenge>(FindObjectsInactive.Include);
        if (reasmChallenge != null)
        {
            Undo.RecordObject(reasmChallenge, "Wire ReassemblySpeedChallenge UI");
            reasmChallenge.badgeRoot = reasmRefs.root;
            reasmChallenge.titleLabelText = reasmRefs.titleText;
            reasmChallenge.speedTimerText = reasmRefs.timerText;
            reasmChallenge.timerFillBar = reasmRefs.fillBar;
            reasmChallenge.badgeBorderImage = reasmRefs.accentBar;
            reasmChallenge.successNoticeText = null;
            EditorUtility.SetDirty(reasmChallenge);
            wiredCount++;
        }

        disRefs.root.SetActive(false);
        reasmRefs.root.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = canvasObj;

        Debug.Log(
            $"[SpeedChallengeUIBuilder] Built DisassemblySpeedBadge & ReassemblySpeedBadge under 'SpeedChallengeHUD_Canvas' " +
            $"and auto-wired {wiredCount}/2 speed challenge controller(s). " +
            $"Tip: Temporarily enable either badge in the Hierarchy to preview and drag it to your preferred screen position.");
    }

    private struct BadgeRefs
    {
        public GameObject root;
        public TMP_Text titleText;
        public TMP_Text timerText;
        public Image fillBar;
        public Image accentBar;
    }

    private static BadgeRefs BuildSpeedBadgeCard(Transform parent, string objectName, string defaultHeader, string defaultTimer, Vector2 anchoredPos)
    {
        GameObject card = CreateUIObject(objectName, parent);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(360f, 68f);

        Image bg = card.AddComponent<Image>();
        if (sprHoloGlass != null)
        {
            bg.sprite = sprHoloGlass;
            bg.type = Image.Type.Sliced;
            bg.color = ColHoloTint;
        }
        else
        {
            bg.color = new Color(ColSurface1.r, ColSurface1.g, ColSurface1.b, 0.92f);
        }
        bg.raycastTarget = false;

        CanvasGroup cg = card.AddComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(18, 18, 10, 12);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Top Phosphor Accent Strip (tints green -> amber -> crimson with urgency)
        GameObject accentObj = CreateUIObject("TopAccentStrip", card.transform);
        Image accentImg = accentObj.AddComponent<Image>();
        accentImg.color = ColPhosphor;
        accentImg.raycastTarget = false;
        AddLE(accentObj, minH: 2f, prefH: 2f);

        // Header + Countdown Row
        GameObject headerRow = CreateUIObject("HeaderRow", card.transform);
        HorizontalLayoutGroup hlg = headerRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        TMP_Text titleTxt = CreateTMP(headerRow.transform, "TitleLabel", defaultHeader, 12f, FontStyles.Bold, ColPhosphor, TextAlignmentOptions.Left);
        titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
        AddLE(titleTxt.gameObject, flexW: 1f);

        TMP_Text timerTxt = CreateTMP(headerRow.transform, "TimerText", defaultTimer, 18f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Right);
        timerTxt.textWrappingMode = TextWrappingModes.NoWrap;

        // Progress Bar Track
        GameObject barTrack = CreateUIObject("ProgressBarTrack", card.transform);
        Image trackImg = barTrack.AddComponent<Image>();
        trackImg.color = ColBarTrack;
        trackImg.raycastTarget = false;
        AddLE(barTrack, minH: 6f, prefH: 6f);

        // Progress Bar Fill
        GameObject barFill = CreateUIObject("ProgressBarFill", barTrack.transform);
        RectTransform fillRt = barFill.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        Image fillImg = barFill.AddComponent<Image>();
        fillImg.sprite = sprWhite;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 1f;
        fillImg.color = ColPhosphor;
        fillImg.raycastTarget = false;

        return new BadgeRefs
        {
            root = card,
            titleText = titleTxt,
            timerText = timerTxt,
            fillBar = fillImg,
            accentBar = accentImg
        };
    }

    private static GameObject FindOrCreateOverlayCanvas(string canvasName, int sortOrder)
    {
        GameObject existing = GameObject.Find(canvasName);
        if (existing != null && existing.GetComponent<Canvas>() != null) return existing;

        GameObject go = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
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

    private static void DestroyChildIfExists(Transform parent, string childName)
    {
        Transform existing = parent.Find(childName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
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

    private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }

    private static void LoadAssets()
    {
        sprHoloGlass = FindSprite("ui_holo_glass");
        sprWhite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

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
}
#endif
