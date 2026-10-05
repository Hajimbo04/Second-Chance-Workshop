using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class PartsBinUIController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    public WorkshopViewManager viewManager;

    [Header("UI Elements")]
    [Tooltip("The main UI Panel containing the parts bin. Should be hidden until needed.")]
    public GameObject partsBinPanel;

    [Tooltip("List of buttons representing the replacement parts.")]
    public List<Button> partButtons;

    [Header("Selected Part State (Phase 10.2 - Bug #6 Fix)")]
    public string selectedPartName = "";
    public bool isPartSelected = false;

    private Dictionary<Button, Color> defaultButtonColors = new Dictionary<Button, Color>();
    private Color highlightColor = Color.green;

    void Start()
    {
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }

        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                Image img = btn.GetComponent<Image>();
                if (img != null)
                {
                    defaultButtonColors[btn] = img.color;
                }
                btn.onClick.AddListener(() => SelectPart(btn));
            }
        }

        CloseAndReset();
    }

    void Update()
    {
        if (stateManager == null || partsBinPanel == null) return;

        bool isValidPhase = stateManager.currentState == ItemState.InternalRepair ||
                            stateManager.currentState == ItemState.Reassembly;

        if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            if (isValidPhase)
            {
                bool isCurrentlyOpen = partsBinPanel.activeSelf;
                partsBinPanel.SetActive(!isCurrentlyOpen);

                // If the player closes the panel manually, clear the selection
                if (isCurrentlyOpen)
                {
                    ClearSelection();
                }

                if (viewManager != null)
                {
                    viewManager.RefreshCursorState();
                }
            }
            else
            {
                Debug.Log("Parts Bin [3] can only be accessed during InternalRepair or Part Installation.");
            }
        }

        // Automatically close and clear selection if the item moves out of the valid phase
        if (!isValidPhase && (partsBinPanel.activeSelf || isPartSelected))
        {
            CloseAndReset();
        }
    }

    private void SelectPart(Button clickedButton)
    {
        // Guard: Only allow selecting a part when the Parts Bin UI panel is actually open!
        if (partsBinPanel != null && !partsBinPanel.activeSelf)
            return;

        foreach (Button btn in partButtons)
        {
            if (btn != null && defaultButtonColors.ContainsKey(btn))
            {
                btn.GetComponent<Image>().color = defaultButtonColors[btn];
            }
        }

        Image clickedImage = clickedButton.GetComponent<Image>();
        if (clickedImage != null)
        {
            clickedImage.color = highlightColor;
        }

        selectedPartName = clickedButton.gameObject.name;
        isPartSelected = true;
        Debug.Log($"[Parts Bin] Selected Replacement Part: {selectedPartName}. Now click the green GhostSocket on the item!");
    }

    /// <summary>
    /// Phase 10.2 (Fixes Bug #6): Returns true ONLY if the player has actively clicked a valid part button in the UI.
    /// </summary>
    public bool HasValidPartSelected()
    {
        return isPartSelected && !string.IsNullOrEmpty(selectedPartName);
    }

    public void ClearSelection()
    {
        isPartSelected = false;
        selectedPartName = "";

        foreach (Button btn in partButtons)
        {
            if (btn != null && defaultButtonColors.ContainsKey(btn))
            {
                btn.GetComponent<Image>().color = defaultButtonColors[btn];
            }
        }
    }

    public void CloseAndReset()
    {
        ClearSelection();
        if (partsBinPanel != null && partsBinPanel.activeSelf)
        {
            partsBinPanel.SetActive(false);
        }
        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
    }
}