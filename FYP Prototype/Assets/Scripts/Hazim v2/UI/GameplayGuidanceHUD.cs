using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Module 2: Always-on First-Person Gameplay Guidance HUD.
/// Displays ONLY the 1 current active objective + live count (Top-Left) and a framed
/// Contextual Aim Tooltip Pill (Bottom-Center) parsed from FPCRaycaster's prompt.
/// Automatically hides during Workbench, Computer, Close-Up Repair, and Win/Lose views.
/// </summary>
public class GameplayGuidanceHUD : MonoBehaviour
{
    public enum LevelMode
    {
        AutoDetect,
        Day1Tutorial,
        Day2Endless
    }

    [Header("Mode & Root")]
    public LevelMode levelMode = LevelMode.AutoDetect;
    [Tooltip("Root HUD container toggled off during workbench/computer/pause/watch modes.")]
    public GameObject hudRoot;
    [Tooltip("Optional child roots auto-found under hudRoot so Top-Right ShiftStrip stays visible in Electric Box & PC Repair close-up views.")]
    public GameObject shiftStripRoot;
    public GameObject objectivePillRoot;
    public GameObject crosshairRoot;

    [Header("Sorting Reward Notification (Pickup Pill Style)")]
    [Tooltip("Duration in seconds to show the pickup-style '+5 Eco Points' toast when all screwdrivers are sorted.")]
    public float sortingToastDuration = 3.5f;
    public string sortingToastTitle = "Screwdrivers Sorted!";
    public string sortingToastSubtitle = "All workshop tools organized";

    [Header("Top-Left Objective Pill")]
    public TMP_Text objectiveTitleText;
    public TMP_Text objectiveCountText;
    public TMP_Text objectiveHintFooterText;

    [Header("Bottom-Center Contextual Aim Tooltip Pill")]
    public GameObject aimTooltipRoot;
    public TMP_Text aimNameText;
    public TMP_Text aimRoleText;
    public GameObject aimKeycapBadge;
    public TMP_Text aimKeyText;
    public TMP_Text aimActionText;

    [Header("Dependencies (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    public ToolSortingManager toolSortingManager;
    public ElectricBoxAssemblyController electricBox;
    public PCAssemblyController pcAssembly;
    public JobManager jobManager;
    public FPCRaycaster fpcRaycaster;
    public DiegeticTabUI diegeticTabUI;
    public PauseMenuController pauseMenuController;

    private ElectricBoxCloseupView[] closeupViews;
    private static readonly Regex KeyBracketRegex = new Regex(@"\[([A-Za-z0-9\s/+-]+)\]", RegexOptions.Compiled);

    // Pickup-style notification pill for screwdriver sorting completion (+5 Eco Points)
    private GameObject sortingToastRoot;
    private CanvasGroup sortingToastCanvasGroup;
    private TMP_Text sortingToastTitleText;
    private TMP_Text sortingToastSubtitleText;
    private TMP_Text sortingToastBadgeText;
    private TMP_Text sortingToastActionText;
    private Coroutine sortingToastCoroutine;

    private void OnEnable()
    {
        ToolSortingManager.OnSortingEcoRewardAwarded += HandleSortingEcoRewardAwarded;
    }

    private void OnDisable()
    {
        ToolSortingManager.OnSortingEcoRewardAwarded -= HandleSortingEcoRewardAwarded;
    }

    private void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (toolSortingManager == null) toolSortingManager = FindFirstObjectByType<ToolSortingManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (fpcRaycaster == null) fpcRaycaster = FindFirstObjectByType<FPCRaycaster>();
        if (pcAssembly == null) pcAssembly = FindFirstObjectByType<PCAssemblyController>();
        if (diegeticTabUI == null) diegeticTabUI = FindFirstObjectByType<DiegeticTabUI>();
        if (pauseMenuController == null) pauseMenuController = FindFirstObjectByType<PauseMenuController>();

        if (electricBox == null)
        {
            foreach (ElectricBoxAssemblyController asm in FindObjectsByType<ElectricBoxAssemblyController>(FindObjectsSortMode.None))
            {
                if (asm != null && !(asm is PCAssemblyController))
                {
                    electricBox = asm;
                    break;
                }
            }
        }

        closeupViews = FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None);

        if (hudRoot != null)
        {
            if (shiftStripRoot == null) shiftStripRoot = hudRoot.transform.Find("ShiftStrip")?.gameObject;
            if (objectivePillRoot == null) objectivePillRoot = hudRoot.transform.Find("ObjectivePill")?.gameObject;
            if (crosshairRoot == null) crosshairRoot = hudRoot.transform.Find("Crosshair")?.gameObject;
        }

        if (objectiveHintFooterText != null)
        {
            objectiveHintFooterText.text = "<color=#5CFF8A><b>[TAB]</b></color> Watch    <color=#5CFF8A><b>[H]</b></color> Help";
        }

        EnsureShiftStripLinked();
    }

