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

        // Assign listeners to the buttons dynamically
        for (int i = 0; i < jobEntries.Length; i++)
        {
            int index = i; // Capture variable for closure
            if (jobEntries[i].acceptButton != null)
            {
                jobEntries[i].acceptButton.onClick.AddListener(() => OnJobAccepted(index));
            }
        }
    }

    void Update()
    {
        // Toggle the Clipboard with the Tab key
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

        // PHASE 10.1 (Fixes Bug #1): Delegate cursor & movement state to WorkshopViewManager
        // so closing the Clipboard inside Workshop Mode never locks/hides the mouse cursor!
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

                // Read from the ScriptableObject to populate details
                jobEntries[i].detailsText.text = $"Bolts: {jobs[i].boltCount} | Dirt: {Mathf.RoundToInt(jobs[i].startingDirtLevel * 100)}%";
            }
            else
            {
                // Hide button if no job exists for this slot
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

        // Auto-close the clipboard and let RefreshCursorState() keep the cursor free if in Workshop Mode
        if (isClipboardOpen)
        {
            ToggleClipboard();
        }
    }
}