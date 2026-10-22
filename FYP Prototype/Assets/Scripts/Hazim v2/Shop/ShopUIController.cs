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
            if (item.buyButton != null)
            {
                string id = item.partID;
                int cost = item.price;
                GameObject prefab = item.physicalPrefab;
                item.buyButton.onClick.AddListener(() => TryBuyPart(id, cost, prefab));
                if (item.priceText != null)
                {
                    item.priceText.text = $"${cost}";
                }
            }
        }
    }

    // Retaining your Phase 3 OS Logic hooks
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

    private void TryBuyPart(string partID, int cost, GameObject physicalPrefab)
    {
        if (saveManager == null || deliveryChute == null) return;

        // Check if Delivery Bay is full (Solution A Queue System)
        if (!deliveryChute.CanReceiveItem())
        {
            Debug.LogWarning("[Shop] Delivery Bay is full! Clear the current item off the delivery tray before buying another.");
            return;
        }

        if (saveManager.currentData.playerCash >= cost)
        {
            saveManager.currentData.playerCash -= cost;
            saveManager.SaveGame();
            
            // Spawn physical item on the delivery tray instead of instantly adding to inventory
            deliveryChute.SpawnPurchasedItem(physicalPrefab, partID);
            
            Debug.Log($"[Shop] Successfully purchased {partID} for ${cost}. Item delivered to the tray!");
            RefreshUI();
        }
        else
        {
            Debug.LogWarning($"[Shop] Insufficient Funds! You need ${cost} to buy {partID}. Complete more jobs!");
        }
    }

    private void RefreshUI()
    {
        if (saveManager != null && currentCashText != null)
        {
            currentCashText.text = $"Cash: ${saveManager.currentData.playerCash}";
        }
        if (saveManager != null && deliveryChute != null)
        {
            int currentCash = saveManager.currentData.playerCash;
            bool isBayFree = deliveryChute.CanReceiveItem();

            foreach (ShopItemEntry item in shopItems)
            {
                if (item.buyButton != null)
                {
                    // Disable buy buttons if player lacks funds OR if the delivery bay is currently occupied
                    item.buyButton.interactable = (currentCash >= item.price && isBayFree);
                }
            }
        }
    }
}