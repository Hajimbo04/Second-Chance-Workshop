using System;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

/// <summary>
/// Exterior street delivery marker (V2-L09 / V2-H07 / V2-H08).
/// Placed at generic drop-off points along the street. DailyDeliveryManager randomly
/// enables 4 markers per day and assigns each to one of the 4 job shops with its color.
/// </summary>
public class ShopDeliveryPoint : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Daily Assignment (Auto-set by DailyDeliveryManager)")]
    [Tooltip("If false, DailyDeliveryManager will leave this marker's assignedShop untouched.")]
    public bool allowRandomDailyAssignment = true;
    public DeliveryShopType assignedShop = DeliveryShopType.None;
    public string shopDisplayName = "";
    public string expectedItemName = "";
    public Color markerColor = Color.white;
    public bool isActiveToday = false;

    [Header("Visuals (All Optional / Null-Safe)")]
    [Tooltip("Root visual object (beacon, pillar, ring, sign) toggled active/inactive each day. Defaults to child renderers if null.")]
    public GameObject activeVisualRoot;
    [Tooltip("Renderers tinted with markerColor using MaterialPropertyBlock. Auto-found in children if empty.")]
    public Renderer[] colorTintRenderers;
    [Tooltip("Optional Light tinted with markerColor.")]
    public Light markerLight;
    [Tooltip("Optional world-space TMP_Text displaying shop name & item type.")]
    public TMP_Text worldSignText;
    [Tooltip("Multiply markerColor for subtle emission glow if the material supports _EmissionColor.")]
    [Min(0f)] public float emissionIntensity = 0.5f;

    [Header("Interaction")]
    public KeyCode deliverKey = KeyCode.E;
    public float feedbackDuration = 3.0f;

    [Header("Events (Audio / UI Hooks)")]
    public UnityEvent onDeliveredSuccess;
    public UnityEvent onWrongShopError;

    /// <summary>Fired when a customer item is delivered: (point, itemData, cashEarned, xpEarned, qualityPercent)</summary>
    public static event Action<ShopDeliveryPoint, ItemData, int, int, float> OnJobDelivered;
    /// <summary>Fired when the player tries to deliver an item to the wrong shop marker.</summary>
    public static event Action<ShopDeliveryPoint, ItemData> OnWrongShopAttempt;

    private bool playerInsideTrigger = false;
    private Collider[] markerColliders;
    private MaterialPropertyBlock propBlock;

    public bool IsPlayerInside => playerInsideTrigger;

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();
        markerColliders = GetComponentsInChildren<Collider>(true);

        if (colorTintRenderers == null || colorTintRenderers.Length == 0)
        {
            colorTintRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }

    private void Start()
    {
        // If no DailyDeliveryManager exists in the scene and a shop was manually assigned, apply visuals
        if (assignedShop != DeliveryShopType.None && isActiveToday)
        {
            ApplyVisuals();
        }
    }

    /// <summary>
    /// Configures this marker for the current day. Called by DailyDeliveryManager.
    /// </summary>
    public void ConfigureForDay(bool active, DeliveryShopType shop, string displayName, string itemName, Color color)
    {
        isActiveToday = active;
        assignedShop = active ? shop : DeliveryShopType.None;
        shopDisplayName = active ? displayName : "";
        expectedItemName = active ? itemName : "";
        markerColor = active ? color : Color.white;
        playerInsideTrigger = false;

        ApplyVisuals();
    }

    public void SetActiveForDay(bool active)
    {
        isActiveToday = active;
        if (!active)
        {
            assignedShop = DeliveryShopType.None;
            playerInsideTrigger = false;
        }
        ApplyVisuals();
    }

    public void ApplyVisuals()
    {
        if (activeVisualRoot != null && activeVisualRoot != gameObject)
        {
            activeVisualRoot.SetActive(isActiveToday);
        }
        else if (colorTintRenderers != null)
        {
            foreach (Renderer r in colorTintRenderers)
            {
                if (r != null) r.enabled = isActiveToday;
            }
        }

        if (markerColliders != null)
        {
            foreach (Collider col in markerColliders)
            {
                if (col != null) col.enabled = isActiveToday;
            }
        }

        if (markerLight != null)
        {
            markerLight.enabled = isActiveToday;
            markerLight.color = markerColor;
        }

        if (worldSignText != null)
        {
            worldSignText.gameObject.SetActive(isActiveToday);
            if (isActiveToday)
            {
                string label = string.IsNullOrWhiteSpace(shopDisplayName)
                    ? ItemData.GetDefaultShopName(assignedShop)
                    : shopDisplayName;
                string itemLine = !string.IsNullOrWhiteSpace(expectedItemName) ? $"\n({expectedItemName})" : "";
                worldSignText.text = $"{label}{itemLine}";
                worldSignText.color = markerColor;
            }
        }

        if (isActiveToday && colorTintRenderers != null)
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            foreach (Renderer r in colorTintRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, markerColor);
                propBlock.SetColor(ColorId, markerColor);
                propBlock.SetColor(EmissionColorId, markerColor * emissionIntensity);
                r.SetPropertyBlock(propBlock);
            }
        }
    }

    public string GetDisplayName()
    {
        return !string.IsNullOrWhiteSpace(shopDisplayName)
            ? shopDisplayName
            : ItemData.GetDefaultShopName(assignedShop);
    }

    public string GetPromptForPlayer(PlayerCarryController carryController)
    {
        if (!isActiveToday || assignedShop == DeliveryShopType.None) return "";

        string hex = ColorUtility.ToHtmlStringRGB(markerColor);
        string shopLabel = $"<color=#{hex}>{GetDisplayName()}</color>";

        if (carryController == null || !carryController.isCarrying || carryController.HeldItem == null)
        {
            string itemHint = !string.IsNullOrWhiteSpace(expectedItemName) ? $" ({expectedItemName} Drop-Off)" : "";
            return $"{shopLabel}{itemHint}";
        }

        ItemPickupController held = carryController.HeldItem;
        if (!held.isCustomerItem)
        {
            return $"Only customer repair items can be delivered to {shopLabel}";
        }

        ItemData data = GetItemData(held.gameObject);
        string itemName = data != null ? data.itemName : held.gameObject.name.Replace("(Clone)", "").Trim();

        if (data != null && data.destinationShop != DeliveryShopType.None && data.destinationShop != assignedShop)
        {
            string correctHex = data.GetMarkerColorHex();
            string correctShop = data.GetDestinationShopDisplayName();
            return $"<color=#FF5555>Wrong shop!</color> Deliver {itemName} to <color=#{correctHex}>{correctShop}</color>";
        }

        return $"Press [{deliverKey}] to Deliver {itemName} to {shopLabel}";
    }

    /// <summary>
    /// Attempts to deliver the player's currently carried customer item at this marker.
    /// Returns true if delivered, false if wrong shop or invalid item.
    /// </summary>
    public bool TryDeliverHeldItem(PlayerCarryController carryController, FPCRaycaster raycaster = null)
    {
        if (!isActiveToday || assignedShop == DeliveryShopType.None) return false;
        if (carryController == null || !carryController.isCarrying || carryController.HeldItem == null) return false;

        ItemPickupController held = carryController.HeldItem;
        if (!held.isCustomerItem)
        {
            ShowFeedback(raycaster, "<color=#FF5555>Only customer repair items can be delivered here!</color>");
            onWrongShopError?.Invoke();
            return false;
        }

        ItemData data = GetItemData(held.gameObject);
        if (data != null && data.destinationShop != DeliveryShopType.None && data.destinationShop != assignedShop)
        {
            string correctHex = data.GetMarkerColorHex();
            string correctShop = data.GetDestinationShopDisplayName();
            ShowFeedback(raycaster, $"<color=#FF5555>Wrong Shop!</color> Deliver {data.itemName} to <color=#{correctHex}>{correctShop}</color>");
            OnWrongShopAttempt?.Invoke(this, data);
            onWrongShopError?.Invoke();
            return false;
        }

        // Release from player's hands without destroying yet so RepairSummaryUIController can inspect state
        GameObject itemObj = held.gameObject;
        carryController.ForceClearHeldItem(destroyItem: false);

        RepairSummaryUIController summary = FindFirstObjectByType<RepairSummaryUIController>();
        int cashEarned = 0;
        int xpEarned = 0;
        float qualityPercent = 100f;
        string grade = "A";
        bool leveledUp = false;

        if (summary != null)
        {
            summary.EvaluateExteriorDelivery(itemObj, data, out cashEarned, out xpEarned, out qualityPercent, out grade, out leveledUp);
        }
        else
        {
            // Safe fallback if RepairSummaryUIController isn't in scene
            cashEarned = data != null ? data.basePayout : 65;
            xpEarned = data != null ? data.baseXPReward : 100;
            SaveManager save = FindFirstObjectByType<SaveManager>();
            if (save != null)
            {
                save.AddCash(cashEarned);
                leveledUp = save.AddXP(xpEarned);
                save.SaveGame();
            }
            EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();
            if (eco != null) eco.TriggerFinalApplianceSave(itemObj, 1f);
            JobManager jm = FindFirstObjectByType<JobManager>();
            if (jm != null) jm.ClearActiveJob();
            if (ShiftTimerManager.Instance != null) ShiftTimerManager.Instance.RecordJobDelivered();
            Destroy(itemObj);
        }

        string levelUpTag = leveledUp ? " | <color=#FFD700>LEVEL UP!</color>" : "";
        string payoutMsg = $"<color=#66FF66>Delivered to {GetDisplayName()}!</color> +${cashEarned} | +{xpEarned} XP ({qualityPercent:F0}% {grade}){levelUpTag}";
        ShowFeedback(raycaster, payoutMsg);

        OnJobDelivered?.Invoke(this, data, cashEarned, xpEarned, qualityPercent);
        onDeliveredSuccess?.Invoke();
        return true;
    }

    private void ShowFeedback(FPCRaycaster raycaster, string message)
    {
        if (raycaster == null) raycaster = FindFirstObjectByType<FPCRaycaster>();
        if (raycaster != null)
        {
            raycaster.SetTimedExternalPrompt(message, feedbackDuration);
        }
    }

    private static ItemData GetItemData(GameObject itemObj)
    {
        if (itemObj == null) return null;
        ItemDataHandler handler = itemObj.GetComponent<ItemDataHandler>();
        if (handler != null && handler.loadedData != null) return handler.loadedData;

        JobManager jm = FindFirstObjectByType<JobManager>();
        if (jm != null && jm.currentActiveItem == itemObj && jm.CurrentActiveJobData != null)
            return jm.CurrentActiveJobData;

        return null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveToday) return;
        if (other.GetComponentInParent<FirstPersonController>() != null)
        {
            playerInsideTrigger = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<FirstPersonController>() != null)
        {
            playerInsideTrigger = false;
        }
    }
}
