using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class ShopItemEntry 
{ 
    public string partID; 
    public int price; 
    public Button buyButton; 
    public TMP_Text priceText; 
    [Tooltip("The physical 3D prefab spawned in the world when purchased.")]
    public GameObject physicalPrefab;

    [Header("Feature 16: Multi-Buy Settings")]
    [Tooltip("Optional minus (-) button for decreasing quantity. Auto-generated beside Buy button if unassigned.")]
    public Button minusButton;
    [Tooltip("Optional plus (+) button for increasing quantity. Auto-generated beside Buy button if unassigned.")]
    public Button plusButton;
    [Tooltip("Optional quantity display text (e.g. 'x1', 'x3'). Auto-generated beside Buy button if unassigned.")]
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
    public Button closeShopButton;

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

        // Auto-wire or auto-create '-' button
        if (item.minusButton == null)
        {
            item.minusButton = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("MinusButton")?.GetComponent<Button>() 
                : null;
        }

        // Auto-wire or auto-create '+' button
        if (item.plusButton == null)
        {
            item.plusButton = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("PlusButton")?.GetComponent<Button>() 
                : null;
        }

        // Auto-wire quantity text
        if (item.quantityText == null)
        {
            item.quantityText = item.buyButton.transform.parent != null 
                ? item.buyButton.transform.parent.Find("QuantityText")?.GetComponent<TMP_Text>() 
                : null;
        }

        // If manual UI buttons were not added to the scene canvas, instantiate clean runtime controls adjacent to the buy button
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
        
        // Container for minus, text, plus
        GameObject container = new GameObject($"QtyContainer_{item.partID}", typeof(RectTransform));
        container.transform.SetParent(parentTransform, false);
        RectTransform cRect = container.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(100f, 30f);

        // Position slightly above or to the left of Buy button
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

    private void OnEnable()
    {
        UpgradeManager.OnUpgradesChanged += RefreshUI;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradesChanged -= RefreshUI;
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
            saveManager.AddCash(-totalCost);
            saveManager.SaveGame();
            
            deliveryChute.SpawnPurchasedItem(item.physicalPrefab, item.partID, item.currentQuantity);
            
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

        foreach (ShopItemEntry item in shopItems)
        {
            if (item == null) continue;

            int unitPrice = GetDiscountedUnitPrice(item.price);
            int totalCost = unitPrice * item.currentQuantity;

            if (item.priceText != null)
            {
                string discountTag = hasHaggler ? " <color=#66FF66>(-10%)</color>" : "";
                item.priceText.text = item.currentQuantity > 1 
                    ? $"${totalCost} (${unitPrice} x{item.currentQuantity}){discountTag}" 
                    : $"${unitPrice}{discountTag}";
            }

            if (item.quantityText != null)
            {
                item.quantityText.text = $"x{item.currentQuantity}";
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
