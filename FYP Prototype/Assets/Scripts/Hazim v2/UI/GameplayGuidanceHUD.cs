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
    [Tooltip("Root HUD container toggled off during close-up/workbench/computer modes.")]
    public GameObject hudRoot;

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
        bool shouldHide = ShouldHideGameplayHUD();
        if (hudRoot != null && hudRoot.activeSelf == shouldHide)
        {
            hudRoot.SetActive(!shouldHide);
        }

        if (shouldHide) return;

        UpdateObjectivePill();
        UpdateAimTooltipPill();
    }

    private bool ShouldHideGameplayHUD()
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