    /// <summary>
    /// Ensures HUD_Canvas has its own active ShiftTimerHUD driving the Top-Right ShiftStrip,
    /// fixing scenes where Module2HUDBuilder previously wired ShiftStrip to an inactive ShiftTimerHUD.
    /// </summary>
    private void EnsureShiftStripLinked()
    {
        if (hudRoot == null) return;
        Transform shiftStrip = hudRoot.transform.Find("ShiftStrip");
        if (shiftStrip == null) return;

        ShiftTimerHUD localShiftHud = GetComponent<ShiftTimerHUD>();
        if (localShiftHud != null && localShiftHud.timerCountdownText != null) return;

        TMP_Text dayTxt = shiftStrip.Find("DayCol/V")?.GetComponent<TMP_Text>();
        TMP_Text timeTxt = shiftStrip.Find("TimeCol/V")?.GetComponent<TMP_Text>();
        TMP_Text rentTxt = shiftStrip.Find("RentCol/V")?.GetComponent<TMP_Text>();
        Image rentFill = shiftStrip.Find("RentCol/MiniBarTrack/MiniBarFill")?.GetComponent<Image>();

        if (dayTxt == null && timeTxt == null && rentTxt == null) return;

        if (localShiftHud == null)
        {
            localShiftHud = gameObject.AddComponent<ShiftTimerHUD>();
        }

        localShiftHud.dayTitleText = dayTxt;
        localShiftHud.timerCountdownText = timeTxt;
        localShiftHud.rentProgressText = rentTxt;
        localShiftHud.rentProgressFillImage = rentFill;
        localShiftHud.compactShiftStripFormat = true;
        localShiftHud.normalColor = new Color(0.3608f, 1f, 0.5412f, 1f); // #5CFF8A
    }

    private void Update()
    {
        bool hideAll = ShouldHideAllGameplayHUD();
        if (hideAll)
        {
            if (hudRoot != null && hudRoot.activeSelf)
            {
                hudRoot.SetActive(false);
            }
            return;
        }

        if (hudRoot != null && !hudRoot.activeSelf)
        {
            hudRoot.SetActive(true);
        }

        bool inCloseup = IsInAssemblyCloseupView();

        // Keep Top-Right ShiftStrip visible in Electric Box View & PC Repair View, while hiding FPC pills/crosshair
        if (shiftStripRoot != null && !shiftStripRoot.activeSelf)
        {
            shiftStripRoot.SetActive(true);
        }

        if (inCloseup)
        {
            if (objectivePillRoot != null && objectivePillRoot.activeSelf) objectivePillRoot.SetActive(false);
            if (crosshairRoot != null && crosshairRoot.activeSelf) crosshairRoot.SetActive(false);
            if (aimTooltipRoot != null && aimTooltipRoot.activeSelf) aimTooltipRoot.SetActive(false);
            return;
        }

        if (objectivePillRoot != null && !objectivePillRoot.activeSelf) objectivePillRoot.SetActive(true);
        if (crosshairRoot != null && !crosshairRoot.activeSelf) crosshairRoot.SetActive(true);

        UpdateObjectivePill();
        UpdateAimTooltipPill();
    }

    private bool ShouldHideAllGameplayHUD()
    {
        if (viewManager != null)
        {
            if (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning)
                return true;
            if (viewManager.winPopupPanel != null && viewManager.winPopupPanel.activeInHierarchy)
                return true;
            if (viewManager.losePopupPanel != null && viewManager.losePopupPanel.activeInHierarchy)
                return true;
        }

        if (diegeticTabUI != null && diegeticTabUI.IsOpen)
            return true;

        if (pauseMenuController != null && pauseMenuController.IsPaused)
            return true;

        return false;
    }

