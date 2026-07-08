using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class LootSimulationTester : MonoBehaviour
{
    private enum Rarity { Junk, Common, Rare, Legendary }

    [Header("Simulation Parameters")]
    [SerializeField] private int totalRuns = 10000;
    [Range(1, 3)] [SerializeField] private int lockerLevel = 1;
    [Range(1f, 3f)] [SerializeField] private float luckMultiplier = 1.0f;
    [SerializeField] private int junkDebuff = 0;

    [ContextMenu("Execute Mass Test")]
    public void RunMassTest()
    {
        // 1. Initialize Frequency Trackers
        Dictionary<Rarity, int> freqA = InitializeTracker();
        Dictionary<Rarity, int> freqB = InitializeTracker();
        Dictionary<Rarity, int> freqC = InitializeTracker();

        // 2. Run Simulation Loop
        for (int i = 0; i < totalRuns; i++)
        {
            freqA[RollModelA(lockerLevel, luckMultiplier, junkDebuff)]++;
            freqB[RollModelB(lockerLevel, luckMultiplier, junkDebuff)]++;
            freqC[RollModelC(lockerLevel, luckMultiplier, junkDebuff)]++;
        }

        // 3. Generate and Display Logs
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"========== LOOT RANDOMNESS STATISTICAL ANALYSIS ==========");
        sb.AppendLine($"Total Loot Drops Evaluated : {totalRuns}");
        sb.AppendLine($"Locker Configuration       : Level {lockerLevel} (Luck: {luckMultiplier}x, Debuff Modifier: {junkDebuff})");
        sb.AppendLine($"---------------------------------------------------------");

        AppendModelStats(sb, "MODEL A: WEIGHTED RANDOM", freqA);
        AppendModelStats(sb, "MODEL B: CASCADING FILTERS", freqB);
        AppendModelStats(sb, "MODEL C: SIGMOIDAL CURVES", freqC);

        Debug.Log(sb.ToString());
    }

    private Dictionary<Rarity, int> InitializeTracker()
    {
        return new Dictionary<Rarity, int> {
            { Rarity.Junk, 0 }, { Rarity.Common, 0 }, { Rarity.Rare, 0 }, { Rarity.Legendary, 0 }
        };
    }

    // =========================================================================
    // THE THREE ALGORITHMIC MODELS
    // =========================================================================

    private Rarity RollModelA(int level, float luck, int debuff)
    {
        // Setup baseline weights dynamically per level
        int wJunk = level == 1 ? 60 : (level == 2 ? 40 : 15);
        int wCommon = level == 1 ? 30 : (level == 2 ? 42 : 50);
        int wRare = level == 1 ? 9 : (level == 2 ? 15 : 27);
        int wLegendary = level == 1 ? 1 : (level == 2 ? 3 : 8);

        // Apply Modifiers
        wRare = Mathf.RoundToInt(wRare * luck);
        wLegendary = Mathf.RoundToInt(wLegendary * luck);
        wJunk = Mathf.Max(0, wJunk + debuff);

        int totalWeight = wJunk + wCommon + wRare + wLegendary;
        int roll = UnityEngine.Random.Range(0, totalWeight);

        if (roll < wJunk) return Rarity.Junk;
        if (roll < wJunk + wCommon) return Rarity.Common;
        if (roll < wJunk + wCommon + wRare) return Rarity.Rare;
        return Rarity.Legendary;
    }

    private Rarity RollModelB(int level, float luck, int debuff)
    {
        float pLeg = level == 1 ? 0.01f : (level == 2 ? 0.03f : 0.08f);
        float pRare = level == 1 ? 0.09f : (level == 2 ? 0.15f : 0.27f);
        float pCom = level == 1 ? 0.30f : (level == 2 ? 0.45f : 0.60f);

        pLeg = Mathf.Min(1f, pLeg * luck);
        pRare = Mathf.Min(1f, pRare * luck);
        pCom = Mathf.Min(1f, Mathf.Max(0f, pCom * (1f - (debuff / 50f))));

        float roll = UnityEngine.Random.value;
        if (roll <= pLeg) return Rarity.Legendary;
        
        roll = UnityEngine.Random.value;
        if (roll <= pRare) return Rarity.Rare;
        
        roll = UnityEngine.Random.value;
        if (roll <= pCom) return Rarity.Common;
        
        return Rarity.Junk;
    }

    private Rarity RollModelC(int level, float luck, int debuff)
    {
        float baseL = level == 1 ? -1.2f : (level == 2 ? 0.2f : 1.5f);
        float L = baseL + ((luck - 1f) * 1.5f) - (debuff * 0.05f);

        float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-x));

        float pLeg = Sigmoid(L - 2.5f);
        float pRare = Mathf.Max(0f, Sigmoid(L - 1.0f) - pLeg);
        float pCom = Mathf.Max(0f, Sigmoid(L + 0.8f) - Sigmoid(L - 1.0f));
        float pJunk = Mathf.Max(0f, 1f - Sigmoid(L + 0.8f));

        float total = pLeg + pRare + pCom + pJunk;
        float roll = UnityEngine.Random.value * total;

        if (roll <= pJunk) return Rarity.Junk;
        if (roll <= pJunk + pCom) return Rarity.Common;
        if (roll <= pJunk + pCom + pRare) return Rarity.Rare;
        return Rarity.Legendary;
    }

    // =========================================================================
    // STATISTICAL MATHEMATICS CALCULATOR
    // =========================================================================

    private void AppendModelStats(StringBuilder sb, string modelName, Dictionary<Rarity, int> frequencies)
    {
        double expectedFreq = totalRuns / 4.0; // Expected uniformity if totally random
        double variance = 0;
        int minFreq = int.MaxValue;
        int maxFreq = int.MinValue;
        int zeroCount = 0;

        foreach (var pair in frequencies)
        {
            int val = pair.Value;
            variance += Math.Pow(val - expectedFreq, 2);
            if (val < minFreq) minFreq = val;
            if (val > maxFreq) maxFreq = val;
            if (val == 0) zeroCount++;
        }
        variance /= 4.0;
        double stdDev = Math.Sqrt(variance);

        sb.AppendLine($"\n>> {modelName}");
        foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
        {
            float percentage = (frequencies[r] / (float)totalRuns) * 100f;
            sb.AppendLine($"  - {r,-10} : {frequencies[r],5} ({percentage:F2}%)");
        }
        sb.AppendLine($"  Variance           : {variance:F2}");
        sb.AppendLine($"  Standard Deviation : {stdDev:F2}");
        sb.AppendLine($"  Minimum Frequency  : {minFreq}");
        sb.AppendLine($"  Maximum Frequency  : {maxFreq}");
        sb.AppendLine($"  Zero-Freq Categories: {zeroCount}");
        sb.AppendLine(new string('-', 40));
    }
}