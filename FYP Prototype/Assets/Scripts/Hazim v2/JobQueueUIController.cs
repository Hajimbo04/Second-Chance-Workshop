using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class JobQueueUIController : MonoBehaviour
{
    [Header("References")]
    public JobManager jobManager;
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
        
        if (clipboardPanel != null)
        {
            clipboardPanel.SetActive(false);
        }

        // Assign listeners to the buttons dynamically
        for(int i = 0; i < jobEntries.Length; i++)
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
        clipboardPanel.SetActive(isClipboardOpen);

        if (isClipboardOpen)
        {
            // Unlock mouse so player can click buttons
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RefreshUI();
        }
        else
        {
            // Re-lock mouse when closed
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void RefreshUI()
    {
        List<ItemData> jobs = jobManager.GetCurrentJobs();
        
        for(int i = 0; i < jobEntries.Length; i++)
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
        jobManager.AcceptJob(index);
        ToggleClipboard(); // Auto-close the clipboard
        
        // Optional: Regenerate jobs immediately or leave slot empty
        // jobManager.GenerateNewJobs(); 
    }
}