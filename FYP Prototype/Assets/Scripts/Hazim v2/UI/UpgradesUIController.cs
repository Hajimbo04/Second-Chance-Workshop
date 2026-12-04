using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// PC Upgrades tab UI controller (L-26 / V2-L17 / V2-H09).
/// Supports either manually wired UpgradeRowUI entries OR automatic runtime row generation
/// inside listContainer so it can be set up in Unity in under 2 minutes.
/// </summary>
public class UpgradesUIController : MonoBehaviour
{
    [System.Serializable]
    public class UpgradeRowUI
    {
        public UpgradeType upgradeType = UpgradeType.FastScrewdriver1;
        public TMP_Text titleText;
        public TMP_Text descriptionText;
        public TMP_Text statusOrCostText;
        public Button buyButton;
        public TMP_Text buyButtonLabel;
    }

    [Header("Panel & Header References")]
    public GameObject upgradesPanel;
    public TMP_Text headerCashLevelText;
    public Button closeButton;

    [Header("Manual Rows (Optional — leave empty to auto-generate inside List Container)")]
    public List<UpgradeRowUI> manualRows = new List<UpgradeRowUI>();

    [Header("Auto-Generated List (Used when Manual Rows is empty)")]
    [Tooltip("VerticalLayoutGroup container where upgrade rows are spawned automatically.")]
    public Transform listContainer;
    [Tooltip("Optional reference Button to clone styling from when auto-generating rows.")]
    public Button styleTemplateButton;

    [Header("System References (Auto-found if null)")]
    public UpgradeManager upgradeManager;
    public SaveManager saveManager;

    private readonly List<UpgradeRowUI> runtimeRows = new List<UpgradeRowUI>();
    private bool isInitialized = false;
    private bool hasBeenOpened = false;

