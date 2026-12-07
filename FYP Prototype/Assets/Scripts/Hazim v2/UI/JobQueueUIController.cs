using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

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
        public TMP_Text detailsText;
        [Tooltip("Optional dedicated text box for customer dialogue. Position this anywhere on your Job Card in the Canvas.")]
        public TMP_Text dialogueText;
        public Button acceptButton;
    }

    [Header("UI Elements")]
    public JobUIEntry[] jobEntries = new JobUIEntry[3];
    [Tooltip("Optional warning or banner text shown when a job is already active.")]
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

        private void RefreshUI()
    {
        if (jobManager == null) return;
        bool hasActiveJob = jobManager.HasActiveCustomerJob();
        if (activeJobStatusText != null)
        {
            if (hasActiveJob)
            {
                string activeName = jobManager.CurrentActiveJobData != null ? jobManager.CurrentActiveJobData.itemName : "Customer Item";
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
            if (i < jobs.Count && jobs[i] != null)
            {
                jobEntries[i].acceptButton.gameObject.SetActive(true);
                jobEntries[i].acceptButton.interactable = !hasActiveJob;
                string titlePrefix = jobs[i].IsUpcycleChallenge ? "<color=#FFD166>[UPCYCLE]</color> " : "";
                jobEntries[i].titleText.text = $"{titlePrefix}{jobs[i].itemName}  (${jobs[i].basePayout})";
                string shopHex = jobs[i].GetMarkerColorHex();
                string shopName = jobs[i].GetDestinationShopDisplayName();
                string baseDetail = $"Deliver: <color=#{shopHex}>{shopName}</color>\nDirt: {Mathf.RoundToInt(jobs[i].startingDirtLevel * 100)}%";
                if (jobs[i].IsUpcycleChallenge)
                {
                    baseDetail += $"\n<color=#FFD166>★ Upcycle: {jobs[i].GetUpcycleChallengeSummary()}</color>";
                }

                string dialogueLine = showCustomerDialogue
                    ? jobs[i].GetDisplayDialogue(showCustomerName, italicizeDialogue)
                    : string.Empty;

                bool useDedicatedField = showCustomerDialogue
                    && dialoguePlacement == DialoguePlacementMode.DedicatedFieldIfAssigned
                    && jobEntries[i].dialogueText != null;

                if (jobEntries[i].dialogueText != null)
                {
                    jobEntries[i].dialogueText.gameObject.SetActive(useDedicatedField && !string.IsNullOrEmpty(dialogueLine));
                    if (useDedicatedField)
                    {
                        jobEntries[i].dialogueText.text = dialogueLine;
                        jobEntries[i].dialogueText.color = dialogueColor;
                        if (hasCachedDialogueBasePosition != null && i < hasCachedDialogueBasePosition.Length && hasCachedDialogueBasePosition[i])
                        {
                            jobEntries[i].dialogueText.rectTransform.anchoredPosition = cachedDialogueBasePositions[i] + dedicatedDialogueOffset;
                        }
                    }
                }

                string finalDetail = baseDetail;
                if (showCustomerDialogue && !useDedicatedField && !string.IsNullOrEmpty(dialogueLine))
                {
                    string coloredDialogue = $"<color=#{dialogueHex}>{dialogueLine}</color>";
                    finalDetail = dialoguePlacement == DialoguePlacementMode.InlineAboveDetails
                        ? $"{coloredDialogue}\n{baseDetail}"
                        : $"{baseDetail}\n{coloredDialogue}";
                }

                jobEntries[i].detailsText.text = hasActiveJob
                    ? $"{finalDetail}\n<color=#FF5555>(1 Job Limit Reached)</color>"
                    : finalDetail;
            }
            else
            {
                jobEntries[i].acceptButton.gameObject.SetActive(false);
                jobEntries[i].titleText.text = "No Job Available";
                jobEntries[i].detailsText.text = "Waiting for new requests...";
                if (jobEntries[i].dialogueText != null)
                {
                    jobEntries[i].dialogueText.text = string.Empty;
                    jobEntries[i].dialogueText.gameObject.SetActive(false);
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