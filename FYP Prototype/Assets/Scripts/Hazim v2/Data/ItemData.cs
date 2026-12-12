using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct CustomerDialogueEntry
{
    public string customerName;
    [TextArea(2, 3)]
    public string dialogueLine;

    public CustomerDialogueEntry(string customerName, string dialogueLine)
    {
        this.customerName = customerName;
        this.dialogueLine = dialogueLine;
    }
}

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

public enum UpcycleChallengeType
{
    None = 0,
    CustomPaintColor = 1,   // Restore & spray-paint with requested rainbow swatch
    SalvagePartOnly = 2,    // Install a harvested donor part from LX Storage Locker
    ShowroomQuality = 3     // Deliver at >= 95% (A+ Grade) quality
}

[CreateAssetMenu(fileName = "New Repair Item", menuName = "FYP/Repair Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Basic Info")]
    public string itemName = "Generic Electronic";
    [TextArea(2, 4)]
    public string itemDescription = "An item in need of repair.";

    [Header("Customer Dialogue & Stories")]
    [Tooltip("Optional custom dialogues for this item. If empty, uses the built-in 5-story pool for this item's shop type.")]
    public List<CustomerDialogueEntry> customerDialogues = new List<CustomerDialogueEntry>();

    [HideInInspector]
    public string activeCustomerName;

    [HideInInspector]
    public string activeCustomerDialogue;

    [HideInInspector]
    public UpcycleChallengeType upcycleChallenge = UpcycleChallengeType.None;

    [HideInInspector]
    public string targetPaintColorName = "";

    [HideInInspector]
    public Color targetPaintColor = Color.white;

    [HideInInspector]
    public float upcycleRewardMultiplier = 1.5f;

    [HideInInspector]
    public int upcycleBonusEcoPoints = 30;

    [HideInInspector]
    public bool lastUpcycleCompleted = false;

    [HideInInspector]
    public bool lastCustomPaintBonusApplied = false;

    [HideInInspector]
    public int lastCustomPaintBonusCash = 0;

    public bool IsUpcycleChallenge => upcycleChallenge != UpcycleChallengeType.None;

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

    public List<CustomerDialogueEntry> GetDialoguePool()
    {
        if (customerDialogues != null && customerDialogues.Count > 0)
            return customerDialogues;

        return GetDefaultDialoguesForShop(destinationShop);
    }

    public string GetDisplayDialogue(bool includeCustomerName = true, bool italicize = true)
    {
        string line = !string.IsNullOrWhiteSpace(activeCustomerDialogue)
            ? activeCustomerDialogue
            : itemDescription;

        if (string.IsNullOrWhiteSpace(line))
            return string.Empty;

        string formattedLine = italicize ? $"<i>\"{line}\"</i>" : $"\"{line}\"";

        if (includeCustomerName && !string.IsNullOrWhiteSpace(activeCustomerName))
            return $"{activeCustomerName}: {formattedLine}";

        return formattedLine;
    }

    public static List<CustomerDialogueEntry> GetDefaultDialoguesForShop(DeliveryShopType shop)
    {
        switch (shop)
        {
            case DeliveryShopType.CornerKitchen: // Toaster (5)
                return new List<CustomerDialogueEntry>
                {
                    new CustomerDialogueEntry("Amina", "My grandmother's toaster finally gave up this morning. Please save it—new ones never toast as evenly!"),
                    new CustomerDialogueEntry("Daniel", "It trips the kitchen breaker every time I make breakfast, but I'd hate to toss a solid metal body."),
                    new CustomerDialogueEntry("Mrs. Tan", "We've used this toaster for twelve years. Just needs a bit of love instead of ending up in a landfill."),
                    new CustomerDialogueEntry("Farid", "The lever sticks and it smells burnt, yet the casing is still built like a tank. Can you bring it back?"),
                    new CustomerDialogueEntry("Chloe", "I found this retro toaster at a thrift shop. Fix it up and it'll be the centerpiece of my new apartment!")
                };

            case DeliveryShopType.RetroSound: // Radio (5)
                return new List<CustomerDialogueEntry>
                {
                    new CustomerDialogueEntry("Pakcik Rahman", "I listen to the evening news on this radio every single day. The house feels too quiet without it."),
                    new CustomerDialogueEntry("Elena", "Static is all I get now, and the dial is coated in dust. Hope you can get the warm sound back!"),
                    new CustomerDialogueEntry("Marcus", "My dad used to tinker in the garage with this playing. I'd rather repair it than buy a plastic speaker."),
                    new CustomerDialogueEntry("Siti", "It survived two house moves before finally going silent. Please give this old classic a second life."),
                    new CustomerDialogueEntry("Leo", "Nothing beats real analog tuning. Clean it up and swap the bad part—I don't want to scrap it!")
                };

            case DeliveryShopType.PocketAudio: // Walkman (5)
                return new List<CustomerDialogueEntry>
                {
                    new CustomerDialogueEntry("Nadia", "I still have my old mixtapes from college, and this is the only player I trust with them."),
                    new CustomerDialogueEntry("Kenji", "The audio cuts out mid-song on my commute. Way too iconic to throw in the e-waste bin!"),
                    new CustomerDialogueEntry("Hannah", "My older brother handed this down to me. If you can get it running, I'll use it every day."),
                    new CustomerDialogueEntry("Zarif", "Found it in a storage box covered in grime. Fix the insides and I'm bringing cassette tapes back!"),
                    new CustomerDialogueEntry("Priya", "Battery drains in minutes and the sound crackles, but I refuse to replace a genuine vintage Walkman.")
                };

            case DeliveryShopType.SunnyToyCorner: // Toy Box (5)
                return new List<CustomerDialogueEntry>
                {
                    new CustomerDialogueEntry("Mei Ling", "My daughter's favorite wind-up toy box stopped working right before her birthday. Please help!"),
                    new CustomerDialogueEntry("David", "This was my childhood toy box—now I want to pass it down to my son instead of buying cheap plastic."),
                    new CustomerDialogueEntry("Aisyah", "The mechanism jammed after years of play. A quick repair will make a whole kindergarten class happy!"),
                    new CustomerDialogueEntry("Sam", "It's scratched up and the insides rattled loose, but the kids still adore it. Can you restore it?"),
                    new CustomerDialogueEntry("Nurul", "We're donating restored toys to the community center. Fixing this one means one less box in the trash.")
                };

            default:
                return new List<CustomerDialogueEntry>
                {
                    new CustomerDialogueEntry("Customer", "This item means a lot to me—hope you can repair it instead of letting it go to waste!")
                };
        }
    }

    public string GetUpcycleChallengeSummary()
    {
        switch (upcycleChallenge)
        {
            case UpcycleChallengeType.CustomPaintColor:
                string colorHex = ColorUtility.ToHtmlStringRGB(targetPaintColor);
                string colorLabel = string.IsNullOrWhiteSpace(targetPaintColorName) ? "Custom" : targetPaintColorName;
                return $"Spray-paint in <color=#{colorHex}>{colorLabel}</color> ({upcycleRewardMultiplier:F1}x Cash & XP, +{upcycleBonusEcoPoints} EP)";
            case UpcycleChallengeType.SalvagePartOnly:
                return $"Install a salvaged locker part ({upcycleRewardMultiplier:F1}x Cash & XP, +{upcycleBonusEcoPoints} EP)";
            case UpcycleChallengeType.ShowroomQuality:
                return $"Deliver at 95%+ A+ Quality ({upcycleRewardMultiplier:F1}x Cash & XP, +{upcycleBonusEcoPoints} EP)";
            default:
                return string.Empty;
        }
    }

    public static (string name, Color color)[] GetDefaultUpcyclePaintSwatches()
    {
        return new (string, Color)[]
        {
            ("Red",    new Color(0.90f, 0.20f, 0.20f, 1f)),
            ("Orange", new Color(0.96f, 0.52f, 0.14f, 1f)),
            ("Yellow", new Color(0.96f, 0.84f, 0.18f, 1f)),
            ("Green",  new Color(0.20f, 0.74f, 0.34f, 1f)),
            ("Blue",   new Color(0.18f, 0.50f, 0.92f, 1f)),
            ("Indigo", new Color(0.32f, 0.24f, 0.76f, 1f)),
            ("Violet", new Color(0.62f, 0.26f, 0.84f, 1f))
        };
    }
}
