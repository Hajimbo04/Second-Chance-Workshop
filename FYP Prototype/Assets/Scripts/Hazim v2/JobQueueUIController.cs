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
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleClipboard();
        }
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

        List<ItemData> jobs = jobManager.GetCurrentJobs();

        for (int i = 0; i < jobEntries.Length; i++)
        {
            if (i < jobs.Count && jobs[i] != null)
            {
                jobEntries[i].acceptButton.gameObject.SetActive(true);
                jobEntries[i].titleText.text = jobs[i].itemName;
                jobEntries[i].detailsText.text = $"Bolts: {jobs[i].boltCount} | Dirt: {Mathf.RoundToInt(jobs[i].startingDirtLevel * 100)}%";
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