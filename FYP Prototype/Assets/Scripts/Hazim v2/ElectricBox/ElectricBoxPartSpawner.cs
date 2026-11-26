using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Spawns exactly one of each required part across unique shuffled spawn points.</summary>
public class ElectricBoxPartSpawner : MonoBehaviour
{
    public ElectricBoxAssemblyController assembly;
    public List<Transform> spawnPoints = new List<Transform>();
    public Transform spawnedParent;
    public bool spawnOnStart = true;
    public bool randomYaw = true;
    [Min(1)] public int spawnsPerFrame = 1;
    private bool started;
    private bool spawning;
    private readonly List<Transform> available = new List<Transform>();

    private void Start() { if (spawnOnStart) SpawnParts(); }
    [ContextMenu("Spawn Electric Parts (Play Mode)")]
    public void SpawnParts()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || started || spawning) return;
        if (assembly == null) { Debug.LogError("[Electric Parts] Assign Assembly.", this); return; }
        assembly.InitializeAssembly();
        if (!assembly.IsReady || assembly.IsRepaired) return;
        available.Clear();
        var unique = new HashSet<Transform>();
        if (spawnPoints != null)
            foreach (Transform point in spawnPoints)
                if (point != null && point.gameObject.activeInHierarchy && unique.Add(point)) available.Add(point);
        if (available.Count < assembly.requiredParts.Count)
        { Debug.LogError($"[Electric Parts] Need at least {assembly.requiredParts.Count} unique active spawn points. Found {available.Count}. Nothing spawned.", this); return; }
        foreach (var part in assembly.requiredParts)
        {
            if (part.pickupPrefab == null || part.pickupPrefab.partId != part.partId || !part.pickupPrefab.gameObject.activeSelf)
            { Debug.LogError($"[Electric Parts] {part.partId}: assign an active pickup prefab with the same Part ID. Nothing spawned.", this); return; }
        }
        if (spawnedParent != null && !spawnedParent.gameObject.activeInHierarchy)
        { Debug.LogError("[Electric Parts] Spawned Parent must be active.", this); return; }
        for (int i = available.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Transform temp = available[i]; available[i] = available[j]; available[j] = temp;
        }
        started = true;
        spawning = true;
        StartCoroutine(SpawnRoutine());
    }
    private IEnumerator SpawnRoutine()
    {
        try
        {
            for (int i = 0; i < assembly.requiredParts.Count; i++)
            {
                var part = assembly.requiredParts[i];
                Transform point = available[i];
                if (point == null) { Debug.LogError("[Electric Parts] Spawn point removed during spawning. Reload the scene after fixing setup.", this); yield break; }
                Quaternion rotation = point.rotation;
                if (randomYaw) rotation *= Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                rotation *= part.pickupPrefab.transform.rotation;
                Instantiate(part.pickupPrefab, point.position, rotation, spawnedParent);
                if ((i + 1) % Mathf.Max(1, spawnsPerFrame) == 0) yield return null;
            }
            Debug.Log($"[Electric Parts] Scattered {assembly.requiredParts.Count} required parts.", this);
        }
        finally { spawning = false; }
    }
    // Prevent remaining batches (or a later Start) from spawning after debug completion.
    public void StopSpawningForDebugCompletion()
    {
        StopAllCoroutines();
        spawning = false;
        started = true;
    }

    private void OnDisable() { StopAllCoroutines(); spawning = false; }
}