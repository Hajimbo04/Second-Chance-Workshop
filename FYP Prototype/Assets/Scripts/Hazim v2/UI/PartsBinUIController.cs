using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class PartsBinUIController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    public WorkshopViewManager viewManager;

    [Header("UI Elements")]
    public GameObject partsBinPanel;
    public List<Button> partButtons;

    [Header("Selected Part State")]
    public string selectedPartName = "";
    public bool isPartSelected = false;

    public Dictionary<string, int> inventoryCounts = new Dictionary<string, int>();
    public Dictionary<string, int> salvagedPartCounts = new Dictionary<string, int>();
    private Dictionary<Button, Color> defaultButtonColors = new Dictionary<Button, Color>();
    private Color highlightColor = Color.green;

    void Start()
    {
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (partsBinPanel != null)
        {
            partsBinPanel.SetActive(false);
        }
        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                defaultButtonColors[btn] = btn.GetComponent<Image>().color;
                inventoryCounts[btn.gameObject.name] = 0; 
                btn.onClick.AddListener(() => SelectPart(btn));
            }
        }
        UpdateButtonVisuals();
        CloseAndReset();
    }

    void Update()
    {
        if (stateManager == null || partsBinPanel == null) return;
        bool isValidPhase = !stateManager.IsCoverAttached() || stateManager.currentState == ItemState.InternalRepair || stateManager.currentState == ItemState.Reassembly;
        if (!isValidPhase && (partsBinPanel.activeSelf || isPartSelected))
        {
            CloseAndReset();
        }
    }

        public void AddPart(string partID)
    {
        partID = partID.Trim();
        if (inventoryCounts.ContainsKey(partID))
        {
            inventoryCounts[partID]++;
            UpdateButtonVisuals();
            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            if (drawer != null) drawer.SyncPhysicalInventory();
        }
        else
        {
            Debug.LogWarning($"[Parts Bin] Harvested part '{partID}', but no matching UI Button name was found in the Parts Bin!");
        }
    }

    public void AddSalvagedPart(string partID)
    {
        if (string.IsNullOrEmpty(partID)) return;
        partID = partID.Trim();
        if (!salvagedPartCounts.ContainsKey(partID))
        {
            salvagedPartCounts[partID] = 0;
        }
        salvagedPartCounts[partID]++;
        AddPart(partID);
    }

    public bool ConsumeSalvagedFlag(string partID)
    {
        if (string.IsNullOrEmpty(partID)) return false;
        partID = partID.Trim();
        if (salvagedPartCounts.TryGetValue(partID, out int count) && count > 0)
        {
            salvagedPartCounts[partID] = count - 1;
            return true;
        }
        return false;
    }

    public void ConsumePart(string partID)
    {
        partID = partID.Trim();
        if (inventoryCounts.ContainsKey(partID) && inventoryCounts[partID] > 0)
        {
            inventoryCounts[partID]--;
            if (salvagedPartCounts.TryGetValue(partID, out int salvCount) && salvCount > inventoryCounts[partID])
            {
                salvagedPartCounts[partID] = inventoryCounts[partID];
            }
            UpdateButtonVisuals();
            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            if (drawer != null) drawer.SyncPhysicalInventory();
        }
    }

    public void UpdateButtonVisuals()
    {
        foreach (Button btn in partButtons)
        {
            if (btn != null)
            {
                string id = btn.gameObject.name;
                int count = inventoryCounts.ContainsKey(id) ? inventoryCounts[id] : 0;
                btn.interactable = (count > 0); 
                TMP_Text txt = btn.GetComponentInChildren<TMP_Text>();
                if (txt != null)
                {
                    string baseName = txt.text.Split(" (x")[0];
                    txt.text = $"{baseName} (x{count})";
                }
            }
        }
    }

    private void SelectPart(Button clickedButton)
    {
        if (partsBinPanel != null && !partsBinPanel.activeSelf) return;
        string id = clickedButton.gameObject.name;
        if (inventoryCounts.ContainsKey(id) && inventoryCounts[id] <= 0)
        {
            Debug.LogWarning("You have 0 of this part! Roll a Salvage Locker or buy one from the Shop.");
            return;
        }
        foreach (Button btn in partButtons)
        {
            if (btn != null && defaultButtonColors.ContainsKey(btn))
            {
                btn.GetComponent<Image>().color = defaultButtonColors[btn];
            }
        }
        Image clickedImage = clickedButton.GetComponent<Image>();
        if (clickedImage != null) clickedImage.color = highlightColor;
        selectedPartName = id;
        isPartSelected = true;
        Debug.Log($"[Parts Bin] Selected Replacement Part: {selectedPartName}. Click the green GhostSocket on the item!");
    }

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
        if (partsBinPanel != null && partsBinPanel.activeSelf) partsBinPanel.SetActive(false);
        if (viewManager != null) viewManager.RefreshCursorState();
    }
}