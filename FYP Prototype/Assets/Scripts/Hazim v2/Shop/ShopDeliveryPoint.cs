using System;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class ShopDeliveryPoint : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Daily Assignment")]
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

    [Header("Optional Custom Paint Bonus")]
    [Tooltip("Extra cash awarded when the player spray-paints an item (coverage >= 85%) on a non-CustomPaintColor job.")]
    [Min(0)] public int optionalPaintBonusCash = 20;
    [Tooltip("Extra Eco-Points awarded for optional custom spray-painting.")]
    [Min(0)] public int optionalPaintBonusEcoPoints = 10;

    [Header("Unrepaired Delivery Penalty")]
    [Tooltip("Cash deducted when delivering a customer job item whose broken internal parts were never replaced.")]
    [Min(0)] public int unfixedDeliveryCashPenalty = 25;

    [Header("Events (Audio / UI Hooks)")]
    public UnityEvent onDeliveredSuccess;
    public UnityEvent onWrongShopError;

    public static event Action<ShopDeliveryPoint, ItemData, int, int, float> OnJobDelivered;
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
        if (assignedShop != DeliveryShopType.None && isActiveToday)
        {
            ApplyVisuals();
        }
    }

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

        GameObject itemObj = held.gameObject;
        carryController.ForceClearHeldItem(destroyItem: false);

        int cashEarned = 0;
        int xpEarned = 0;
        float qualityPercent = 100f;
        string grade = "A";
        bool leveledUp = false;

        EvaluateStandaloneDelivery(itemObj, data, out cashEarned, out xpEarned, out qualityPercent, out grade, out leveledUp);

        OnJobDelivered?.Invoke(this, data, cashEarned, xpEarned, qualityPercent);
        if (cashEarned < 0)
        {
            onWrongShopError?.Invoke();
        }
        else
        {
            onDeliveredSuccess?.Invoke();
        }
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

    private void EvaluateStandaloneDelivery(
        GameObject deliveredItem,
        ItemData itemData,
        out int cashEarned,
        out int xpEarned,
        out float qualityPercent,
        out string grade,
        out bool leveledUp)
    {
        SaveManager save = FindFirstObjectByType<SaveManager>();
        EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();
        JobManager jm = FindFirstObjectByType<JobManager>();

        ItemStateManager state = deliveredItem.GetComponent<ItemStateManager>();
        SurfaceCleaning cleaning = deliveredItem.GetComponent<SurfaceCleaning>();
        SurfacePainting painting = deliveredItem.GetComponent<SurfacePainting>();

        bool partsInstalled = state == null || state.AreAllInternalPartsInstalled();
        bool coverAttached = state == null || state.IsCoverAttached();
        bool boltsSecured = state == null || state.AreAllBoltsSecured();
        float cleanScore = cleaning != null ? Mathf.Clamp01(cleaning.cleanProgress) : 1f;

        int earnedEcoPoints = 0;
        leveledUp = false;

        if (!partsInstalled)
        {
            qualityPercent = 0f;
            grade = "F (Unrepaired)";
            cashEarned = -Mathf.Max(0, unfixedDeliveryCashPenalty);
            xpEarned = 0;

            if (itemData != null)
            {
                itemData.lastUpcycleCompleted = false;
                itemData.lastCustomPaintBonusApplied = false;
                itemData.lastCustomPaintBonusCash = 0;
            }

            if (save != null)
            {
                if (cashEarned != 0) save.AddCash(cashEarned);
                save.UpdateAccreditationHUD();
            }

            Debug.LogWarning($"[Shop Delivery] Unrepaired item delivered (broken internal parts not replaced)! Penalty applied: {cashEarned} Cash.");
        }
        else
        {
            float assemblyScore = (partsInstalled ? 0.45f : 0f) + (coverAttached ? 0.15f : 0f) + (boltsSecured ? 0.15f : 0f);
            float surfaceScore = cleanScore * 0.25f;

            qualityPercent = Mathf.Clamp((assemblyScore + surfaceScore) * 100f, 0f, 100f);
            float qualityMultiplier = qualityPercent / 100f;
            bool isPartial = !partsInstalled || !coverAttached || !boltsSecured;

            if (isPartial) grade = qualityPercent >= 50f ? "C (Partial Repair)" : "D (Incomplete Repair)";
            else if (qualityPercent >= 95f) grade = "A+";
            else if (qualityPercent >= 85f) grade = "A";
            else if (qualityPercent >= 70f) grade = "B";
            else if (qualityPercent >= 50f) grade = "C";
            else grade = "D";

            int basePay = itemData != null ? Mathf.Max(10, itemData.basePayout) : 65;
            int baseXP = itemData != null ? Mathf.Max(10, itemData.baseXPReward) : 100;
            float partialPenaltyFactor = isPartial ? 0.6f : 1f;

            cashEarned = Mathf.Max(5, Mathf.RoundToInt(basePay * qualityMultiplier * partialPenaltyFactor));
            xpEarned = qualityPercent > 5f ? Mathf.Max(10, Mathf.RoundToInt(baseXP * qualityMultiplier * partialPenaltyFactor)) : 0;
            earnedEcoPoints = Mathf.RoundToInt((itemData != null ? itemData.ecoPointsReward : 50) * qualityMultiplier);

            bool upcycleCompleted = EvaluateUpcycleChallenge(itemData, state, painting, partsInstalled, isPartial, qualityPercent);
            bool hasCustomPaint = painting != null && (painting.isPainted || painting.paintProgress >= 0.85f);
            bool wonCustomPaintUpcycle = upcycleCompleted && itemData != null && itemData.upcycleChallenge == UpcycleChallengeType.CustomPaintColor;

            if (itemData != null)
            {
                itemData.lastUpcycleCompleted = upcycleCompleted;
                itemData.lastCustomPaintBonusApplied = false;
                itemData.lastCustomPaintBonusCash = 0;
            }
            if (upcycleCompleted && itemData != null)
            {
                float mult = Mathf.Max(1f, itemData.upcycleRewardMultiplier);
                cashEarned = Mathf.RoundToInt(cashEarned * mult);
                xpEarned = Mathf.RoundToInt(xpEarned * mult);
                earnedEcoPoints += Mathf.Max(0, itemData.upcycleBonusEcoPoints);
                Debug.Log($"[Upcycle Challenge] COMPLETED ({itemData.upcycleChallenge})! Applied {mult:F1}x Cash & XP and +{itemData.upcycleBonusEcoPoints} EP.");
            }

            if (hasCustomPaint && !wonCustomPaintUpcycle && optionalPaintBonusCash > 0)
            {
                cashEarned += optionalPaintBonusCash;
                earnedEcoPoints += Mathf.Max(0, optionalPaintBonusEcoPoints);
                if (itemData != null)
                {
                    itemData.lastCustomPaintBonusApplied = true;
                    itemData.lastCustomPaintBonusCash = optionalPaintBonusCash;
                }
                Debug.Log($"[Custom Paint Bonus] Applied +${optionalPaintBonusCash} Cash and +{optionalPaintBonusEcoPoints} EP for optional custom paint finish.");
            }

            if (save != null)
            {
                save.AddCash(cashEarned);
                if (xpEarned > 0) leveledUp = save.AddXP(xpEarned);
                if (earnedEcoPoints != 0) save.AddEcoPoints(earnedEcoPoints, saveImmediately: false);
                save.UpdateAccreditationHUD();
            }

            if (eco != null)
            {
                eco.TriggerFinalApplianceSave(deliveredItem, Mathf.Max(0.25f, qualityMultiplier));
            }
        }

        DisassemblyController disasm = deliveredItem.GetComponent<DisassemblyController>();
        if (disasm != null) disasm.SweepDetachedParts();

        ItemPickupController pickup = deliveredItem.GetComponent<ItemPickupController>();
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (pickup != null && (zone.currentItem == pickup || zone.customerItem == pickup))
            {
                zone.ClearOccupancy(pickup);
            }
        }

        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && (tm.itemController == null || tm.itemController.gameObject == deliveredItem))
        {
            tm.UnequipTool();
            tm.itemController = null;
            tm.stateManager = null;
        }

        Destroy(deliveredItem);

        if (jm != null) jm.ClearActiveJob();
        if (partsInstalled && ShiftTimerManager.Instance != null) ShiftTimerManager.Instance.RecordJobDelivered();
        if (save != null) save.SaveGame();
    }

    private static bool EvaluateUpcycleChallenge(
        ItemData itemData,
        ItemStateManager state,
        SurfacePainting painting,
        bool partsInstalled,
        bool isPartial,
        float qualityPercent)
    {
        if (itemData == null || !itemData.IsUpcycleChallenge) return false;

        switch (itemData.upcycleChallenge)
        {
            case UpcycleChallengeType.CustomPaintColor:
                if (painting == null) return false;
                bool enoughPaint = painting.isPainted || painting.paintProgress >= 0.85f;
                if (!enoughPaint) return false;
                Color applied = painting.hasSprayedColor ? painting.lastSprayedColor : painting.paintColor;
                float colorDist = Vector3.Distance(
                    new Vector3(applied.r, applied.g, applied.b),
                    new Vector3(itemData.targetPaintColor.r, itemData.targetPaintColor.g, itemData.targetPaintColor.b));
                return colorDist <= 0.25f;

            case UpcycleChallengeType.SalvagePartOnly:
                return partsInstalled && state != null && state.usedSalvagedDonorPart;

            case UpcycleChallengeType.ShowroomQuality:
                return !isPartial && qualityPercent >= 95f;

            default:
                return false;
        }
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
