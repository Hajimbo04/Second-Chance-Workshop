using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;


public class AssemblyChecklistHUD : MonoBehaviour
{
    private struct GroupedPartEntry
    {
        public string partId;
        public string displayName;
        public int installed;
        public int total;
        public bool IsComplete => installed >= total;
    }

    [Header("Root & Header")]
    [Tooltip("Root HUD GameObject shown only while an ElectricBoxCloseupView is active.")]
    public GameObject checklistRoot;
    public TMP_Text titleText;
    public TMP_Text countText;

    [Header("Dynamic Scrollable Checklist")]
    [Tooltip("Content Transform (VerticalLayoutGroup) inside a ScrollRect where ChecklistRow prefabs are spawned.")]
    public Transform rowsContent;
    [Tooltip("Optional row prefab with CheckBox Image/TMP_Text ('CheckText' or 1st TMP) and Label ('LabelText' or 2nd TMP).")]
    public GameObject checklistRowPrefab;
    [Tooltip("Optional fallback TMP_Text if rowsContent / checklistRowPrefab is unassigned.")]
    public TMP_Text fallbackListText;
    [Tooltip("Maximum height of the checklist scroll viewport before scrolling kicks in (auto-fits all rows up to this height).")]
    public float maxScrollViewportHeight = 420f;

    [Header("Completion Banner & Control Strip")]
    public GameObject completeBanner;
    public TMP_Text completeBannerText;
    public TMP_Text bottomControlStripText;

    [Header("Persistent Gameplay Docking")]
    [Tooltip("Keep the checklist visible during normal gameplay once at least 1 part is installed until the repair is complete.")]
    public bool keepVisibleAfterFirstPartInstalled = true;
    [Tooltip("Dock the checklist card directly below the top-left Objective Pill during normal gameplay.")]
    public bool dockBelowObjectivePill = true;
    [Tooltip("Vertical spacing (in UI units) between the bottom of the Objective Pill and the top of the checklist card.")]
    public float verticalGapBelowObjective = 12f;
    [Tooltip("Optional explicit RectTransform for the checklist card. Auto-found ('PartsChecklist') under checklistRoot if empty.")]
    public RectTransform checklistCardRect;
    [Tooltip("Optional explicit root for the bottom control strip (hidden outside close-up view). Auto-found if empty.")]
    public GameObject bottomControlStripRoot;

    [Header("Colors")]
    public Color completeColor = new Color(0.3608f, 1f, 0.5412f, 1f);     
    public Color inProgressColor = new Color(1f, 0.7216f, 0.302f, 1f);    
    public Color rowActiveTextColor = new Color(0.9098f, 1f, 0.9412f, 1f);
    public Color rowDoneTextColor = new Color(0.4039f, 0.5686f, 0.4588f, 1f); 
    public Color checkBoxEmptyColor = new Color(0.0431f, 0.1216f, 0.0706f, 1f); 

    private ElectricBoxCloseupView[] closeupViews;
    private ElectricBoxAssemblyController[] allAssemblies;
    private ElectricBoxCloseupView activeView;
    private ElectricBoxAssemblyController activeAssembly;
    private ElectricBoxAssemblyController lastProgressedAssembly;
    private GameplayGuidanceHUD guidanceHUD;
    private WorkshopViewManager viewManager;
    private DiegeticTabUI diegeticTabUI;
    private PauseMenuController pauseMenuController;

    private bool hasCachedDefaultCardLayout = false;
    private Vector2 defaultCardAnchorMin;
    private Vector2 defaultCardAnchorMax;
    private Vector2 defaultCardPivot;
    private Vector2 defaultCardAnchoredPos;
    private bool isShowingOutsideCloseup = false;

