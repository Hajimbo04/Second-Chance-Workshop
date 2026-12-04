using UnityEngine;

/// <summary>
/// Data-driven difficulty scaling for Level 1 and Level 2 endless shifts (V2-L14 / H-29).
/// Difficulty scales exclusively via shorter shifts down to a floor, paired with daily rent targets.
/// </summary>
[CreateAssetMenu(fileName = "DifficultyConfig", menuName = "FYP/Difficulty Config")]
public class DifficultyConfig : ScriptableObject
{
    [Header("Level 1 (Tutorial - Day 1)")]
    [Min(30f)] public float tutorialDurationSeconds = 180f;
    [Min(0)] public int tutorialRentTarget = 50;
    public string tutorialDayTitle = "Grandpa's Legacy";

    [Header("Level 2 Endless Timer Curve (Day 2+)")]
    [Tooltip("Shift duration in seconds on Day 2.")]
    [Min(30f)] public float day2StartDurationSeconds = 240f;
    [Tooltip("Seconds removed from the shift duration for each day past Day 2.")]
    [Min(0f)] public float durationDecreasePerDay = 10f;
    [Tooltip("Minimum shift duration floor in seconds.")]
    [Min(30f)] public float minShiftDurationSeconds = 90f;

    [Header("Level 2 Rent Curve (Day 2+)")]
    [Min(0)] public int day2RentTarget = 90;
    [Min(0)] public int day3RentTarget = 140;
    [Tooltip("Fixed rent increase per day after Day 3.")]
    [Min(0)] public int rentIncreaseAfterDay3 = 40;

    public float GetShiftDuration(int dayNumber, float bonusSeconds = 0f)
    {
        float baseDuration;
        if (dayNumber <= 1)
        {
            baseDuration = tutorialDurationSeconds;
        }
        else
        {
            int daysPastDay2 = Mathf.Max(0, dayNumber - 2);
            baseDuration = Mathf.Max(minShiftDurationSeconds, day2StartDurationSeconds - (daysPastDay2 * durationDecreasePerDay));
        }

        return Mathf.Max(15f, baseDuration + Mathf.Max(0f, bonusSeconds));
    }

    public int GetRentTarget(int dayNumber)
    {
        if (dayNumber <= 1) return tutorialRentTarget;
        if (dayNumber == 2) return day2RentTarget;
        if (dayNumber == 3) return day3RentTarget;
        return day3RentTarget + ((dayNumber - 3) * rentIncreaseAfterDay3);
    }

    public ShiftTimerManager.DayConfig BuildDayConfig(int dayNumber, float bonusSeconds = 0f)
    {
        string title = dayNumber <= 1 ? tutorialDayTitle : $"Workshop Shift - Day {dayNumber}";
        string appliance = dayNumber <= 1 ? "Workshop Restoration Tutorial" : "Endless Repair Orders";

        return new ShiftTimerManager.DayConfig
        {
            dayNumber = Mathf.Max(1, dayNumber),
            dayTitle = title,
            targetAppliance = appliance,
            shiftDurationSeconds = GetShiftDuration(dayNumber, bonusSeconds),
            dailyRentTarget = GetRentTarget(dayNumber)
        };
    }
}
