using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Computer OS application panel for unlocking (with Eco-Points) and toggling
/// low-poly workshop decor props managed by WorkshopCustomizationManager.
/// </summary>
public class WorkshopCustomizationUIController : MonoBehaviour
{
    [Header("References")]
    public WorkshopCustomizationManager customizationManager;
    public WorkshopViewManager viewManager;
    public GameObject customizationPanel;

    [Header("Header UI")]
    [Tooltip("Displays the player's available Eco-Points (e.g., 'Eco-Points: 140 EP').")]
    public TMP_Text ecoPointsBalanceText;

    [System.Serializable]
    public struct DecorUIEntry
    {
        public TMP_Text nameText;
        public TMP_Text statusOrCostText;
        public Image previewImage;
        public Button actionButton;
        public TMP_Text actionButtonLabel;
    }

    [Header("Decor Cards")]
    public DecorUIEntry[] decorEntries = new DecorUIEntry[6];
    [Range(0.2f, 1f)]
    public float unaffordableButtonAlpha = 0.45f;

    private bool isPanelOpen = false;

    private void OnEnable()
    {
        WorkshopCustomizationManager.OnCustomizationChanged += HandleDataChanged;
        SaveManager.OnEcoPointsChanged += HandleEcoPointsChanged;
    }

    private void OnDisable()
    {
        WorkshopCustomizationManager.OnCustomizationChanged -= HandleDataChanged;
        SaveManager.OnEcoPointsChanged -= HandleEcoPointsChanged;
    }

    private void Start()
    {
        if (customizationManager == null) customizationManager = FindFirstObjectByType<WorkshopCustomizationManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        if (customizationPanel != null)
        {
            customizationPanel.SetActive(false);
        }

        for (int i = 0; i < decorEntries.Length; i++)
        {
            int index = i;
            if (decorEntries[i].actionButton != null)
            {
                decorEntries[i].actionButton.onClick.AddListener(() => OnActionClicked(index));
            }
        }
    }

    public void OpenPanel()
    {
        isPanelOpen = true;
        if (customizationPanel != null) customizationPanel.SetActive(true);
        RefreshUI();
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    public void ClosePanel()
    {
        isPanelOpen = false;
        if (customizationPanel != null) customizationPanel.SetActive(false);
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void HandleDataChanged()
    {
        if (isPanelOpen) RefreshUI();
    }

    private void HandleEcoPointsChanged(int newBalance)
    {
        if (isPanelOpen) RefreshUI();
    }

    public void RefreshUI()
    {
        if (customizationManager == null) customizationManager = FindFirstObjectByType<WorkshopCustomizationManager>();
        if (customizationManager == null) return;

        int ecoPoints = customizationManager.GetAvailableEcoPoints();
        if (ecoPointsBalanceText != null)
        {
            ecoPointsBalanceText.text = $"Available: <color=#4DF0FF><b>{ecoPoints} EP</b></color>";
        }

        List<WorkshopCustomizationManager.WorkshopDecorItem> catalog = customizationManager.decorCatalog;
        for (int i = 0; i < decorEntries.Length; i++)
        {
            DecorUIEntry entry = decorEntries[i];
            if (catalog != null && i < catalog.Count)
            {
                var item = catalog[i];
                bool unlocked = customizationManager.IsUnlocked(item.decorId);
                bool enabled = customizationManager.IsEnabled(item.decorId);
                bool canAfford = ecoPoints >= item.ecoPointCost;

                if (entry.nameText != null)
                {
                    entry.nameText.text = item.displayName;
                }

                if (entry.previewImage != null)
                {
                    if (item.previewIcon != null)
                    {
                        entry.previewImage.sprite = item.previewIcon;
                        entry.previewImage.preserveAspect = true;
                        entry.previewImage.enabled = true;
                    }
                    entry.previewImage.color = unlocked ? Color.white : new Color(0.65f, 0.72f, 0.68f, 0.85f);
                }

                if (entry.statusOrCostText != null)
                {
                    if (!unlocked)
                    {
                        string colorHex = canAfford ? "5CFF8A" : "FF4D5A";
                        entry.statusOrCostText.text = $"Cost: <color=#{colorHex}>{item.ecoPointCost} EP</color>";
                    }
                    else
                    {
                        entry.statusOrCostText.text = enabled
                            ? "<color=#5CFF8A>Displayed in Workshop</color>"
                            : "<color=#A8D4B5>Hidden</color>";
                    }
                }

                if (entry.actionButton != null)
                {
                    entry.actionButton.gameObject.SetActive(true);
                    bool interactable = unlocked || canAfford;
                    entry.actionButton.interactable = interactable;
                    CanvasGroup cg = entry.actionButton.GetComponent<CanvasGroup>();
                    if (cg != null)
                    {
                        cg.alpha = interactable ? 1f : unaffordableButtonAlpha;
                    }
                }

                if (entry.actionButtonLabel != null)
                {
                    if (!unlocked)
                    {
                        entry.actionButtonLabel.text = $"Unlock ({item.ecoPointCost} EP)";
                    }
                    else
                    {
                        entry.actionButtonLabel.text = enabled ? "Hide" : "Show";
                    }
                }
            }
            else
            {
                if (entry.nameText != null) entry.nameText.text = string.Empty;
                if (entry.statusOrCostText != null) entry.statusOrCostText.text = string.Empty;
                if (entry.actionButton != null) entry.actionButton.gameObject.SetActive(false);
            }
        }
    }

    private void OnActionClicked(int index)
    {
        if (customizationManager == null) customizationManager = FindFirstObjectByType<WorkshopCustomizationManager>();
        if (customizationManager == null || customizationManager.decorCatalog == null) return;
        if (index < 0 || index >= customizationManager.decorCatalog.Count) return;

        string id = customizationManager.decorCatalog[index].decorId;
        if (customizationManager.IsUnlocked(id))
        {
            customizationManager.ToggleDecor(id);
        }
        else
        {
            customizationManager.TryUnlockDecor(id);
        }

        RefreshUI();
    }
}
