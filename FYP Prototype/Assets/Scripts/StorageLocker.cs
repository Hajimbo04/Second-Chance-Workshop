using System.Collections.Generic;
using UnityEngine;

public class StorageLocker : MonoBehaviour
{
    [System.Serializable]
    public class LockerVisuals
    {
        [Tooltip("The animator handling the door open state.")]
        public Animator doorAnimator;
        [Tooltip("The exact parameter name in your Animator Controller to trigger.")]
        public string openTriggerName = "Open";
        [Tooltip("Optional particle system to burst dust/rust particles on opening.")]
        public ParticleSystem openParticleFeedback;
    }

    [Header("Locker Configuration Data")]
    [SerializeField] private LockerData lockerConfiguration;
    
    [Header("Spatial Layout")]
    [Tooltip("Drag all 10 transform nodes here.")]
    [SerializeField] private List<Transform> internalSpawnPoints = new List<Transform>();

    [Header("Visual & Interaction Polish")]
    [SerializeField] private LockerVisuals visualSettings;

    [Header("Live Simulation Debugger")]
    [Tooltip("If checked, pressing Play will mock player attributes instead of searching for a global player state manager.")]
    [SerializeField] private bool useMockPlayerStats = true;
    [Range(1f, 3f)] [SerializeField] private float mockLuckMultiplier = 1.0f;
    [SerializeField] private int mockActiveDebuffModifier = 0;

    // State lock to prevent exploiting or multi-clicking the locker container
    private bool isOpened = false;

    /// <summary>
    /// Public getter check to let external systems verify if this locker has already dropped its items.
    /// </summary>
    public bool IsOpened() => isOpened;

    /// <summary>
    /// Public entry point for your interactive player raycasting, tool-belt click, or container bidding system.
    /// </summary>
    [ContextMenu("Open Locker (Simulate Player Interaction)")]
    public void OpenLocker()
    {
        // Safety gate to verify valid state configuration
        if (isOpened)
        {
            Debug.LogWarning($"[Locker Interaction] Storage Locker '{gameObject.name}' has already been looted!");
            return;
        }

        if (lockerConfiguration == null)
        {
            Debug.LogError($"[Locker Error] No LockerData asset assigned to '{gameObject.name}'! Aborting open sequence.");
            return;
        }

        if (internalSpawnPoints.Count == 0)
        {
            Debug.LogError($"[Locker Error] No internal shelf transform spawn points assigned to '{gameObject.name}'!");
            return;
        }

        if (StorageGenerator.Instance == null)
        {
            Debug.LogError("[Locker Error] StorageGenerator instance not found in scene! Ensure a generator component exists on a manager object.");
            return;
        }

        // Lock state immediately to prevent race conditions during heavy generation sweeps
        isOpened = true;

        // 1. Play feedback animations and particle loops
        ExecuteOpeningVisuals();

        // =========================================================================
        // DISABLE PARENT COLLIDER & CHANGE TAG SO IT DOESN'T BLOCK SPAWNED ITEMS
        // =========================================================================
        if (TryGetComponent<Collider>(out Collider lockerCollider))
        {
            lockerCollider.enabled = false;
        }

        gameObject.tag = "Looted_Container";
        Debug.Log($"[Locker State] {gameObject.name} collider disabled and tag changed to Looted_Container.");
        // =========================================================================

        // 2. Compute dynamic item density for this specific locker roll
        int itemsToGenerate = Random.Range(lockerConfiguration.minItemsToSpawn, lockerConfiguration.maxItemsToSpawn + 1);
        
        // Safety clamp: Never try to spawn more physical assets than your 3D mesh has shelf nodes for
        int practicalSpawnCount = Mathf.Min(itemsToGenerate, internalSpawnPoints.Count);

        Debug.Log($"[Locker PCG] Level {lockerConfiguration.lockerLevel} Locker rolling density: {practicalSpawnCount} items requested across {internalSpawnPoints.Count} safe slots.");

        // 3. Fetch player mechanics modifiers 
        float activeLuck = useMockPlayerStats ? mockLuckMultiplier : FetchCurrentPlayerLuck();
        int activeDebuff = useMockPlayerStats ? mockActiveDebuffModifier : FetchCurrentPlayerDebuffs();

        // =========================================================================
        // RANDOMIZED SPAWN POINTS LOGIC
        // =========================================================================
        // Create a local, temporary copy of the 10 spawn points list to pick from
        List<Transform> availablePoints = new List<Transform>(internalSpawnPoints);

        // 4. Sequential generation loop
        for (int i = 0; i < practicalSpawnCount; i++)
        {
            // Fail-safe check: stop spawning if we run out of physical transforms
            if (availablePoints.Count == 0) break;

            // Pick a completely random remaining spawn point index from our pool
            int randomIndex = Random.Range(0, availablePoints.Count);
            Transform spawnTarget = availablePoints[randomIndex];
            
            // Remove the picked point so another item doesn't stack directly on top of it!
            availablePoints.RemoveAt(randomIndex);

            // Request a dynamic weighted assignment from the central factory generator
            GameObject chosenPrefab = StorageGenerator.Instance.RollLootItem(lockerConfiguration, activeLuck, activeDebuff);

            if (chosenPrefab != null)
            {
                // Instantiate directly at our randomly selected coordinate
                GameObject spawnedDeviceObj = Instantiate(chosenPrefab, spawnTarget.position, spawnTarget.rotation);
                
                // Nest it cleanly under the container system structure
                spawnedDeviceObj.transform.SetParent(spawnTarget);

                // Fetch the object script structural container components
                DonorDevice deviceScript = spawnedDeviceObj.GetComponent<DonorDevice>();

                if (deviceScript != null)
                {
                    // Execute dynamic defect randomization based on item tier thresholds
                    StorageGenerator.Instance.ApplyDefectDistribution(deviceScript);
                    Debug.Log($"[Locker PCG] Successfully populated slot with item structural array: {deviceScript.deviceName} ({deviceScript.rarityGroup}).");
                }
                else
                {
                    Debug.LogWarning($"[Locker PCG] Spawned prefab '{chosenPrefab.name}' is missing a DonorDevice script structural controller component.");
                }
            }
        }
        // =========================================================================
    }

