using UnityEngine;

/// <summary>
/// All 7 workshop upgrades from master_plan_v2.md §4.3 / §11 (Faster Install removed).
/// </summary>
public enum UpgradeType
{
    None = 0,
    FastScrewdriver1 = 1,   // Level 2, $60, Unscrew speed x1.25
    FastScrewdriver2 = 2,   // Level 5, $140, Unscrew speed x1.5 (requires FastScrewdriver1)
    FastCleaning = 3,       // Level 3, $80, Scrub speed & brush size x1.35
    BiggerHands = 4,        // Level 3, $90, Tool hand stack +1
    WalkSpeed = 5,          // Level 4, $100, Player walk speed +10% (x1.10)
    BetterLuck = 6,         // Level 5, $130, Locker rarity luck x1.50
    DeadlineExtender = 7,   // Level 6, $160, +15s on every shift
    Haggler = 8             // Level 6, $150, PC shop prices -10% (x0.90)
}

[CreateAssetMenu(fileName = "UpgradeData_New", menuName = "FYP/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    [Header("Identity")]
    public UpgradeType upgradeType = UpgradeType.FastScrewdriver1;
    [Tooltip("Unique save key. Defaults to upgradeType.ToString() if left blank.")]
    public string upgradeId = "";
    public string displayName = "Fast Screwdriver I";
    [TextArea(2, 3)]
    public string description = "Increases unscrewing & tightening speed by 25%.";
    public Sprite icon;

    [Header("Requirements & Cost")]
    [Min(1)] public int requiredLevel = 2;
    [Min(0)] public int cashCost = 60;
    [Tooltip("Optional prerequisite upgrade that must be owned first (e.g., FastScrewdriver1 before FastScrewdriver2).")]
    public UpgradeType prerequisite = UpgradeType.None;

    [Header("Effect Values")]
    [Tooltip("Multiplicative effect (e.g., 1.25 for +25% speed, 0.9 for -10% shop prices).")]
    public float multiplierValue = 1.25f;
    [Tooltip("Flat additive bonus (e.g., 1 for +1 hand stack, 15 for +15s shift time).")]
    public float flatBonusValue = 0f;

    public string GetSaveId()
    {
        return !string.IsNullOrWhiteSpace(upgradeId) ? upgradeId.Trim() : upgradeType.ToString();
    }

    public static UpgradeData CreateRuntimeDefault(
        UpgradeType type,
        string name,
        string desc,
        int reqLevel,
        int cost,
        float mult,
        float flatBonus = 0f,
        UpgradeType prereq = UpgradeType.None)
    {
        UpgradeData data = CreateInstance<UpgradeData>();
        data.name = $"RuntimeUpgrade_{type}";
        data.upgradeType = type;
        data.upgradeId = type.ToString();
        data.displayName = name;
        data.description = desc;
        data.requiredLevel = reqLevel;
        data.cashCost = cost;
        data.multiplierValue = mult;
        data.flatBonusValue = flatBonus;
        data.prerequisite = prereq;
        return data;
    }
}
