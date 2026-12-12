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

    [Header("Door Animation")]
    [Tooltip("Drag the LockerDoor 3D rectangle here.")]
    [SerializeField] private Transform lockerDoorTransform;
    [Tooltip("How far the door moves down to close/hide the spawn.")]
    [SerializeField] private float doorMoveDistance = 2.5f;
    [Tooltip("How fast the door moves up and down.")]
    [SerializeField] private float doorMoveSpeed = 5f;
    [Tooltip("How long the door stays down before revealing the items.")]
    [SerializeField] private float doorWaitTime = 1.0f;

    [Header("VFX - Smoke")]
    [Tooltip("Prefab to burst as the door opens after items have spawned.")]
    [SerializeField] private GameObject smokeVFXPrefab;
    [Tooltip("Where the smoke spawns inside the locker. Defaults to the locker door transform.")]
    [SerializeField] private Transform smokeSpawnPoint;

    [Header("Live Simulation Debugger")]
    [Tooltip("If checked, pressing Play will mock player attributes instead of searching for a global player state manager.")]
    [SerializeField] private bool useMockPlayerStats = true;
    [Range(1f, 3f)] [SerializeField] private float mockLuckMultiplier = 1.0f;
    [SerializeField] private int mockActiveDebuffModifier = 0;

#if UNITY_EDITOR
    [Header("Loot Evidence")]
    [SerializeField] private bool recordLootEvidence;
    [SerializeField] private bool recordDamageEvidence;
#endif
    private bool isOpened = false;
    private bool isCycling = false;
    private bool isDoorUp = false;
    private FMODStorageLockerAudioBridge audioBridge;

    private void Awake()
    {
        audioBridge = GetComponent<FMODStorageLockerAudioBridge>();
    }

    public void CycleLocker()
    {
        if (isCycling) return;
        StartCoroutine(CycleLockerRoutine());
    }

    private System.Collections.IEnumerator CycleLockerRoutine()
    {
        isCycling = true;
        ResetLockerState();
        OpenLocker();

        // Play smoke VFX + Smoke SFX right before the door opens.
        Vector3 smokePos = smokeSpawnPoint != null
            ? smokeSpawnPoint.position
            : (lockerDoorTransform != null ? lockerDoorTransform.position : transform.position);
        if (smokeVFXPrefab != null)
        {
            GameObject smokeInstance = Instantiate(smokeVFXPrefab, smokePos, Quaternion.identity);
            Destroy(smokeInstance, 3f);
        }
        audioBridge?.PlaySmokeAudio(smokePos);

        if (!isDoorUp && lockerDoorTransform != null)
        {
            Vector3 downPos = lockerDoorTransform.localPosition;
            Vector3 upPos = downPos + (Vector3.up * doorMoveDistance);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime * doorMoveSpeed;
                lockerDoorTransform.localPosition = Vector3.Lerp(downPos, upPos, t);
                yield return null;
            }
            lockerDoorTransform.localPosition = upPos;
            isDoorUp = true;
        }

        isCycling = false;
    }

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
        isOpened = true;
        ExecuteOpeningVisuals();
        if (TryGetComponent<Collider>(out Collider lockerCollider))
        {
            lockerCollider.enabled = false;
        }
        gameObject.tag = "Looted_Container";
        Debug.Log($"[Locker State] {gameObject.name} collider disabled and tag changed to Looted_Container.");
        int itemsToGenerate = Random.Range(lockerConfiguration.minItemsToSpawn, lockerConfiguration.maxItemsToSpawn + 1);
        int practicalSpawnCount = Mathf.Min(itemsToGenerate, internalSpawnPoints.Count);
        Debug.Log($"[Locker PCG] Level {lockerConfiguration.lockerLevel} Locker rolling density: {practicalSpawnCount} items requested across {internalSpawnPoints.Count} safe slots.");
        float activeLuck = (useMockPlayerStats && UpgradeManager.Instance == null) ? mockLuckMultiplier : FetchCurrentPlayerLuck();
        int activeDebuff = useMockPlayerStats ? mockActiveDebuffModifier : FetchCurrentPlayerDebuffs();
