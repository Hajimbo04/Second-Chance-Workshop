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
}

public class ShopUIController : MonoBehaviour
{
    [Header("System References")]
    public SaveManager saveManager;
    public PartsBinUIController partsBin;
    public WorkshopViewManager viewManager;

    [Header("UI Elements")]
    public GameObject shopPanel;
    public TMP_Text currentCashText;
    public Button closeShopButton;

    [Header("Shop Inventory (Phase 12.2)")]
    public ShopItemEntry[] shopItems;

    private bool isShopOpen = false;

    void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        if (closeShopButton != null)
        {
            closeShopButton.onClick.AddListener(ToggleShop);
        }

        // Dynamically wire up all the buy buttons
        foreach (ShopItemEntry item in shopItems)
        {
            if (item.buyButton != null)
            {
                string id = item.partID;
                int cost = item.price;
                item.buyButton.onClick.AddListener(() => TryBuyPart(id, cost));
                
                if (item.priceText != null)
                {
                    item.priceText.text = $"${cost}";
                }
            }
        }
    }

    void Update()
    {
        // Press '4' to open the Parts Shop!
        if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            ToggleShop();
        }
    }

    public void ToggleShop()
    {
        isShopOpen = !isShopOpen;
        if (shopPanel != null)
        {
            shopPanel.SetActive(isShopOpen);
        }

        if (isShopOpen)
        {
            RefreshUI();
        }

        // Let the ViewManager handle freeing the cursor!
        if (viewManager != null)
        {
            viewManager.RefreshCursorState();
        }
        else
        {
            Cursor.lockState = isShopOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isShopOpen;
        }
    }

    private void TryBuyPart(string partID, int cost)
    {
        if (saveManager == null || partsBin == null) return;

        if (saveManager.currentData.playerCash >= cost)
        {
            // 1. Deduct Cash
            saveManager.currentData.playerCash -= cost;
            saveManager.SaveGame();

            // 2. Add to Inventory
            partsBin.AddPart(partID);

            Debug.Log($"[Shop] Successfully purchased {partID} for ${cost}. Added to Parts Bin!");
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

        // Dynamically enable/disable buttons based on affordability
        if (saveManager != null)
        {
            int currentCash = saveManager.currentData.playerCash;
            foreach (ShopItemEntry item in shopItems)
            {
                if (item.buyButton != null)
                {
                    item.buyButton.interactable = (currentCash >= item.price);
                }
            }
        }
    }
}