using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FixedLayoutTestSpawner : MonoBehaviour
{
    [Serializable]
    private sealed class SpawnEntry
    {
        public Transform spawnPoint;
        public GameObject prefab;
    }

    [SerializeField] private List<SpawnEntry> layout = new List<SpawnEntry>();
    [Tooltip("Set to None to trigger the test through a UI button or the component menu.")]
    [SerializeField] private KeyCode spawnKey = KeyCode.F8;

    private static readonly ProfilerMarker SpawnMarker = new ProfilerMarker("FixedLayoutTestSpawner.SpawnLayout");
    private readonly List<GameObject> spawned = new List<GameObject>();
    private int lastClearFrame = -1;

    private void Update()
    {
        if (spawnKey != KeyCode.None && Input.GetKeyDown(spawnKey))
            SpawnLayout();
    }

    [ContextMenu("Spawn Test Layout")]
    public void SpawnLayout()
    {
        if (!Application.isPlaying || Time.frameCount == lastClearFrame) return;

        spawned.RemoveAll(instance => instance == null);
        if (spawned.Count > 0)
        {
            Debug.LogWarning("Clear the previous test layout before spawning another.", this);
            return;
        }

        var usedPoints = new HashSet<Transform>();
        foreach (SpawnEntry entry in layout)
        {
            if (entry == null || entry.prefab == null) continue;
            if (entry.spawnPoint == null || !usedPoints.Add(entry.spawnPoint))
            {
                Debug.LogWarning("Assign a unique spawn point to each test prefab entry.", this);
                return;
            }
        }

        using (SpawnMarker.Auto())
        {
            foreach (SpawnEntry entry in layout)
            {
                if (entry == null || entry.prefab == null) continue;
                Transform point = entry.spawnPoint;
                GameObject instance = Instantiate(entry.prefab, point.position, point.rotation);
                instance.transform.SetParent(point, true);
                spawned.Add(instance);
            }
        }
    }

    [ContextMenu("Clear Test Layout")]
    public void ClearLayout()
    {
        if (!Application.isPlaying || spawned.Count == 0) return;

        foreach (GameObject instance in spawned)
            if (instance != null) Destroy(instance);

        spawned.Clear();
        lastClearFrame = Time.frameCount;
    }
}