    private readonly List<GameObject> pooledRows = new List<GameObject>();
    private readonly List<GroupedPartEntry> groupedBuffer = new List<GroupedPartEntry>();
    private readonly Dictionary<string, int> groupIndexLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    private static readonly Regex PrefixRegex = new Regex(@"^(PC_|EB_|Box_|Part_|ElectricBox_)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CamelSplitRegex = new Regex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);

    private void Start()
    {
        closeupViews = FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None);
        guidanceHUD = FindFirstObjectByType<GameplayGuidanceHUD>();
        viewManager = FindFirstObjectByType<WorkshopViewManager>();
        diegeticTabUI = FindFirstObjectByType<DiegeticTabUI>();
        pauseMenuController = FindFirstObjectByType<PauseMenuController>();

        CacheChecklistSubElements();
        SubscribeAllAssemblies();

        if (checklistRoot != null) checklistRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        UnsubscribeAllAssemblies();
        UnbindAssembly();
    }

    private void CacheChecklistSubElements()
    {
        if (checklistRoot == null) return;

        if (checklistCardRect == null)
        {
            Transform card = checklistRoot.transform.Find("PartsChecklist");
            if (card != null) checklistCardRect = card as RectTransform;
        }

        if (checklistCardRect != null && !hasCachedDefaultCardLayout)
        {
            defaultCardAnchorMin = checklistCardRect.anchorMin;
            defaultCardAnchorMax = checklistCardRect.anchorMax;
            defaultCardPivot = checklistCardRect.pivot;
            defaultCardAnchoredPos = checklistCardRect.anchoredPosition;
            hasCachedDefaultCardLayout = true;
        }

        if (bottomControlStripRoot == null)
        {
            Transform strip = checklistRoot.transform.Find("BottomControlStrip");
            if (strip != null)
            {
                bottomControlStripRoot = strip.gameObject;
            }
            else if (bottomControlStripText != null && bottomControlStripText.transform.parent != null &&
                     bottomControlStripText.transform.parent.gameObject != checklistRoot)
            {
                bottomControlStripRoot = bottomControlStripText.transform.parent.gameObject;
            }
        }
    }

    private void SubscribeAllAssemblies()
    {
        UnsubscribeAllAssemblies();
        allAssemblies = FindObjectsByType<ElectricBoxAssemblyController>(FindObjectsSortMode.None);
        if (allAssemblies == null) return;

        for (int i = 0; i < allAssemblies.Length; i++)
        {
            if (allAssemblies[i] != null)
            {
                allAssemblies[i].OnAssemblyChanged += HandleAnyAssemblyChanged;
            }
        }
    }

    private void UnsubscribeAllAssemblies()
    {
        if (allAssemblies == null) return;
        for (int i = 0; i < allAssemblies.Length; i++)
        {
            if (allAssemblies[i] != null)
            {
                allAssemblies[i].OnAssemblyChanged -= HandleAnyAssemblyChanged;
            }
        }
    }

    private void HandleAnyAssemblyChanged(ElectricBoxAssemblyController changed)
    {
        if (changed == null) return;
        if (changed.InstalledCount >= 1 && !changed.IsRepaired)
        {
            lastProgressedAssembly = changed;
        }
        else if (lastProgressedAssembly == changed && changed.IsRepaired)
        {
            lastProgressedAssembly = null;
        }

        if (changed == activeAssembly)
        {
            RefreshChecklist();
        }
    }

    private void Update()
    {
        ElectricBoxCloseupView currentActive = FindActiveCloseupView();
        bool inCloseup = currentActive != null;
        ElectricBoxAssemblyController targetAssembly = null;

        if (inCloseup)
        {
            targetAssembly = currentActive.GetComponentInChildren<ElectricBoxAssemblyController>(true);
            if (targetAssembly == null)
            {
                targetAssembly = currentActive.GetComponentInParent<ElectricBoxAssemblyController>();
            }
        }
        else if (keepVisibleAfterFirstPartInstalled && !ShouldHideDuringNormalGameplay())
        {
            targetAssembly = FindInProgressAssembly();
        }

        bool shouldShow = targetAssembly != null;
        bool stateChanged = (currentActive != activeView) ||
                            (targetAssembly != activeAssembly) ||
                            (isShowingOutsideCloseup != (shouldShow && !inCloseup));

        if (stateChanged)
        {
            activeView = currentActive;
            isShowingOutsideCloseup = shouldShow && !inCloseup;
            BindAssembly(targetAssembly);

            if (checklistRoot != null) checklistRoot.SetActive(shouldShow);
            if (bottomControlStripRoot != null) bottomControlStripRoot.SetActive(inCloseup);
            else if (bottomControlStripText != null) bottomControlStripText.gameObject.SetActive(inCloseup);

            if (shouldShow)
            {
                RefreshChecklist();
            }
        }

        if (shouldShow)
        {
            UpdateCardDocking(inCloseup);
        }
    }