    private bool IsInAssemblyCloseupView()
    {
        if (closeupViews == null || closeupViews.Length == 0)
        {
            closeupViews = FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None);
        }

        if (closeupViews != null)
        {
            for (int i = 0; i < closeupViews.Length; i++)
            {
                if (closeupViews[i] != null && (closeupViews[i].IsActive || closeupViews[i].IsTransitioning))
                    return true;
            }
        }

        return false;
    }

    private void HandleSortingEcoRewardAwarded(int bonusEcoPoints)
    {
        if (bonusEcoPoints <= 0) return;
        ShowSortingRewardToast(bonusEcoPoints);
    }

    public void ShowSortingRewardToast(int ecoPointsAwarded)
    {
        EnsureSortingRewardToastUI();
        if (sortingToastRoot == null) return;

        if (sortingToastTitleText != null) sortingToastTitleText.text = sortingToastTitle;
        if (sortingToastSubtitleText != null) sortingToastSubtitleText.text = sortingToastSubtitle;
        if (sortingToastBadgeText != null) sortingToastBadgeText.text = $"+{ecoPointsAwarded} EP";
        if (sortingToastActionText != null) sortingToastActionText.text = "Eco Points";

        if (sortingToastCoroutine != null)
        {
            StopCoroutine(sortingToastCoroutine);
        }
        sortingToastCoroutine = StartCoroutine(AnimateSortingRewardToast());
    }

    private void EnsureSortingRewardToastUI()
    {
        if (sortingToastRoot != null) return;

        Transform canvasParent = hudRoot != null && hudRoot.transform.parent != null
            ? hudRoot.transform.parent
            : transform;

        GameObject toast = new GameObject("SortingRewardToast", typeof(RectTransform));
        toast.transform.SetParent(canvasParent, false);
        RectTransform rt = toast.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 112f);

        // Reuse the exact Item Pickup / AimTooltipPill visual style (holo-glass frame, font, keycap badge)
        Image bg = toast.AddComponent<Image>();
        Image aimBg = aimTooltipRoot != null ? aimTooltipRoot.GetComponent<Image>() : null;
        if (aimBg != null && aimBg.sprite != null)
        {
            bg.sprite = aimBg.sprite;
            bg.type = aimBg.type;
            bg.color = aimBg.color;
        }
        else
        {
            bg.color = new Color(0.0431f, 0.1216f, 0.0706f, 0.94f);
        }
        bg.raycastTarget = false;

        sortingToastCanvasGroup = toast.AddComponent<CanvasGroup>();
        sortingToastCanvasGroup.alpha = 0f;
        sortingToastCanvasGroup.interactable = false;
        sortingToastCanvasGroup.blocksRaycasts = false;

        HorizontalLayoutGroup hlg = toast.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 10, 10);
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        ContentSizeFitter csf = toast.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_FontAsset sharedFont = aimNameText != null ? aimNameText.font : (objectiveTitleText != null ? objectiveTitleText.font : null);
        Color colPrimary = new Color(0.9098f, 1f, 0.9412f, 1f);    // #E8FFF0
        Color colSecondary = new Color(0.6588f, 0.8314f, 0.7098f, 1f); // #A8D4B5
        Color colPhosphor = new Color(0.3608f, 1f, 0.5412f, 1f);   // #5CFF8A

        // Left info column (mirrors AimInfoCol)
        GameObject infoCol = new GameObject("InfoCol", typeof(RectTransform));
        infoCol.transform.SetParent(toast.transform, false);
        VerticalLayoutGroup vlg = infoCol.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;

        sortingToastTitleText = CreateToastTMP(infoCol.transform, "TitleText", sortingToastTitle, 15f, FontStyles.Bold, colPrimary, sharedFont);
        sortingToastSubtitleText = CreateToastTMP(infoCol.transform, "SubtitleText", sortingToastSubtitle, 12f, FontStyles.Normal, colSecondary, sharedFont);

        // Vertical divider (mirrors AimTooltipPill divider)
        GameObject div = new GameObject("Divider", typeof(RectTransform));
        div.transform.SetParent(toast.transform, false);
        Image divImg = div.AddComponent<Image>();
        divImg.color = new Color(0.3608f, 1f, 0.5412f, 0.28f);
        divImg.raycastTarget = false;
        LayoutElement divLe = div.AddComponent<LayoutElement>();
        divLe.minWidth = 1f;
        divLe.preferredWidth = 1f;
        divLe.minHeight = 24f;
        divLe.preferredHeight = 24f;

        // Right reward badge pair (mirrors ActionPair + KeycapBadge)
        GameObject rewardPair = new GameObject("RewardPair", typeof(RectTransform));
        rewardPair.transform.SetParent(toast.transform, false);
        HorizontalLayoutGroup pairHlg = rewardPair.AddComponent<HorizontalLayoutGroup>();
        pairHlg.spacing = 8f;
        pairHlg.childAlignment = TextAnchor.MiddleLeft;
        pairHlg.childControlWidth = true;
        pairHlg.childControlHeight = true;
        pairHlg.childForceExpandWidth = false;

        GameObject badge = new GameObject("EcoBadge", typeof(RectTransform));
        badge.transform.SetParent(rewardPair.transform, false);
        Image badgeImg = badge.AddComponent<Image>();
        Image keyBg = aimKeycapBadge != null ? aimKeycapBadge.GetComponent<Image>() : null;
        if (keyBg != null && keyBg.sprite != null)
        {
            badgeImg.sprite = keyBg.sprite;
            badgeImg.type = keyBg.type;
            badgeImg.color = keyBg.color;
        }
        else
        {
            badgeImg.color = new Color(0.0627f, 0.1725f, 0.102f, 1f);
        }
        badgeImg.raycastTarget = false;

        HorizontalLayoutGroup badgeHlg = badge.AddComponent<HorizontalLayoutGroup>();
        badgeHlg.padding = new RectOffset(9, 9, 3, 3);
        badgeHlg.childControlWidth = true;
        badgeHlg.childControlHeight = true;
        badge.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        LayoutElement badgeLe = badge.AddComponent<LayoutElement>();
        badgeLe.minWidth = 48f;
        badgeLe.minHeight = 24f;

        sortingToastBadgeText = CreateToastTMP(badge.transform, "EcoBadgeText", "+5 EP", 13f, FontStyles.Bold, colPhosphor, sharedFont);
        sortingToastBadgeText.alignment = TextAlignmentOptions.Center;

        sortingToastActionText = CreateToastTMP(rewardPair.transform, "RewardLabel", "Eco Points", 14f, FontStyles.Normal, colSecondary, sharedFont);

        sortingToastRoot = toast;
        sortingToastRoot.SetActive(false);
    }

    private static TMP_Text CreateToastTMP(Transform parent, string name, string text, float size, FontStyles style, Color color, TMP_FontAsset font)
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
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private System.Collections.IEnumerator AnimateSortingRewardToast()
    {
        sortingToastRoot.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(sortingToastRoot.GetComponent<RectTransform>());

        float fadeIn = 0.2f;
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.unscaledDeltaTime;
            if (sortingToastCanvasGroup != null) sortingToastCanvasGroup.alpha = Mathf.Clamp01(t / fadeIn);
            yield return null;
        }
        if (sortingToastCanvasGroup != null) sortingToastCanvasGroup.alpha = 1f;

        yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, sortingToastDuration));

        float fadeOut = 0.45f;
        t = 0f;
        while (t < fadeOut)
        {
            t += Time.unscaledDeltaTime;
            if (sortingToastCanvasGroup != null) sortingToastCanvasGroup.alpha = 1f - Mathf.Clamp01(t / fadeOut);
            yield return null;
        }

        if (sortingToastCanvasGroup != null) sortingToastCanvasGroup.alpha = 0f;
        sortingToastRoot.SetActive(false);
        sortingToastCoroutine = null;
    }

    private bool IsDay1Mode()
    {
        if (levelMode == LevelMode.Day1Tutorial) return true;
        if (levelMode == LevelMode.Day2Endless) return false;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName.Equals("Proto_v4", System.StringComparison.OrdinalIgnoreCase)) return true;
        if (sceneName.Equals("Proto_v4 1", System.StringComparison.OrdinalIgnoreCase)) return false;

        if (electricBox != null || pcAssembly != null) return true;
        if (jobManager != null) return false;
        return toolSortingManager != null;
    }

    private void UpdateObjectivePill()
    {
        if (objectiveTitleText == null && objectiveCountText == null) return;

        string title;
        string count;

        if (IsDay1Mode())
        {
            if (toolSortingManager != null && toolSortingManager.ToolsRequired > 0 && !toolSortingManager.IsQuotaMet)
            {
                title = "> Sort Screwdrivers";
                count = $"{toolSortingManager.ToolsSorted} / {toolSortingManager.ToolsRequired}";
            }
            else if (electricBox != null && !electricBox.IsRepaired)
            {
                int total = electricBox.requiredParts != null ? electricBox.requiredParts.Count : 0;
                title = "> Assemble Electric Box";
                count = $"{electricBox.InstalledCount} / {total}";
            }
            else if (pcAssembly != null && !pcAssembly.IsRepaired)
            {
                int total = pcAssembly.requiredParts != null ? pcAssembly.requiredParts.Count : 0;
                title = "> Assemble Workshop PC";
                count = $"{pcAssembly.InstalledCount} / {total}";
            }
            else
            {
                title = "> Exit the Workshop";
                count = "Ready";
            }
        }
        else
        {
            if (toolSortingManager != null && toolSortingManager.ToolsRequired > 0 && !toolSortingManager.IsQuotaMet)
            {
                title = "> Sort Screwdrivers";
                count = $"{toolSortingManager.ToolsSorted} / {toolSortingManager.ToolsRequired}";
            }
            else if (jobManager == null || !jobManager.HasActiveCustomerJob())
            {
                title = "> Accept a Job from PC";
                count = "[E]";
            }
            else
            {
                ItemData job = jobManager.CurrentActiveJobData;
                string itemName = job != null ? ShopDeliveryPopupUI.CleanDisplayName(job.itemName) : "Customer Item";
                ItemStateManager state = jobManager.currentActiveItem != null
                    ? jobManager.currentActiveItem.GetComponent<ItemStateManager>()
                    : null;

                bool repaired = state != null && state.IsPhysicallyAssembled() && state.IsSurfaceCleaned();
                if (!repaired)
                {
                    title = $"> Repair {itemName}";
                    count = "Workbench";
                }
                else
                {
                    string shop = job != null ? job.GetDestinationShopDisplayName() : "Shop";
                    title = "> Deliver to Shop";
                    count = shop;
                }
            }
        }

        if (objectiveTitleText != null) objectiveTitleText.text = title;
        if (objectiveCountText != null) objectiveCountText.text = count;
    }

    private void UpdateAimTooltipPill()
    {
        if (aimTooltipRoot == null || fpcRaycaster == null || fpcRaycaster.interactionPromptText == null) return;

        string rawPrompt = fpcRaycaster.interactionPromptText.gameObject.activeInHierarchy
            ? fpcRaycaster.interactionPromptText.text
            : string.Empty;

        bool hasPrompt = !string.IsNullOrWhiteSpace(rawPrompt);
        if (aimTooltipRoot.activeSelf != hasPrompt)
        {
            aimTooltipRoot.SetActive(hasPrompt);
        }

        if (!hasPrompt) return;

        // Strip TMP rich-text tags for clean parsing
        string plain = Regex.Replace(rawPrompt, "<.*?>", "").Trim();
        string key = "";
        Match keyMatch = KeyBracketRegex.Match(plain);
        if (keyMatch.Success)
        {
            key = keyMatch.Groups[1].Value.Trim();
            plain = plain.Remove(keyMatch.Index, keyMatch.Length).Trim();
        }

        // Remove common leading "Press " / "Hold " verbs and split name vs role if separated by "—" or "-" or ":"
        string cleaned = Regex.Replace(plain, @"^(Press|Hold)\s+", "", RegexOptions.IgnoreCase).Trim();
        string[] lines = cleaned.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        string primary = lines.Length > 0 ? lines[0].Trim() : cleaned;
        string secondary = lines.Length > 1 ? lines[1].Trim() : "";

        if (aimNameText != null) aimNameText.text = primary;
        if (aimRoleText != null)
        {
            aimRoleText.gameObject.SetActive(!string.IsNullOrEmpty(secondary));
            aimRoleText.text = secondary;
        }

        bool hasKey = !string.IsNullOrEmpty(key);
        if (aimKeycapBadge != null) aimKeycapBadge.SetActive(hasKey);
        if (aimKeyText != null) aimKeyText.text = key;
        if (aimActionText != null) aimActionText.text = hasKey ? "Interact" : "";
    }
}