#if UNITY_EDITOR
        var evidence = recordLootEvidence ? new System.Text.StringBuilder() : null;
        var damageEvidence = recordDamageEvidence ? new System.Text.StringBuilder() : null;
        if (damageEvidence != null)
        {
            damageEvidence.AppendLine($"=== {System.DateTimeOffset.Now:O} | {gameObject.scene.name} | {name} ===");
            damageEvidence.AppendLine($"Config: {lockerConfiguration.name} | Luck: {activeLuck} | Debuff: {activeDebuff}");
        }
        if (evidence != null)
        {
            evidence.AppendLine($"=== {System.DateTimeOffset.Now:O} | {gameObject.scene.name} | {name} ===");
            evidence.AppendLine($"Config: {lockerConfiguration.name} | Luck: {activeLuck} | Debuff: {activeDebuff} | Config count: {lockerConfiguration.minItemsToSpawn}-{lockerConfiguration.maxItemsToSpawn} | Rolled: {itemsToGenerate} | Slots: {internalSpawnPoints.Count}");
            if (lockerConfiguration.weightPool != null)
                foreach (var tier in lockerConfiguration.weightPool)
                    if (tier != null)
                        evidence.AppendLine($"{tier.rarityGroup}: base weight {tier.baseWeight}, effective weight {tier.GetEffectiveWeight(activeLuck, activeDebuff)}, damage chance {tier.damageChance:P0}");
        }
#endif
        TryGetComponent(out LockerSpawnCountCollector countCollector);
        List<Transform> availablePoints = new List<Transform>(internalSpawnPoints);
        for (int i = 0; i < practicalSpawnCount; i++)
        {
            if (availablePoints.Count == 0) break;
            int randomIndex = Random.Range(0, availablePoints.Count);
            Transform spawnTarget = availablePoints[randomIndex];
            availablePoints.RemoveAt(randomIndex);
            GameObject chosenPrefab = StorageGenerator.Instance.RollLootItem(lockerConfiguration, activeLuck, activeDebuff, out RarityWeight selectedTier);
#if UNITY_EDITOR
            evidence?.AppendLine($"Slot {internalSpawnPoints.IndexOf(spawnTarget) + 1} ({spawnTarget.name}) | {selectedTier?.rarityGroup} | {(chosenPrefab != null ? chosenPrefab.name : "No prefab rolled")}");
#endif
            if (chosenPrefab != null)
            {
                GameObject spawnedDeviceObj = Instantiate(chosenPrefab, spawnTarget.position, spawnTarget.rotation);
                spawnedDeviceObj.transform.SetParent(spawnTarget);
                if (countCollector != null && countCollector.isActiveAndEnabled)
                    countCollector.RecordSpawn(chosenPrefab);
                DonorDevice deviceScript = spawnedDeviceObj.GetComponent<DonorDevice>();
                if (spawnedDeviceObj.GetComponent<ElectricBoxPartPickup>() != null)
                {
                    // Assembly pickups have no donor defect array; they are ready to install.
                    PCComponentPickup pcPart = spawnedDeviceObj.GetComponent<PCComponentPickup>();
                    if (pcPart != null) pcPart.EnsureUndamaged();
                    Debug.Log($"[Locker PCG] Spawned assembly component: {chosenPrefab.name}.");
                }
                else if (deviceScript != null)
                {
                    deviceScript.prefabKey = chosenPrefab.name;
                    deviceScript.EnsureComponentsPopulated();
                    StorageGenerator.Instance.ApplyDefectDistribution(deviceScript, selectedTier);
#if UNITY_EDITOR
                    if (damageEvidence != null && deviceScript.internalComponents != null)
                    {
                        var observed = new HashSet<ReplaceableComponent>();
                        var damaged = new List<string>();
                        foreach (var component in deviceScript.internalComponents)
                        {
                            if (component == null || !observed.Add(component)) continue;
                            if (component.currentState == ReplaceableComponent.ComponentState.Damaged)
                                damaged.Add(component.componentName);
                        }

                        if (observed.Count > 0)
                        {
                            string names = damaged.Count > 0 ? string.Join(", ", damaged) : "None";
                            damageEvidence.AppendLine(
                                $"Slot {internalSpawnPoints.IndexOf(spawnTarget) + 1} | {chosenPrefab.name} | Tier: {selectedTier?.rarityGroup} | Configured chance: {selectedTier?.damageChance:P0} | Damaged: {damaged.Count}/{observed.Count} | {names}");
                        }
                    }
#endif
                    Debug.Log($"[Locker PCG] Successfully populated slot with item structural array: {deviceScript.deviceName} ({deviceScript.rarityGroup}).");
                }
                else
                {
                    Debug.LogWarning($"[Locker PCG] Spawned prefab '{chosenPrefab.name}' is missing a DonorDevice script structural controller component.");
                }
            }
        }