    private bool ShouldHideDuringNormalGameplay()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (viewManager != null)
        {
            if (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning)
                return true;
            if (viewManager.winPopupPanel != null && viewManager.winPopupPanel.activeInHierarchy)
                return true;
            if (viewManager.losePopupPanel != null && viewManager.losePopupPanel.activeInHierarchy)
                return true;
        }

        if (diegeticTabUI == null) diegeticTabUI = FindFirstObjectByType<DiegeticTabUI>();
        if (diegeticTabUI != null && diegeticTabUI.IsOpen)
            return true;

        if (pauseMenuController == null) pauseMenuController = FindFirstObjectByType<PauseMenuController>();
        if (pauseMenuController != null && pauseMenuController.IsPaused)
            return true;

        return false;
    }

    private ElectricBoxAssemblyController FindInProgressAssembly()
    {
        if (lastProgressedAssembly != null && lastProgressedAssembly.InstalledCount >= 1 && !lastProgressedAssembly.IsRepaired)
        {
            return lastProgressedAssembly;
        }

        if (allAssemblies == null || allAssemblies.Length == 0)
        {
            SubscribeAllAssemblies();
        }

        if (allAssemblies == null) return null;

        for (int i = 0; i < allAssemblies.Length; i++)
        {
            ElectricBoxAssemblyController asm = allAssemblies[i];
            if (asm != null && asm.InstalledCount >= 1 && !asm.IsRepaired)
            {
                lastProgressedAssembly = asm;
                return asm;
            }
        }

        return null;
    }

    private void UpdateCardDocking(bool inCloseup)
    {
        if (checklistCardRect == null) return;

        if (inCloseup || !dockBelowObjectivePill)
        {
            if (hasCachedDefaultCardLayout)
            {
                checklistCardRect.anchorMin = defaultCardAnchorMin;
                checklistCardRect.anchorMax = defaultCardAnchorMax;
                checklistCardRect.pivot = defaultCardPivot;
                checklistCardRect.anchoredPosition = defaultCardAnchoredPos;
            }
            return;
        }

        if (guidanceHUD == null) guidanceHUD = FindFirstObjectByType<GameplayGuidanceHUD>();
        RectTransform objectiveRect = (guidanceHUD != null && guidanceHUD.objectivePillRoot != null && guidanceHUD.objectivePillRoot.activeInHierarchy)
            ? guidanceHUD.objectivePillRoot.GetComponent<RectTransform>()
            : null;

        if (objectiveRect == null) return;

        RectTransform parentRect = checklistCardRect.parent as RectTransform;
        if (parentRect == null) return;

        Vector3[] objCorners = new Vector3[4];
        objectiveRect.GetWorldCorners(objCorners);
        // objCorners[0] is bottom-left in world space
        Vector3 localBottomLeft = parentRect.InverseTransformPoint(objCorners[0]);

        checklistCardRect.anchorMin = new Vector2(0f, 1f);
        checklistCardRect.anchorMax = new Vector2(0f, 1f);
        checklistCardRect.pivot = new Vector2(0f, 1f);

        float parentLeft = parentRect.rect.xMin;
        float parentTop = parentRect.rect.yMax;
        float targetX = localBottomLeft.x - parentLeft;
        float targetY = (localBottomLeft.y - parentTop) - verticalGapBelowObjective;

        checklistCardRect.anchoredPosition = new Vector2(targetX, targetY);
    }

    private ElectricBoxCloseupView FindActiveCloseupView()
    {
        if (closeupViews == null || closeupViews.Length == 0)
        {
            closeupViews = FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None);
        }

        if (closeupViews == null) return null;

        for (int i = 0; i < closeupViews.Length; i++)
        {
            if (closeupViews[i] != null && closeupViews[i].IsActive)
            {
                return closeupViews[i];
            }
        }
        return null;
    }

    private void BindAssembly(ElectricBoxAssemblyController assembly)
    {
        if (activeAssembly == assembly) return;
        UnbindAssembly();
        activeAssembly = assembly;
        if (activeAssembly != null)
        {
            activeAssembly.OnAssemblyChanged += HandleAssemblyChanged;
        }
    }

    private void UnbindAssembly()
    {
        if (activeAssembly != null)
        {
            activeAssembly.OnAssemblyChanged -= HandleAssemblyChanged;
            activeAssembly = null;
        }
    }

    private void HandleAssemblyChanged(ElectricBoxAssemblyController changed)
    {
        if (changed == activeAssembly)
        {
            RefreshChecklist();
        }
    }

    public void RefreshChecklist()
    {
        if (activeAssembly == null) return;

        int installedTotal = activeAssembly.InstalledCount;
        int requiredTotal = activeAssembly.requiredParts != null ? activeAssembly.requiredParts.Count : 0;
        bool isComplete = activeAssembly.IsRepaired || (requiredTotal > 0 && installedTotal >= requiredTotal);

        if (titleText != null)
        {
            string label = string.IsNullOrWhiteSpace(activeAssembly.assemblyLabel) ? "REPAIR" : activeAssembly.assemblyLabel;
            titleText.text = label.ToUpperInvariant();
        }

        if (countText != null)
        {
            countText.text = $"{installedTotal} / {requiredTotal}";
            countText.color = isComplete ? completeColor : inProgressColor;
        }

        BuildGroupedParts(activeAssembly.requiredParts);
        RenderGroupedRows();

        if (completeBanner != null)
        {
            completeBanner.SetActive(isComplete);
        }

        if (completeBannerText != null && isComplete)
        {
            string exitKeyName = activeView != null ? activeView.exitKey.ToString() : "E";
            completeBannerText.text = activeAssembly is PCAssemblyController
                ? $"All parts installed — Case closing! Press [{exitKeyName}] to exit"
                : $"All parts installed — Press [{exitKeyName}] to exit";
        }

        if (bottomControlStripText != null)
        {
            string exitKeyName = activeView != null ? activeView.exitKey.ToString() : "E";
            bottomControlStripText.text = $"<color=#5CFF8A><b>[LMB]</b></color> Install Held Part   ·   <color=#5CFF8A><b>[{exitKeyName}]</b></color> Exit View";
        }
    }

    private void BuildGroupedParts(List<ElectricBoxAssemblyController.RequiredPart> parts)
    {
        groupedBuffer.Clear();
        groupIndexLookup.Clear();
        if (parts == null) return;

        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p == null || string.IsNullOrWhiteSpace(p.partId)) continue;

            string key = p.partId.Trim();
            if (groupIndexLookup.TryGetValue(key, out int existingIdx))
            {
                GroupedPartEntry existing = groupedBuffer[existingIdx];
                existing.total++;
                if (p.installed) existing.installed++;
                groupedBuffer[existingIdx] = existing;
            }
            else
            {
                groupIndexLookup[key] = groupedBuffer.Count;
                groupedBuffer.Add(new GroupedPartEntry
                {
                    partId = key,
                    displayName = HumanizePartId(key),
                    installed = p.installed ? 1 : 0,
                    total = 1
                });
            }
        }
    }

    private void RenderGroupedRows()
    {
        bool usePrefabRows = rowsContent != null && checklistRowPrefab != null;

        if (usePrefabRows)
        {
            if (fallbackListText != null) fallbackListText.gameObject.SetActive(false);

            while (pooledRows.Count < groupedBuffer.Count)
            {
                GameObject row = Instantiate(checklistRowPrefab, rowsContent);
                pooledRows.Add(row);
            }

            for (int i = 0; i < pooledRows.Count; i++)
            {
                GameObject row = pooledRows[i];
                if (row == null) continue;
                bool active = i < groupedBuffer.Count;
                row.SetActive(active);
                if (!active) continue;

                ApplyRowVisuals(row, groupedBuffer[i]);
            }

            RectTransform contentRect = rowsContent as RectTransform;
            if (contentRect != null && contentRect.gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

                ScrollRect scrollRect = contentRect.GetComponentInParent<ScrollRect>();
                if (scrollRect != null)
                {
                    LayoutElement scrollLE = scrollRect.GetComponent<LayoutElement>();
                    if (scrollLE != null)
                    {
                        float neededHeight = Mathf.Max(90f, contentRect.rect.height + 4f);
                        scrollLE.preferredHeight = Mathf.Min(neededHeight, Mathf.Max(120f, maxScrollViewportHeight));
                        RectTransform cardRect = scrollRect.transform.parent as RectTransform;
                        if (cardRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
                    }
                }
            }
        }
        else if (fallbackListText != null)
        {
            fallbackListText.gameObject.SetActive(true);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < groupedBuffer.Count; i++)
            {
                GroupedPartEntry e = groupedBuffer[i];
                if (i > 0) sb.Append('\n');
                string mark = e.IsComplete ? "<color=#5CFF8A>[✓]</color>" : "[ ]";
                string suffix = e.total > 1 ? $" ({e.installed}/{e.total})" : "";
                string text = e.IsComplete
                    ? $"<color=#679175><s>{e.displayName}{suffix}</s></color>"
                    : $"{e.displayName}{suffix}";
                sb.Append(mark).Append(' ').Append(text);
            }
            fallbackListText.text = sb.ToString();
        }
    }

    private void ApplyRowVisuals(GameObject rowObj, GroupedPartEntry entry)
    {
        TMP_Text checkTmp = null;
        TMP_Text labelTmp = null;
        TMP_Text[] texts = rowObj.GetComponentsInChildren<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            string n = texts[i].gameObject.name.ToLowerInvariant();
            if (checkTmp == null && (n.Contains("check") || n.Contains("box") || n.Contains("mark")))
                checkTmp = texts[i];
            else if (labelTmp == null && (n.Contains("label") || n.Contains("name") || n.Contains("part")))
                labelTmp = texts[i];
        }

        if (checkTmp == null && texts.Length >= 2) checkTmp = texts[0];
        if (labelTmp == null && texts.Length >= 2) labelTmp = texts[1];
        else if (labelTmp == null && texts.Length == 1) labelTmp = texts[0];

        string suffix = entry.total > 1 ? $" ({entry.installed}/{entry.total})" : "";
        if (checkTmp != null)
        {
            checkTmp.text = entry.IsComplete ? "✓" : "";
            checkTmp.color = new Color(0.0196f, 0.0706f, 0.0353f, 1f);
        }

        if (labelTmp != null)
        {
            labelTmp.text = $"{entry.displayName}{suffix}";
            labelTmp.color = entry.IsComplete ? rowDoneTextColor : rowActiveTextColor;
            labelTmp.fontStyle = entry.IsComplete ? FontStyles.Strikethrough : FontStyles.Normal;
        }

        Image[] images = rowObj.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i].gameObject == rowObj) continue;
            string n = images[i].gameObject.name.ToLowerInvariant();
            if (n.Contains("check") || n.Contains("box"))
            {
                images[i].color = entry.IsComplete ? completeColor : checkBoxEmptyColor;
                break;
            }
        }
    }

    public static string HumanizePartId(string rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId)) return "Part";
        string cleaned = PrefixRegex.Replace(rawId.Trim(), "");
        cleaned = cleaned.Replace('_', ' ').Replace('-', ' ');
        cleaned = CamelSplitRegex.Replace(cleaned, " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return string.IsNullOrEmpty(cleaned) ? rawId.Trim() : cleaned;
    }
}
