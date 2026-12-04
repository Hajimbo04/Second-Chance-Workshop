using UnityEngine;

/// <summary>
/// Identifies the destination shop / delivery category for each Level 2 job item.
/// </summary>
public enum DeliveryShopType
{
    None = 0,
    CornerKitchen = 1,   // Toaster
    RetroSound = 2,      // Radio
    PocketAudio = 3,     // Walkman
    SunnyToyCorner = 4   // Toy Box
}

[CreateAssetMenu(fileName = "New Repair Item", menuName = "FYP/Repair Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Basic Info")]
    public string itemName = "Generic Electronic";
    [TextArea(2, 4)]
    public string itemDescription = "An item in need of repair.";

    [Header("Restoration Settings")]
    [Tooltip("Starting dirt value (0 = clean, 1 = filthy). PCG script can randomize this.")]
    [Range(0f, 1f)]
    public float startingDirtLevel = 1.0f;

    [Tooltip("How many bolts should spawn (The prototype currently supports up to whatever is manually placed as children).")]
    public int boltCount = 4;

    [Header("Internal Repair Data")]
    [Tooltip("Name of the part that the PCG algorithm determined is broken.")]
    public string brokenPartID = "Capacitor_A";

    [Tooltip("Amount of Eco-Points rewarded for successfully replacing this part.")]
    public int ecoPointsReward = 50;

    [Header("Delivery & Payout (V2-L15 / V2-L08)")]
    [Tooltip("Which shop / daily delivery marker accepts this repaired item.")]
    public DeliveryShopType destinationShop = DeliveryShopType.CornerKitchen;

    [Tooltip("Display name of the destination shop shown in UI and on markers.")]
    public string destinationShopName = "Corner Kitchen & Home";

    [Tooltip("Color applied to this shop's active delivery marker and UI badge.")]
    public Color markerColor = new Color(1f, 0.549f, 0f, 1f);

    [Tooltip("Base cash payout for a 100% quality repair.")]
    [Min(1)]
    public int basePayout = 65;

    [Tooltip("Base XP awarded for a 100% quality repair.")]
    [Min(1)]
    public int baseXPReward = 100;

    [Header("Eco-Ledger Metrics (H-26 / L-24)")]
    [Tooltip("E-waste mass diverted from landfill (kg).")]
    [Min(0f)]
    public float eWasteSavedKg = 1.5f;

    [Tooltip("Estimated carbon offset (kg CO2e).")]
    [Min(0f)]
    public float carbonSavedKg = 6.3f;

    [Tooltip("Estimated usable product lifespan extended (years).")]
    [Min(0f)]
    public float lifespanAddedYears = 3.0f;

    [TextArea(1, 3)]
    [Tooltip("One-line justification for the FYP paper.")]
    public string ecoJustification = "";

    [Header("Spawning")]
    [Tooltip("The PREFAB asset spawned for this item. If empty, JobManager's default itemPrefab is used.")]
    public GameObject itemPrefab;

    public string GetDestinationShopDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(destinationShopName))
            return destinationShopName;

        return GetDefaultShopName(destinationShop);
    }

    public string GetMarkerColorHex()
    {
        return ColorUtility.ToHtmlStringRGB(markerColor);
    }

    public static string GetDefaultShopName(DeliveryShopType shop)
    {
        switch (shop)
        {
            case DeliveryShopType.CornerKitchen: return "Corner Kitchen & Home";
            case DeliveryShopType.RetroSound: return "Retro Sound & Hi-Fi";
            case DeliveryShopType.PocketAudio: return "Pocket Audio Depot";
            case DeliveryShopType.SunnyToyCorner: return "Sunny Toy Corner";
            default: return "Unassigned Shop";
        }
    }

    public static Color GetDefaultShopColor(DeliveryShopType shop)
    {
        switch (shop)
        {
            case DeliveryShopType.CornerKitchen: return new Color(1f, 0.549f, 0f, 1f);       // #FF8C00 Orange
            case DeliveryShopType.RetroSound: return new Color(0.180f, 0.525f, 1f, 1f);      // #2E86FF Blue
            case DeliveryShopType.PocketAudio: return new Color(0.659f, 0.333f, 0.969f, 1f); // #A855F7 Purple
            case DeliveryShopType.SunnyToyCorner: return new Color(0.133f, 0.773f, 0.369f, 1f); // #22C55E Green
            default: return Color.white;
        }
    }
}
