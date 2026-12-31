using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class ShopItemEntry 
{ 
    public string partID; 
    [Tooltip("Optional human-readable display name (auto-mapped from partID if empty, e.g., 'NewCircuitBoard' -> 'Circuit Board').")]
    public string displayNameOverride;
    public int price; 
    [Tooltip("Optional pre-sliced part icon sprite from icons-sliced/parts/.")]
    public Sprite partIcon;
    public Image iconImage;
    public TMP_Text nameText;
    [Tooltip("Optional unit price text (e.g., '$25 each').")]
    public TMP_Text unitPriceText;
    public Button buyButton; 
    [Tooltip("Optional label inside Buy button showing live total (e.g., '$25', '$75').")]
    public TMP_Text buyButtonLabel;
    [Tooltip("Legacy combined price text (optional fallback).")]
    public TMP_Text priceText; 
    [Tooltip("The physical 3D prefab spawned in the world when purchased.")]
    public GameObject physicalPrefab;

    [Header("Multi-Buy Settings")]
    [Tooltip("Optional minus (-) button for decreasing quantity. Auto-generated beside Buy button if unassigned.")]
    public Button minusButton;
    [Tooltip("Optional plus (+) button for increasing quantity. Auto-generated beside Buy button if unassigned.")]
    public Button plusButton;
    [Tooltip("Optional quantity display text (e.g. '1', '3'). Auto-generated beside Buy button if unassigned.")]
    public TMP_Text quantityText;

    [HideInInspector] public int currentQuantity = 1;
}

public class ShopUIController : MonoBehaviour 
{ 
    [Header("System References")] 
    public SaveManager saveManager; 
    public PartsBinUIController partsBin; 
    public WorkshopViewManager viewManager;
    public ShopDeliveryChute deliveryChute;

    [Header("UI Elements")]
    public GameObject shopPanel;
    public TMP_Text currentCashText;
    [Tooltip("Optional status text showing how many items are currently on the delivery tray (auto-created if unassigned).")]
    public TMP_Text deliveryTrayStatusText;
    public Button closeShopButton;
    [Tooltip("If false, quantity stepper displays plain numbers ('1', '2') instead of 'x1', 'x2'.")]
    public bool showQuantityXPrefix = false;