    /// <summary>
    /// Processes immediate audiovisual visual responses on player confirmation.
    /// </summary>
    private void ExecuteOpeningVisuals()
    {
        if (visualSettings.doorAnimator != null)
        {
            visualSettings.doorAnimator.SetTrigger(visualSettings.openTriggerName);
        }

        if (visualSettings.openParticleFeedback != null)
        {
            visualSettings.openParticleFeedback.Play();
        }
    }

    /// <summary>
    /// Calculates and returns a formatted string of the live drop percentages for the UI tooltip.
    /// This automatically adapts to any number of custom tiers defined in your LockerData asset!
    /// </summary>
    public string GetLiveRarityPreview()
    {
        // Safety guard check to prevent crashes if no asset configuration is present
        if (lockerConfiguration == null || lockerConfiguration.weightPool == null || lockerConfiguration.weightPool.Count == 0)
        {
            return "No Loot Configuration Found";
        }

        // 1. Fetch live simulation player attributes
        float activeLuck = useMockPlayerStats ? mockLuckMultiplier : FetchCurrentPlayerLuck();
        // A scaling modifier combining your player's luck stat and the locker's native level
        float luckBonus = activeLuck + (lockerConfiguration.lockerLevel * 0.5f);

        // 2. Process dynamic scaling weights through a tracking matrix
        List<float> modifiedWeights = new List<float>();
        float totalModifiedWeight = 0f;
        int tierCount = lockerConfiguration.weightPool.Count;

        for (int i = 0; i < tierCount; i++)
        {
            RarityWeight tier = lockerConfiguration.weightPool[i];
            
            // Progression Factor: Assumes your list climbs from low tier (index 0) to high tier (last index).
            // This calculates a value from 0.0 (lowest rarity) to 1.0 (highest rarity).
            float tierRarityFactor = tierCount > 1 ? (float)i / (tierCount - 1) : 0f;
            
            // Dynamic scaling formula: Higher tiers receive a progressively stronger multiplier from your luck stat.
            // By increasing higher tier weights, the relative drop rate of lower tiers naturally drops during normalization!
            float modifiedWeight = tier.baseWeight * (1f + (luckBonus * tierRarityFactor * 1.5f));
            
            modifiedWeights.Add(modifiedWeight);
            totalModifiedWeight += modifiedWeight;
        }

        // 3. Construct your UI display text using your exact string configurations
        string previewTextText = "";

        for (int i = 0; i < tierCount; i++)
        {
            RarityWeight tier = lockerConfiguration.weightPool[i];
            
            // Normalize the individual weight back into an exact, true 100% calculation
            float finalPercentage = (modifiedWeights[i] / totalModifiedWeight) * 100f;

            // Automatically pick a clean text color mesh hex-code based on your script string names
            string colorHex = "#FFFFFF"; // Default fallback: White
            string groupKey = tier.rarityGroup.ToLower().Trim();

            if (groupKey.Contains("junk")) colorHex = "#A0A0A0";       // Gray
            else if (groupKey.Contains("common")) colorHex = "#FFFFFF"; // White
            else if (groupKey.Contains("uncommon")) colorHex = "#22FF22"; // Neon Green
            else if (groupKey.Contains("rare")) colorHex = "#0077FF";   // Vibrant Blue
            else if (groupKey.Contains("epic")) colorHex = "#AA00FF";   // Purple
            else if (groupKey.Contains("legendary")) colorHex = "#FFAA00"; // Amber Gold

            // Build the string line by line using your exact asset names
            previewTextText += $"<color={colorHex}>{tier.rarityGroup}: {finalPercentage:F1}%</color>\n";
        }

        return previewTextText;
    }

    private float FetchCurrentPlayerLuck() => 1.0f;
    private int FetchCurrentPlayerDebuffs() => 0;

    /// <summary>
    /// Reset method used to programmatically refresh lockers during automated mass-scalability tests.
    /// </summary>
    public void ResetLockerState()
    {
        isOpened = false;
        gameObject.tag = "Locker"; 
        if (TryGetComponent<Collider>(out Collider lockerCollider)) lockerCollider.enabled = true; 

        foreach (Transform spawnPoint in internalSpawnPoints)
        {
            if (spawnPoint.childCount > 0)
            {
                foreach (Transform child in spawnPoint)
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }
}