    private void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(ClosePanel);
        }
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradesChanged += RefreshUI;
        SaveManager.OnCashChanged += HandleCashOrXPChanged;
        SaveManager.OnWorkshopLevelUp += HandleLevelUp;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradesChanged -= RefreshUI;
        SaveManager.OnCashChanged -= HandleCashOrXPChanged;
        SaveManager.OnWorkshopLevelUp -= HandleLevelUp;
    }

    private void Start()
    {
        EnsureDependencies();
        BuildRowsIfNeeded();

        if (!hasBeenOpened && upgradesPanel != null)
        {
            upgradesPanel.SetActive(false);
        }
    }

    private void EnsureDependencies()
    {
        if (upgradeManager == null) upgradeManager = UpgradeManager.Instance != null ? UpgradeManager.Instance : FindFirstObjectByType<UpgradeManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
    }

    private void HandleCashOrXPChanged(int _) => RefreshUI();
    private void HandleLevelUp(int _, string __) => RefreshUI();

    public void OpenPanel()
    {
        hasBeenOpened = true;
        EnsureDependencies();
        BuildRowsIfNeeded();
        if (upgradesPanel != null) upgradesPanel.SetActive(true);
        RefreshUI();
    }

    public void ClosePanel()
    {
        if (upgradesPanel != null) upgradesPanel.SetActive(false);
    }

    private void BuildRowsIfNeeded()
    {
        if (isInitialized) return;
        isInitialized = true;

        if (manualRows != null && manualRows.Count > 0)
        {
            foreach (UpgradeRowUI row in manualRows)
            {
                if (row == null || row.buyButton == null) continue;
                UpgradeType capturedType = row.upgradeType;
                row.buyButton.onClick.RemoveAllListeners();
                row.buyButton.onClick.AddListener(() => OnBuyClicked(capturedType));
            }
            return;
        }

        if (listContainer == null || upgradeManager == null) return;

        foreach (UpgradeData data in upgradeManager.Catalog)
        {
            if (data == null) continue;
            UpgradeRowUI row = CreateRuntimeRow(data);
            runtimeRows.Add(row);
        }
    }

    private UpgradeRowUI CreateRuntimeRow(UpgradeData data)
    {
        GameObject rowObj = new GameObject($"UpgradeRow_{data.upgradeType}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(listContainer, false);

        Image bg = rowObj.GetComponent<Image>();
        bg.color = new Color(0.12f, 0.14f, 0.18f, 0.9f);

        LayoutElement rowLayout = rowObj.AddComponent<LayoutElement>();
        rowLayout.minHeight = 62f;
        rowLayout.preferredHeight = 64f;

        HorizontalLayoutGroup hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(12, 12, 6, 6);
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        // Text column
        GameObject infoObj = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup));
        infoObj.transform.SetParent(rowObj.transform, false);
        LayoutElement infoLayout = infoObj.AddComponent<LayoutElement>();
        infoLayout.flexibleWidth = 1f;
        VerticalLayoutGroup vlg = infoObj.GetComponent<VerticalLayoutGroup>();
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.spacing = 2f;

        TMP_Text title = CreateTMPText(infoObj.transform, "Title", data.displayName, 20f, FontStyles.Bold, Color.white);
        TMP_Text desc = CreateTMPText(infoObj.transform, "Desc", data.description, 14f, FontStyles.Normal, new Color(0.82f, 0.85f, 0.9f, 1f));

        // Buy button
        Button buyBtn;
        TMP_Text btnLabel;
        if (styleTemplateButton != null)
        {
            GameObject btnClone = Instantiate(styleTemplateButton.gameObject, rowObj.transform);
            btnClone.name = $"Buy_{data.upgradeType}";
            btnClone.SetActive(true);
            buyBtn = btnClone.GetComponent<Button>();
            buyBtn.onClick.RemoveAllListeners();
            btnLabel = btnClone.GetComponentInChildren<TMP_Text>();
            LayoutElement btnLE = btnClone.GetComponent<LayoutElement>() ?? btnClone.AddComponent<LayoutElement>();
            btnLE.minWidth = 150f;
            btnLE.preferredWidth = 160f;
        }
        else
        {
            GameObject btnObj = new GameObject($"Buy_{data.upgradeType}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(rowObj.transform, false);
            btnObj.GetComponent<Image>().color = new Color(0.18f, 0.55f, 0.30f, 1f);
            LayoutElement btnLE = btnObj.AddComponent<LayoutElement>();
            btnLE.minWidth = 150f;
            btnLE.preferredWidth = 160f;
            buyBtn = btnObj.GetComponent<Button>();
            btnLabel = CreateTMPText(btnObj.transform, "Label", $"Buy (${data.cashCost})", 16f, FontStyles.Bold, Color.white);
            btnLabel.alignment = TextAlignmentOptions.Center;
            RectTransform lblRect = btnLabel.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;
        }

        UpgradeType capturedType = data.upgradeType;
        buyBtn.onClick.AddListener(() => OnBuyClicked(capturedType));

        return new UpgradeRowUI
        {
            upgradeType = data.upgradeType,
            titleText = title,
            descriptionText = desc,
            statusOrCostText = null,
            buyButton = buyBtn,
            buyButtonLabel = btnLabel
        };
    }

    private static TMP_Text CreateTMPText(Transform parent, string name, string text, float size, FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void OnBuyClicked(UpgradeType type)
    {
        EnsureDependencies();
        if (upgradeManager == null) return;
        upgradeManager.TryPurchase(type);
        RefreshUI();
    }

    public void RefreshUI()
    {
        EnsureDependencies();
        if (upgradeManager == null) return;

        if (headerCashLevelText != null && saveManager != null && saveManager.currentData != null)
        {
            headerCashLevelText.text = $"Cash: ${saveManager.currentData.playerCash}  |  Lvl {saveManager.currentData.playerLevel} ({saveManager.CurrentTierName})";
        }

        List<UpgradeRowUI> activeRows = (manualRows != null && manualRows.Count > 0) ? manualRows : runtimeRows;
        foreach (UpgradeRowUI row in activeRows)
        {
            if (row == null) continue;
            UpgradeData data = upgradeManager.GetUpgradeData(row.upgradeType);
            if (data == null) continue;

            bool owned = upgradeManager.HasUpgrade(data.upgradeType);
            string blockReason = "";
            bool canBuy = !owned && upgradeManager.CanPurchase(data, out blockReason);
            if (owned) blockReason = "OWNED";

            if (row.titleText != null)
            {
                row.titleText.text = $"{data.displayName} (Lvl {data.requiredLevel})";
            }

            if (row.descriptionText != null)
            {
                row.descriptionText.text = data.description;
            }

            if (row.statusOrCostText != null)
            {
                row.statusOrCostText.text = owned
                    ? "<color=#66FF66>OWNED</color>"
                    : (canBuy ? $"${data.cashCost}" : $"<color=#FF7777>{blockReason}</color>");
            }

            if (row.buyButton != null)
            {
                row.buyButton.interactable = canBuy;
            }

            if (row.buyButtonLabel != null)
            {
                if (owned) row.buyButtonLabel.text = "OWNED";
                else if (canBuy) row.buyButtonLabel.text = $"BUY (${data.cashCost})";
                else row.buyButtonLabel.text = blockReason;
            }
        }
    }
}
