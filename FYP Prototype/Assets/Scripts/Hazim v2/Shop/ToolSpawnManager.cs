using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Weighted prefab spawning on demand. No per-frame polling when idle.</summary>
public class ToolSpawnManager : MonoBehaviour
{
    [System.Serializable]
    public class ToolEntry
    {
        public GameObject prefab;
        [Tooltip("Relative chance: 10 is twice as likely as 5. Zero disables this entry.")]
        [Min(0f)] public float spawnWeight = 1f;
    }

    [Header("Prefab Catalogue (50+ entries supported)")]
    public List<ToolEntry> tools = new List<ToolEntry>();

    [Header("Random Spawn Area")]
    [Tooltip("Box defining the region. Enable Is Trigger so it does not physically block tools.")]
    public BoxCollider spawnArea;
    [Tooltip("Spawn on the box top face; disable to spawn throughout its volume.")]
    public bool spawnOnTop = true;
    [Tooltip("Extra world-space distance above the top face, along the box up axis.")]
    [Min(0f)] public float spawnHeightOffset = 0.05f;
    [Tooltip("World-space inset from the X/Z edges for tool pivots. Increase for large tools.")]
    [Min(0f)] public float edgePadding = 0.1f;
    [Tooltip("Maximum random location checks per tool before ending a full batch.")]
    [Range(1, 100)] public int placementAttempts = 20;
    [Tooltip("Optional hierarchy parent. Empty keeps spawned objects at scene root.")]
    public Transform spawnedParent;
    public bool randomYaw = false;

    [Header("Number Per Button Press")]
    [Min(1)] public int minSpawnCount = 1;
    [Min(1)] public int maxSpawnCount = 3;

    [Header("Performance Limits")]
    [Tooltip("Maximum existing objects created by this manager, including ones moved away. Destroyed objects free capacity.")]
    [Min(1)] public int maxActiveObjects = 50;
    [Tooltip("Maximum new prefabs instantiated in one frame. Start with 1 for complex tools.")]
    [Min(1)] public int spawnsPerFrame = 1;
    [Tooltip("Optional extra time between frames of spawning. Zero spawns on consecutive frames.")]
    [Min(0f)] public float spawnInterval = 0f;

    [Header("Spawn Spacing")]
    [Tooltip("Minimum distance between spawned tool pivots; also the optional physics-check radius. Size it for your largest tool.")]
    [Min(0.01f)] public float clearanceRadius = 0.25f;
    [Tooltip("Optional physics check for existing items. Select only item layers; exclude the table, floor, and button. Nothing = manager-owned objects only.")]
    public LayerMask blockingLayers = 0;
    public bool logSpawnSummary = true;

    private struct WeightedPrefab
    {
        public GameObject prefab;
        public double cumulativeWeight;
    }

    private readonly List<GameObject> spawnedObjects = new List<GameObject>();
    private readonly List<WeightedPrefab> catalogue = new List<WeightedPrefab>();
    private Coroutine spawnRoutine;
    public bool IsSpawning { get; private set; }
    public int ActiveObjectCount
    {
        get { PruneDestroyedObjects(); return spawnedObjects.Count; }
    }

    /// <summary>Connect a UI Button OnClick here, or use SalvageSpawnerButton.</summary>
    public void SpawnTools() { TrySpawnTools(); }

    public bool TrySpawnTools()
    {
        if (!isActiveAndEnabled || IsSpawning) return false;
        PruneDestroyedObjects();
        int capacity = Mathf.Max(1, maxActiveObjects) - spawnedObjects.Count;
        if (capacity <= 0)
        {
            Report("Active-object limit reached. Destroy/recycle spawned objects to free capacity.");
            return false;
        }

        // Snapshot the catalogue once per request, not once per frame or per tool.
        catalogue.Clear();
        double totalWeight = 0;
        if (tools != null)
        {
            foreach (ToolEntry entry in tools)
            {
                if (entry == null || entry.prefab == null || entry.spawnWeight <= 0f ||
                    float.IsNaN(entry.spawnWeight) || float.IsInfinity(entry.spawnWeight)) continue;
                totalWeight += entry.spawnWeight;
                catalogue.Add(new WeightedPrefab { prefab = entry.prefab, cumulativeWeight = totalWeight });
            }
        }
        if (catalogue.Count == 0)
        {
            Report("Assign at least one prefab with a positive spawn weight.");
            return false;
        }

        if (!HasUsableArea())
        {
            Report("Assign a Spawn Area BoxCollider with enough size/scale for Edge Padding.");
            return false;
        }
        int lower = Mathf.Clamp(minSpawnCount, 1, capacity);
        int upper = Mathf.Clamp(maxSpawnCount, lower, capacity);
        // Float avoids integer overflow when an Inspector count is set to int.MaxValue.
        int requested = (int)System.Math.Min(upper, System.Math.Floor(lower + (double)Random.value * ((double)upper - lower + 1)));
        IsSpawning = true;
        spawnRoutine = StartCoroutine(SpawnBatch(requested, totalWeight));
        return true;
    }

