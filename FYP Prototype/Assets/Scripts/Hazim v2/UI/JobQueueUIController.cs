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

    [System.Serializable]
    public struct JobUIEntry
    {
        public TMP_Text titleText;
        public TMP_Text detailsText;
        public Button acceptButton;
    }

    [Header("UI Elements")]
    public JobUIEntry[] jobEntries = new JobUIEntry[3];
    [Tooltip("Optional warning or banner text shown when a job is already active.")]
    public TMP_Text activeJobStatusText;
    private bool isClipboardOpen = false;

    void Start()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (clipboardPanel != null)
        {
            clipboardPanel.SetActive(false);
        }
        for (int i = 0; i < jobEntries.Length; i++)
        {
            int index = i; 
            if (jobEntries[i].acceptButton != null)
            {
                jobEntries[i].acceptButton.onClick.AddListener(() => OnJobAccepted(index));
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
        for (int i = 0; i < jobEntries.Length; i++)
        {
            if (i < jobs.Count && jobs[i] != null)
            {
                jobEntries[i].acceptButton.gameObject.SetActive(true);
                jobEntries[i].acceptButton.interactable = !hasActiveJob;
                jobEntries[i].titleText.text = $"{jobs[i].itemName}  (${jobs[i].basePayout})";
                string shopHex = jobs[i].GetMarkerColorHex();
                string shopName = jobs[i].GetDestinationShopDisplayName();
                string baseDetail = $"Deliver: <color=#{shopHex}>{shopName}</color>\nDirt: {Mathf.RoundToInt(jobs[i].startingDirtLevel * 100)}%";
                jobEntries[i].detailsText.text = hasActiveJob
                    ? $"{baseDetail}\n<color=#FF5555>(1 Job Limit Reached)</color>"
                    : baseDetail;
            }
            else
            {
                jobEntries[i].acceptButton.gameObject.SetActive(false);
                jobEntries[i].titleText.text = "No Job Available";
                jobEntries[i].detailsText.text = "Waiting for new requests...";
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