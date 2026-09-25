using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class PartsBinUIController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    
    [Header("UI Elements")]
    [Tooltip("The main UI Panel containing the parts bin. Should be hidden until needed.")]
    public GameObject partsBinPanel;
    
    [Tooltip("List of buttons representing the replacement parts.")]
    public List<Button> partButtons;
    
    [Header("Selected Part State")]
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

        if (partsBinPanel != null)
        {
            partsBinPanel.SetActive(false);
        }
        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                defaultButtonColors[btn] = btn.GetComponent<Image>().color;
                btn.onClick.AddListener(() => SelectPart(btn));
            }
        }
    }

    void Update()
    {
        if (stateManager == null || partsBinPanel == null) return;
        bool shouldBeVisible = stateManager.currentState == ItemState.Reassembly;
        if (partsBinPanel.activeSelf != shouldBeVisible)
        {
            partsBinPanel.SetActive(shouldBeVisible);
            if (!shouldBeVisible)
            {
                ClearSelection();
            }
        }
    }

    private void SelectPart(Button clickedButton)
    {
        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                btn.GetComponent<Image>().color = defaultButtonColors[btn];
            }
        }

        clickedButton.GetComponent<Image>().color = highlightColor;
        selectedPartName = clickedButton.gameObject.name;
        isPartSelected = true;
        Debug.Log($"[Parts Bin] Selected Replacement Part: {selectedPartName}");
    }

    public void ClearSelection()
    {
        isPartSelected = false;
        selectedPartName = "";
        
        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                btn.GetComponent<Image>().color = defaultButtonColors[btn];
            }
        }
    }
}