using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public class JobQueueUIController : MonoBehaviour
{
    [Header("References")]
    public JobManager jobManager;
    public WorkshopViewManager viewManager;
    public GameObject clipboardPanel;

    public enum DialoguePlacementMode
    {
        DedicatedFieldIfAssigned,
        InlineBelowDetails,
        InlineAboveDetails
    }

    [System.Serializable]
    public struct JobUIEntry
    {
        public TMP_Text titleText;
        [Tooltip("Optional separate payout text (e.g., '$60'). If unassigned, payout is appended to titleText.")]
        public TMP_Text payText;
        [Tooltip("Optional Amber 'UPCYCLE' tag badge shown only on Upcycle Challenge cards.")]
        public GameObject upcycleTag;
        [Tooltip("Optional dark-backed Shop Color Pill background Image.")]
        public Image shopPillBackground;
        [Tooltip("Optional colored dot inside the Shop Color Pill.")]
        public Image shopPillDot;
        [Tooltip("Optional Shop name text inside the Shop Color Pill.")]
        public TMP_Text shopPillText;
        [Tooltip("Optional separate Dirt % text (e.g., 'Dirt: 55%').")]
        public TMP_Text dirtText;
        public TMP_Text detailsText;
        [Tooltip("Optional dedicated text box for customer dialogue. Position this anywhere on your Job Card in the Canvas.")]
        public TMP_Text dialogueText;
        [Tooltip("Optional dedicated Upcycle bonus container (separate layout child — zero overlap with description).")]
        public GameObject upcycleBonusBox;
        [Tooltip("Optional TMP_Text inside upcycleBonusBox.")]
        public TMP_Text upcycleBonusText;
        public Button acceptButton;
        [Tooltip("Optional label inside Accept button (updates to 'Active' when this job is active).")]
        public TMP_Text acceptButtonLabel;
    }

    [Header("Active Job Bar (Module 5)")]
    [Tooltip("Dedicated top bar shown only when a customer job is active, containing activeJobBarText and abortJobButton.")]
    public GameObject activeJobBar;
    public TMP_Text activeJobBarText;
    [Tooltip("Visible red Abort Job button inside ActiveJobBar.")]
    public Button abortJobButton;
    [Tooltip("Optional prompt header shown when no job is active (e.g., 'Select a repair request to accept:').")]
    public GameObject selectPromptHeader;

    [Header("UI Elements")]
    public JobUIEntry[] jobEntries = new JobUIEntry[3];
    [Tooltip("Optional legacy warning or banner text shown when a job is already active.")]
    public TMP_Text activeJobStatusText;

    [Header("Customer Dialogue UI Settings")]
    public bool showCustomerDialogue = true;
    public DialoguePlacementMode dialoguePlacement = DialoguePlacementMode.DedicatedFieldIfAssigned;
    public bool showCustomerName = true;
    public bool italicizeDialogue = true;
    public Color dialogueColor = new Color(0.85f, 0.92f, 1f, 1f);
    [Tooltip("Optional anchoredPosition offset applied to each card's dedicated dialogueText at runtime.")]
    public Vector2 dedicatedDialogueOffset = Vector2.zero;

    private bool isClipboardOpen = false;
    private Vector2[] cachedDialogueBasePositions;
    private bool[] hasCachedDialogueBasePosition;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (clipboardPanel != null)
        {
            clipboardPanel.SetActive(false);
        }
        if (abortJobButton != null)
        {
            abortJobButton.onClick.AddListener(OnAbortJobClicked);
        }
        cachedDialogueBasePositions = new Vector2[jobEntries.Length];
        hasCachedDialogueBasePosition = new bool[jobEntries.Length];

        for (int i = 0; i < jobEntries.Length; i++)
        {
            int index = i; 
            if (jobEntries[i].acceptButton != null)
            {
                jobEntries[i].acceptButton.onClick.AddListener(() => OnJobAccepted(index));
            }
            if (jobEntries[i].dialogueText != null)
            {
                cachedDialogueBasePositions[i] = jobEntries[i].dialogueText.rectTransform.anchoredPosition;
                hasCachedDialogueBasePosition[i] = true;
            }
        }
    }

    void Update()
    {
        // Removed the [Tab] hotkey. 
        // The Job Board is now exclusively opened via the ComputerOSController on the 3D Monitor.
    }

    public void OpenPanel()
    {
        isClipboardOpen = true;
        if (clipboardPanel != null) clipboardPanel.SetActive(true);
        RefreshUI();
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    public void ClosePanel()
    {
        isClipboardOpen = false;
        if (clipboardPanel != null) clipboardPanel.SetActive(false);
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    public void ToggleClipboard()
    {
        isClipboardOpen = !isClipboardOpen;
        if (clipboardPanel != null)
        {
            clipboardPanel.SetActive(isClipboardOpen);
        }
        if (isClipboardOpen)
        {
            RefreshUI();
        }
        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
        else
        {
            Cursor.lockState = isClipboardOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isClipboardOpen;
        }
    }

    private static readonly Regex DevPlaceholderRegex = new Regex(
        @"\s*\([^)]*placeholder[^)]*\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string SanitizeDescription(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return DevPlaceholderRegex.Replace(text, "").Trim();
    }

    private void OnAbortJobClicked()
    {
        if (jobManager != null)
        {
            jobManager.AbortJob();
        }
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (jobManager == null) return;
        bool hasActiveJob = jobManager.HasActiveCustomerJob();
        ItemData activeData = jobManager.CurrentActiveJobData;

        if (activeJobBar != null)
        {
            activeJobBar.SetActive(hasActiveJob);
            if (hasActiveJob && activeJobBarText != null)
            {
                string activeName = activeData != null ? ShopDeliveryPopupUI.CleanDisplayName(activeData.itemName) : "Customer Item";
                int pay = activeData != null ? activeData.basePayout : 0;
                string shop = activeData != null ? activeData.GetDestinationShopDisplayName() : "Shop";
                activeJobBarText.text = $"Active Job: <b>{activeName} (${pay})</b> → {shop}";
            }
        }

        if (selectPromptHeader != null)
        {
            selectPromptHeader.SetActive(!hasActiveJob);
        }

        if (activeJobStatusText != null)
        {
            if (activeJobBar != null)
            {
                activeJobStatusText.gameObject.SetActive(false);
            }
            else if (hasActiveJob)
            {
                string activeName = activeData != null ? ShopDeliveryPopupUI.CleanDisplayName(activeData.itemName) : "Customer Item";
                activeJobStatusText.text = $"[ACTIVE JOB IN PROGRESS: {activeName.ToUpper()}]\nFinish or abort your current job before accepting another.";
                activeJobStatusText.gameObject.SetActive(true);
            }
            else
            {
                activeJobStatusText.text = "Select a repair request to accept:";
                activeJobStatusText.gameObject.SetActive(true);
            }
        }

        List<ItemData> jobs = jobManager.GetCurrentJobs();
        string dialogueHex = ColorUtility.ToHtmlStringRGB(dialogueColor);

        for (int i = 0; i < jobEntries.Length; i++)
        {
            JobUIEntry entry = jobEntries[i];

            if (i < jobs.Count && jobs[i] != null)
            {
                ItemData job = jobs[i];
                string cleanName = ShopDeliveryPopupUI.CleanDisplayName(job.itemName);
                bool isThisActive = hasActiveJob && activeData == job;

                if (entry.acceptButton != null)
                {
                    entry.acceptButton.gameObject.SetActive(true);
                    entry.acceptButton.interactable = !hasActiveJob;
                }

                if (entry.acceptButtonLabel != null)
                {
                    entry.acceptButtonLabel.text = isThisActive ? "Active" : "Accept";
                }

                bool hasStructuredHeader = entry.payText != null || entry.upcycleTag != null;
                if (entry.titleText != null)
                {
                    if (hasStructuredHeader)
                    {
                        entry.titleText.text = cleanName;
                    }
                    else
                    {
                        string titlePrefix = job.IsUpcycleChallenge ? "<color=#FFB84D>[UPCYCLE]</color> " : "";
                        entry.titleText.text = $"{titlePrefix}{cleanName}  (${job.basePayout})";
                    }
                }

                if (entry.payText != null)
                {
                    entry.payText.text = $"${job.basePayout}";
                }

                if (entry.upcycleTag != null)
                {
                    entry.upcycleTag.SetActive(job.IsUpcycleChallenge);
                }

                string shopHex = job.GetMarkerColorHex();
                string shopName = job.GetDestinationShopDisplayName();
                int dirtPct = Mathf.RoundToInt(job.startingDirtLevel * 100);

                if (entry.shopPillText != null)
                {
                    entry.shopPillText.text = shopName;
                }

                if (ColorUtility.TryParseHtmlString($"#{shopHex}", out Color shopColor))
                {
                    if (entry.shopPillDot != null) entry.shopPillDot.color = shopColor;
                    if (entry.shopPillBackground != null)
                    {
                        entry.shopPillBackground.color = new Color(shopColor.r * 0.22f, shopColor.g * 0.22f, shopColor.b * 0.22f, 0.92f);
                    }
                }

                if (entry.dirtText != null)
                {
                    entry.dirtText.text = $"Dirt: {dirtPct}%";
                }

                if (entry.upcycleBonusBox != null)
                {
                    entry.upcycleBonusBox.SetActive(job.IsUpcycleChallenge);
                }

                if (entry.upcycleBonusText != null)
                {
                    entry.upcycleBonusText.text = job.IsUpcycleChallenge ? job.GetUpcycleChallengeSummary() : string.Empty;
                }

                string dialogueLine = showCustomerDialogue
                    ? SanitizeDescription(job.GetDisplayDialogue(showCustomerName, italicizeDialogue))
                    : string.Empty;

                bool useDedicatedField = showCustomerDialogue
                    && dialoguePlacement == DialoguePlacementMode.DedicatedFieldIfAssigned
                    && entry.dialogueText != null;

                if (entry.dialogueText != null)
                {
                    entry.dialogueText.gameObject.SetActive(useDedicatedField && !string.IsNullOrEmpty(dialogueLine));
                    if (useDedicatedField)
                    {
                        entry.dialogueText.text = dialogueLine;
                        entry.dialogueText.color = dialogueColor;
                        if (hasCachedDialogueBasePosition != null && i < hasCachedDialogueBasePosition.Length && hasCachedDialogueBasePosition[i])
                        {
                            entry.dialogueText.rectTransform.anchoredPosition = cachedDialogueBasePositions[i] + dedicatedDialogueOffset;
                        }
                    }
                }

                // Populate detailsText: show randomized customer dialogue when structured fields are wired (fallback to itemDescription if empty)
                if (entry.detailsText != null)
                {
                    bool hasStructuredBody = entry.shopPillText != null && entry.dirtText != null;
                    if (hasStructuredBody)
                    {
                        string displayCopy = !string.IsNullOrEmpty(dialogueLine)
                            ? dialogueLine
                            : SanitizeDescription(job.itemDescription);
                        entry.detailsText.text = displayCopy;
                    }
                    else
                    {
                        string baseDetail = $"Deliver: <color=#{shopHex}>{shopName}</color>\nDirt: {dirtPct}%";
                        if (job.IsUpcycleChallenge && entry.upcycleBonusBox == null)
                        {
                            baseDetail += $"\n<color=#FFB84D>★ Upcycle: {job.GetUpcycleChallengeSummary()}</color>";
                        }

                        string finalDetail = baseDetail;
                        if (showCustomerDialogue && !useDedicatedField && !string.IsNullOrEmpty(dialogueLine))
                        {
                            string coloredDialogue = $"<color=#{dialogueHex}>{dialogueLine}</color>";
                            finalDetail = dialoguePlacement == DialoguePlacementMode.InlineAboveDetails
                                ? $"{coloredDialogue}\n{baseDetail}"
                                : $"{baseDetail}\n{coloredDialogue}";
                        }

                        entry.detailsText.text = hasActiveJob
                            ? $"{finalDetail}\n<color=#FF4D5A>(1 Job Limit Reached)</color>"
                            : finalDetail;
                    }
                }
            }
            else
            {
                if (entry.acceptButton != null) entry.acceptButton.gameObject.SetActive(false);
                if (entry.titleText != null) entry.titleText.text = "No Job Available";
                if (entry.payText != null) entry.payText.text = string.Empty;
                if (entry.upcycleTag != null) entry.upcycleTag.SetActive(false);
                if (entry.dirtText != null) entry.dirtText.text = string.Empty;
                if (entry.upcycleBonusBox != null) entry.upcycleBonusBox.SetActive(false);
                if (entry.detailsText != null) entry.detailsText.text = "Waiting for new requests...";
                if (entry.dialogueText != null)
                {
                    entry.dialogueText.text = string.Empty;
                    entry.dialogueText.gameObject.SetActive(false);
                }
            }
        }
    }

    private void OnJobAccepted(int index)
    {
        if (jobManager != null)
        {
            jobManager.AcceptJob(index);
        }
        if (isClipboardOpen)
        {
            ToggleClipboard();
        }
    }
}