    private IEnumerator SpawnBatch(int requested, double totalWeight)
    {
        int created = 0;
        try
        {
            // Yield before work so repeated button presses see the busy flag immediately.
            yield return null;
            int frameCount = 0;
            for (int i = 0; i < requested; i++)
            {
                PruneDestroyedObjects();
                if (spawnedObjects.Count >= Mathf.Max(1, maxActiveObjects)) break;
                if (!TryFindPosition(out Vector3 position))
                {
                    Report("Spawn area is full or unavailable. Bounded placement attempts exhausted.");
                    break;
                }
                double roll = Random.value * totalWeight;
                int lo = 0, hi = catalogue.Count - 1;
                while (lo < hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (roll < catalogue[mid].cumulativeWeight) hi = mid;
                    else lo = mid + 1;
                }
                GameObject prefab = catalogue[lo].prefab;
                if (prefab == null) break;
                Quaternion rotation = spawnArea.transform.rotation;
                if (randomYaw) rotation *= Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                GameObject instance = Instantiate(prefab, position, rotation, spawnedParent);
                spawnedObjects.Add(instance);
                created++;
                frameCount++;
                if (created < requested && frameCount >= Mathf.Max(1, spawnsPerFrame))
                {
                    frameCount = 0;
                    if (spawnInterval > 0f) yield return new WaitForSeconds(spawnInterval);
                    else yield return null;
                }
            }
            Report($"Spawned {created}/{requested} tools. Active: {spawnedObjects.Count}/{maxActiveObjects}.");
        }
        finally
        {
            IsSpawning = false;
            spawnRoutine = null;
        }
    }

    private bool HasUsableArea()
    {
        if (spawnArea == null || !spawnArea.gameObject.activeInHierarchy) return false;
        Vector3 scale = spawnArea.transform.lossyScale;
        Vector3 half = spawnArea.size * 0.5f;
        float padding = Mathf.Max(0f, edgePadding);
        return Mathf.Abs(scale.x) > 0.0001f && Mathf.Abs(scale.y) > 0.0001f && Mathf.Abs(scale.z) > 0.0001f &&
            half.x * Mathf.Abs(scale.x) > padding && half.z * Mathf.Abs(scale.z) > padding && half.y >= 0f;
    }

    private bool TryFindPosition(out Vector3 position)
    {
        position = default;
        if (!HasUsableArea()) return false;
        Transform areaTransform = spawnArea.transform;
        Vector3 scale = areaTransform.lossyScale;
        Vector3 half = spawnArea.size * 0.5f;
        float padding = Mathf.Max(0f, edgePadding);
        float extentX = half.x - padding / Mathf.Abs(scale.x);
        float extentZ = half.z - padding / Mathf.Abs(scale.z);
        for (int attempt = 0; attempt < Mathf.Clamp(placementAttempts, 1, 100); attempt++)
        {
            Vector3 local = spawnArea.center + new Vector3(
                Random.Range(-extentX, extentX),
                spawnOnTop ? half.y : Random.Range(-half.y, half.y),
                Random.Range(-extentZ, extentZ));
            position = areaTransform.TransformPoint(local);
            if (spawnOnTop) position += areaTransform.up * Mathf.Max(0f, spawnHeightOffset);
            if (IsClear(position)) return true;
        }
        return false;
    }
    private bool IsClear(Vector3 position)
    {
        float radius = Mathf.Max(0.01f, clearanceRadius);
        float sqrRadius = radius * radius;
        foreach (GameObject item in spawnedObjects)
            if (item != null && item.activeInHierarchy && (item.transform.position - position).sqrMagnitude < sqrRadius)
                return false;
        return blockingLayers.value == 0 || !Physics.CheckSphere(position, radius, blockingLayers, QueryTriggerInteraction.Ignore);
    }

    private void PruneDestroyedObjects()
    {
        for (int i = spawnedObjects.Count - 1; i >= 0; i--)
            if (spawnedObjects[i] == null) spawnedObjects.RemoveAt(i);
    }

    private void Report(string message)
    {
        if (logSpawnSummary) Debug.Log($"[ToolSpawnManager] {message}", this);
    }

    private void OnDisable()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = null;
        IsSpawning = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (spawnArea == null) return;
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        Gizmos.matrix = spawnArea.transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.7f);
        Gizmos.DrawWireCube(spawnArea.center, spawnArea.size);
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }
}