#if UNITY_EDITOR
        if (damageEvidence != null)
        {
            string damagePath = System.IO.Path.Combine(Application.dataPath, "Scripts/Hazim v2/LockerDamageEvidence.txt");
            try
            {
                System.IO.File.AppendAllText(damagePath, damageEvidence.AppendLine().ToString());
                Debug.Log($"[Locker Damage Evidence] Saved to {damagePath}", this);
            }
            catch (System.IO.IOException error)
            {
                Debug.LogWarning($"[Locker Damage Evidence] {error.Message}", this);
            }
            catch (System.UnauthorizedAccessException error)
            {
                Debug.LogWarning($"[Locker Damage Evidence] {error.Message}", this);
            }
        }
        if (evidence != null)
        {
            const string relativePath = "Scripts/Hazim v2/LockerLootEvidence.txt";
            string reportPath = System.IO.Path.Combine(Application.dataPath, relativePath);
            try
            {
                System.IO.File.AppendAllText(reportPath, evidence.AppendLine().ToString());
                Debug.Log($"[Locker Evidence] Saved to {reportPath}", this);
            }
            catch (System.IO.IOException error)
            {
                Debug.LogWarning($"[Locker Evidence] {error.Message}", this);
            }
            catch (System.UnauthorizedAccessException error)
            {
                Debug.LogWarning($"[Locker Evidence] {error.Message}", this);
            }
        }
#endif
    }

    /// <summary>
    /// A22: Looks up a donor prefab by name across every locker's loot pool (used by SaveManager to restore shelf donors).
    /// </summary>
    public static GameObject FindDonorPrefab(string prefabKey)
    {
        if (string.IsNullOrEmpty(prefabKey)) return null;
        foreach (StorageLocker locker in FindObjectsByType<StorageLocker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (locker.lockerConfiguration == null || locker.lockerConfiguration.weightPool == null) continue;
            foreach (RarityWeight tier in locker.lockerConfiguration.weightPool)
            {
                if (tier == null || tier.itemPrefabs == null) continue;
                foreach (GameObject prefab in tier.itemPrefabs)
                {
                    if (prefab != null && prefab.name == prefabKey) return prefab;
                }
            }
        }
        return null;
    }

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

    public struct RarityDisplayEntry
    {
        public string displayName;
        public float percentage;
        public Color dotColor;
    }

    public List<RarityDisplayEntry> GetLiveRarityEntries()
    {
        var results = new List<RarityDisplayEntry>();
        if (lockerConfiguration == null || lockerConfiguration.weightPool == null || lockerConfiguration.weightPool.Count == 0)
            return results;

        float activeLuck = (useMockPlayerStats && UpgradeManager.Instance == null) ? mockLuckMultiplier : FetchCurrentPlayerLuck();
        int activeDebuff = useMockPlayerStats ? mockActiveDebuffModifier : FetchCurrentPlayerDebuffs();
        double totalWeight = 0;
        foreach (RarityWeight tier in lockerConfiguration.weightPool)
            if (tier != null) totalWeight += tier.GetEffectiveWeight(activeLuck, activeDebuff);
        if (totalWeight <= 0) return results;

        foreach (RarityWeight tier in lockerConfiguration.weightPool)
        {
            if (tier == null) continue;
            float pct = (float)(tier.GetEffectiveWeight(activeLuck, activeDebuff) / totalWeight * 100.0);
            string rawName = tier.rarityGroup.ToString();
            string titleCase = rawName.Length > 1
                ? char.ToUpperInvariant(rawName[0]) + rawName.Substring(1).ToLowerInvariant()
                : rawName.ToUpperInvariant();

            results.Add(new RarityDisplayEntry
            {
                displayName = titleCase,
                percentage = pct,
                dotColor = tier.previewColor
            });
        }
        return results;
    }

    public string GetLiveRarityPreview()
    {
        if (lockerConfiguration == null || lockerConfiguration.weightPool == null || lockerConfiguration.weightPool.Count == 0)
        {
            return "No Loot Configuration Found";
        }
        float activeLuck = (useMockPlayerStats && UpgradeManager.Instance == null) ? mockLuckMultiplier : FetchCurrentPlayerLuck();
        int activeDebuff = useMockPlayerStats ? mockActiveDebuffModifier : FetchCurrentPlayerDebuffs();
        double totalWeight = 0;
        foreach (RarityWeight tier in lockerConfiguration.weightPool)
            if (tier != null) totalWeight += tier.GetEffectiveWeight(activeLuck, activeDebuff);
        if (totalWeight <= 0) return "No Spawnable Loot";
        string previewTextText = "";
        foreach (RarityWeight tier in lockerConfiguration.weightPool)
        {
            if (tier == null) continue;
            double percentage = tier.GetEffectiveWeight(activeLuck, activeDebuff) / totalWeight * 100.0;
            string colorHex = ColorUtility.ToHtmlStringRGB(tier.previewColor);
            previewTextText += $"<color=#{colorHex}>{tier.rarityGroup}: {percentage:F1}%</color>\n";
        }
        return previewTextText;
    }

    private float FetchCurrentPlayerLuck()
    {
        return UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLockerLuckMultiplier() : 1.0f;
    }
    private int FetchCurrentPlayerDebuffs() => 0;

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