    private static readonly Dictionary<string, string> PartDisplayNames = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "NewCircuitBoard", "Circuit Board" },
        { "CircuitBoard", "Circuit Board" },
        { "Circuit_Board", "Circuit Board" },
        { "Battery9V", "9V Battery" },
        { "9VBattery", "9V Battery" },
        { "Battery", "9V Battery" },
        { "TunerPCB", "Tuner PCB" },
        { "Tuner_PCB", "Tuner PCB" },
        { "SpeakerDriver", "Speaker Driver" },
        { "Speaker_Driver", "Speaker Driver" },
        { "AudioJack", "Audio Jack" },
        { "Audio_Jack", "Audio Jack" },
        { "Tape_DriveMotor", "Tape Drive Motor" },
        { "TapeDriveMotor", "Tape Drive Motor" },
        { "TapeMotor", "Tape Drive Motor" },
        { "HeatingCoil", "Heating Coil" },
        { "Heating_Coil", "Heating Coil" },
        { "SpringLatch", "Spring Latch" },
        { "Spring_Latch", "Spring Latch" }
    };

    public static string GetDisplayPartName(string partID, string overrideName = "")
    {
        if (!string.IsNullOrWhiteSpace(overrideName)) return overrideName.Trim();
        if (string.IsNullOrWhiteSpace(partID)) return "Part";

        string trimmed = partID.Trim();
        if (PartDisplayNames.TryGetValue(trimmed, out string mapped)) return mapped;

        string cleaned = Regex.Replace(trimmed, @"^New(?=[A-Z_])", "");
        cleaned = cleaned.Replace('_', ' ');
        cleaned = Regex.Replace(cleaned, @"(?<=[a-z0-9])(?=[A-Z])", " ");
        return Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    [Header("Shop Inventory")]
    public ShopItemEntry[] shopItems;
    private bool isShopOpen = false;

    void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (deliveryChute == null) deliveryChute = FindFirstObjectByType<ShopDeliveryChute>();

        if (shopPanel != null)
        {
            EnsureDeliveryTrayStatusText();
            shopPanel.SetActive(false);
        }
        if (closeShopButton != null)
        {
            closeShopButton.onClick.AddListener(ToggleShop);
        }

        foreach (ShopItemEntry item in shopItems)
        {
            if (item == null) continue;
            item.currentQuantity = 1;

            SetupMultiBuyControls(item);

            if (item.buyButton != null)
            {
                ShopItemEntry capturedItem = item;
                item.buyButton.onClick.AddListener(() => TryBuyPart(capturedItem));
            }
        }

        RefreshUI();
    }

    private void SetupMultiBuyControls(ShopItemEntry item)
    {
        if (item.buyButton == null) return;
        if (item.minusButton == null)
        {
            item.minusButton = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("MinusButton")?.GetComponent<Button>() 
                : null;
        }

        if (item.plusButton == null)
        {
            item.plusButton = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("PlusButton")?.GetComponent<Button>() 
                : null;
        }

        if (item.quantityText == null)
        {
            item.quantityText = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("QuantityText")?.GetComponent<TMP_Text>() 
                : null;
        }

        if (item.minusButton == null || item.plusButton == null)
        {
            CreateRuntimeQuantityControls(item);
        }
        else
        {
            item.minusButton.onClick.AddListener(() => ChangeQuantity(item, -1));
            item.plusButton.onClick.AddListener(() => ChangeQuantity(item, 1));
        }
    }

    private void CreateRuntimeQuantityControls(ShopItemEntry item)
    {
        Transform parentTransform = item.buyButton.transform.parent != null ? item.buyButton.transform.parent : item.buyButton.transform;
        GameObject container = new GameObject($"QtyContainer_{item.partID}", typeof(RectTransform));
        container.transform.SetParent(parentTransform, false);
        RectTransform cRect = container.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(100f, 30f);
        cRect.anchoredPosition = item.buyButton.GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, 35f);

        // Minus Button
        if (item.minusButton == null)
        {
            GameObject minusObj = Instantiate(item.buyButton.gameObject, container.transform);
            minusObj.name = "MinusButton";
            item.minusButton = minusObj.GetComponent<Button>();
            item.minusButton.onClick.RemoveAllListeners();
            RectTransform mRect = minusObj.GetComponent<RectTransform>();
            mRect.sizeDelta = new Vector2(25f, 25f);
            mRect.anchoredPosition = new Vector2(-35f, 0f);
            TMP_Text mText = minusObj.GetComponentInChildren<TMP_Text>();
            if (mText != null) { mText.text = "-"; mText.fontSize = 18f; }
            item.minusButton.onClick.AddListener(() => ChangeQuantity(item, -1));
        }

        // Quantity Label
        if (item.quantityText == null)
        {
            GameObject qtyObj = new GameObject("QuantityText", typeof(RectTransform));
            qtyObj.transform.SetParent(container.transform, false);
            RectTransform qRect = qtyObj.GetComponent<RectTransform>();
            qRect.sizeDelta = new Vector2(30f, 25f);
            qRect.anchoredPosition = new Vector2(0f, 0f);
            item.quantityText = qtyObj.AddComponent<TextMeshProUGUI>();
            item.quantityText.alignment = TextAlignmentOptions.Center;
            item.quantityText.fontSize = 16f;
            item.quantityText.color = Color.white;
            item.quantityText.text = "x1";
        }

        // Plus Button
        if (item.plusButton == null)
        {
            GameObject plusObj = Instantiate(item.buyButton.gameObject, container.transform);
            plusObj.name = "PlusButton";
            item.plusButton = plusObj.GetComponent<Button>();
            item.plusButton.onClick.RemoveAllListeners();
            RectTransform pRect = plusObj.GetComponent<RectTransform>();
            pRect.sizeDelta = new Vector2(25f, 25f);
            pRect.anchoredPosition = new Vector2(35f, 0f);
            TMP_Text pText = plusObj.GetComponentInChildren<TMP_Text>();
            if (pText != null) { pText.text = "+"; pText.fontSize = 18f; }
            item.plusButton.onClick.AddListener(() => ChangeQuantity(item, 1));
        }
    }

    private void ChangeQuantity(ShopItemEntry item, int delta)
    {
        if (item == null) return;
        item.currentQuantity = Mathf.Clamp(item.currentQuantity + delta, 1, 5);
        RefreshUI();
    }

    public void OpenPanel()
    {
        isShopOpen = true;
        if (shopPanel != null) shopPanel.SetActive(true);
        RefreshUI();
    }

    public void ClosePanel()
    {
        isShopOpen = false;
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    public void ToggleShop()
    {
        isShopOpen = !isShopOpen;
        if (shopPanel != null) shopPanel.SetActive(isShopOpen);
        if (isShopOpen) RefreshUI();
    }

    private void EnsureDeliveryTrayStatusText()
    {
        if (deliveryTrayStatusText != null || shopPanel == null) return;

        Transform parent = currentCashText != null && currentCashText.transform.parent != null
            ? currentCashText.transform.parent
            : shopPanel.transform;

        GameObject statusObj = new GameObject("DeliveryTrayStatusText", typeof(RectTransform));
        statusObj.transform.SetParent(parent, false);
        RectTransform rt = statusObj.GetComponent<RectTransform>();

        TMP_Text tmp = statusObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.fontSize = currentCashText != null ? Mathf.Max(14f, currentCashText.fontSize * 0.78f) : 16f;
        tmp.color = new Color(0.66f, 0.83f, 0.71f, 1f);
        tmp.raycastTarget = false;
        if (currentCashText != null && currentCashText.font != null)
        {
            tmp.font = currentCashText.font;
        }

        if (currentCashText != null)
        {
            RectTransform cashRt = currentCashText.rectTransform;
            rt.anchorMin = cashRt.anchorMin;
            rt.anchorMax = cashRt.anchorMax;
            rt.pivot = cashRt.pivot;
            rt.sizeDelta = new Vector2(Mathf.Max(340f, cashRt.sizeDelta.x), 28f);
            rt.anchoredPosition = cashRt.anchoredPosition + new Vector2(0f, -26f);
        }
        else
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(420f, 28f);
            rt.anchoredPosition = new Vector2(20f, -54f);
        }

        deliveryTrayStatusText = tmp;
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradesChanged += RefreshUI;
        ShopDeliveryChute.OnTrayChanged += RefreshUI;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradesChanged -= RefreshUI;
        ShopDeliveryChute.OnTrayChanged -= RefreshUI;
    }

    private int GetDiscountedUnitPrice(int basePrice)
    {
        float mult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetShopPriceMultiplier() : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(basePrice * mult));
    }

    private void TryBuyPart(ShopItemEntry item)
    {
        if (item == null || saveManager == null || deliveryChute == null) return;

        if (!deliveryChute.CanReceiveItem())
        {
            Debug.LogWarning("[Shop] Delivery Bay is full! Clear the current item off the delivery tray before buying another.");
            return;
        }

        int unitPrice = GetDiscountedUnitPrice(item.price);
        int totalCost = unitPrice * item.currentQuantity;
        if (saveManager.currentData.playerCash >= totalCost)
        {
            if (!deliveryChute.SpawnPurchasedItem(item.physicalPrefab, item.partID, item.currentQuantity))
            {
                return;
            }

            saveManager.AddCash(-totalCost);
            saveManager.SaveGame();

            Debug.Log($"[Shop] Successfully purchased {item.partID} (x{item.currentQuantity}) for ${totalCost}. Item delivered to the tray!");
            RefreshUI();
        }
        else
        {
            Debug.LogWarning($"[Shop] Insufficient Funds! You need ${totalCost} to buy {item.partID} (x{item.currentQuantity}). Complete more jobs!");
        }
    }

    private void RefreshUI()
    {
        if (saveManager != null && currentCashText != null)
        {
            currentCashText.text = $"Cash: ${saveManager.currentData.playerCash}";
        }

        int currentCash = saveManager != null ? saveManager.currentData.playerCash : 0;
        bool isBayFree = deliveryChute != null && deliveryChute.CanReceiveItem();
        bool hasHaggler = UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeType.Haggler);

        if (deliveryTrayStatusText != null && deliveryChute != null)
        {
            int count = deliveryChute.CurrentItemCount;
            int max = deliveryChute.MaxTrayItems;
            if (count >= max)
            {
                deliveryTrayStatusText.text = $"<color=#FF4D5A>Delivery Tray Full ({count}/{max}) — Collect packages from tray to buy more</color>";
            }
            else
            {
                deliveryTrayStatusText.text = $"Delivery Tray: <color=#5CFF8A>{count}/{max}</color> packages (Max {max} packages on tray at once)";
            }
        }

        foreach (ShopItemEntry item in shopItems)
        {
            if (item == null) continue;

            int unitPrice = GetDiscountedUnitPrice(item.price);
            int totalCost = unitPrice * item.currentQuantity;
            string discountTag = hasHaggler ? " <color=#5CFF8A>(-10%)</color>" : "";

            if (item.nameText != null)
            {
                item.nameText.text = GetDisplayPartName(item.partID, item.displayNameOverride);
            }

            if (item.iconImage != null && item.partIcon != null)
            {
                item.iconImage.sprite = item.partIcon;
                item.iconImage.preserveAspect = true;
            }

            if (item.unitPriceText != null)
            {
                item.unitPriceText.text = $"${unitPrice} each{discountTag}";
            }

            if (item.buyButtonLabel != null)
            {
                item.buyButtonLabel.text = $"${totalCost}";
            }

            if (item.priceText != null)
            {
                item.priceText.text = item.currentQuantity > 1 
                    ? $"${totalCost} (${unitPrice} x{item.currentQuantity}){discountTag}" 
                    : $"${unitPrice}{discountTag}";
            }

            if (item.quantityText != null)
            {
                item.quantityText.text = showQuantityXPrefix ? $"x{item.currentQuantity}" : item.currentQuantity.ToString();
            }

            if (item.minusButton != null)
            {
                item.minusButton.interactable = (item.currentQuantity > 1);
            }

            if (item.plusButton != null)
            {
                item.plusButton.interactable = (item.currentQuantity < 5);
            }

            if (item.buyButton != null)
            {
                item.buyButton.interactable = (currentCash >= totalCost && isBayFree);
            }
        }
    }
}
