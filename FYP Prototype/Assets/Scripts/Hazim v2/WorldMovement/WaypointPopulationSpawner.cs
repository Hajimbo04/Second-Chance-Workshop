using System.Collections.Generic;
using UnityEngine;

/// <summary>Capped traffic or pedestrians using separate ordered routes and varied arrivals.</summary>
public class WaypointPopulationSpawner : MonoBehaviour
{
    [System.Serializable]
    public class Route
    {
        public string routeName = "Route";
        [Min(0f)] public float selectionWeight = 1f;
        [Tooltip("In travel order. First point is entrance; last point is exit.")]
        public Transform[] waypoints;
        [Tooltip("Useful for sidewalks. Disable for one-way car lanes.")]
        public bool allowReverse = false;
        [Tooltip("Small sideways variation in metres; keep inside the sidewalk/lane. Use 0 for cars.")]
        [Min(0f)] public float lateralVariation = 0f;
    }

    public WaypointWalker[] actorPrefabs;
    [Header("Multiple Routes / Lanes (Preferred)")]
    [Tooltip("Each new actor chooses one complete route. Points within each route stay ordered.")]
    public Route[] routes;
    [Header("Legacy Single Route (Used Only When Routes Is Empty)")]
    public Transform[] routeWaypoints;
    public bool randomWaypointOrder = true;

    [Header("Population")]
    [Min(1)] public int maxActiveActors = 10;
    [Min(0.1f)] public float spawnInterval = 2f;
    public bool randomizeSpawnTiming = true;
    public Vector2 spawnIntervalRange = new Vector2(1f, 4f);
    [Tooltip("Multiplier of the speed configured on the actor prefab.")]
    public Vector2 speedMultiplierRange = new Vector2(0.85f, 1.15f);
    [Tooltip("Extra pause per waypoint, in seconds. Use (0,0) for cars.")]
    public Vector2 extraWaypointWaitRange = Vector2.zero;
    [Min(0f)] public float fadeDuration = 1.2f;
    [Min(0f)] public float minimumSpawnSeparation = 2f;
    public Transform spawnedParent;
    public bool spawningEnabled = true;
    public int ActiveCount => actors.Count;
    private readonly List<WaypointWalker> actors = new List<WaypointWalker>();
    private readonly List<Transform> legacyPoints = new List<Transform>();
    private readonly List<Route> validRoutes = new List<Route>();
    private readonly List<WaypointWalker> prefabs = new List<WaypointWalker>();
    private float totalRouteWeight;
    private float nextSpawnTime;

    private void Start()
    {
        if (actorPrefabs != null)
            foreach (var prefab in actorPrefabs) if (prefab != null && prefab.gameObject.activeSelf) prefabs.Add(prefab);
        bool multipleRoutesConfigured = routes != null && routes.Length > 0;
        if (multipleRoutesConfigured)
        {
            foreach (var route in routes)
            {
                if (route == null || route.waypoints == null || route.waypoints.Length < 2 ||
                    route.selectionWeight <= 0f || float.IsNaN(route.selectionWeight) || float.IsInfinity(route.selectionWeight)) continue;
                bool valid = true;
                foreach (var point in route.waypoints) if (point == null) { valid = false; break; }
                if (!valid) continue;
                validRoutes.Add(route);
                totalRouteWeight += route.selectionWeight;
            }
        }
        else if (routeWaypoints != null)
            foreach (var point in routeWaypoints) if (point != null && !legacyPoints.Contains(point)) legacyPoints.Add(point);
        if (prefabs.Count == 0 || (validRoutes.Count == 0 && legacyPoints.Count < 2))
        {
            Debug.LogWarning("[Population] Assign an active actor prefab and a valid route with at least two waypoints.", this);
            spawningEnabled = false;
        }
        nextSpawnTime = Time.time + NextSpawnDelay();
    }

    private static float RandomBetween(Vector2 range, float minimum)
    {
        float lower = Mathf.Max(minimum, Mathf.Min(range.x, range.y));
        return Random.Range(lower, Mathf.Max(lower, Mathf.Max(range.x, range.y)));
    }

    private float NextSpawnDelay() => randomizeSpawnTiming ? RandomBetween(spawnIntervalRange, 0.1f) : Mathf.Max(0.1f, spawnInterval);

    private void Update()
    {
        for (int i = actors.Count - 1; i >= 0; i--) if (actors[i] == null) actors.RemoveAt(i);
        if (!spawningEnabled || Time.timeScale <= 0f || Time.time < nextSpawnTime) return;
        var timer = ShiftTimerManager.Instance;
        if (timer != null && (timer.CurrentState == ShiftTimerManager.ShiftState.DayWon ||
            timer.CurrentState == ShiftTimerManager.ShiftState.DayLostEviction)) return;
        nextSpawnTime = Time.time + NextSpawnDelay();
        if (actors.Count >= Mathf.Max(1, maxActiveActors) || prefabs.Count == 0) return;
        SpawnActor();
    }

    private void SpawnActor()
    {
        Transform[] routePoints;
        float sideways = 0f;
        if (validRoutes.Count > 0)
        {
            float roll = Random.value * totalRouteWeight;
            Route chosen = validRoutes[validRoutes.Count - 1];
            foreach (var route in validRoutes)
            {
                roll -= route.selectionWeight;
                if (roll <= 0f) { chosen = route; break; }
            }
            routePoints = (Transform[])chosen.waypoints.Clone();
            if (chosen.allowReverse && Random.value < 0.5f) System.Array.Reverse(routePoints);
            sideways = Random.Range(-chosen.lateralVariation, chosen.lateralVariation);
        }
        else
        {
            routePoints = legacyPoints.ToArray();
            if (randomWaypointOrder)
                for (int i = routePoints.Length - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    var temp = routePoints[i]; routePoints[i] = routePoints[j]; routePoints[j] = temp;
                }
        }
        if (routePoints.Length < 2) return;
        foreach (var point in routePoints) if (point == null) return;
        Vector3 facing = Vector3.ProjectOnPlane(routePoints[1].position - routePoints[0].position, Vector3.up);
        Vector3 offset = facing.sqrMagnitude > 0.001f ? Vector3.Cross(Vector3.up, facing.normalized) * sideways : Vector3.zero;
        Vector3 start = routePoints[0].position + offset;
        foreach (var actor in actors)
            if (actor != null && (actor.transform.position - start).sqrMagnitude < minimumSpawnSeparation * minimumSpawnSeparation) return;
        var prefab = prefabs[Random.Range(0, prefabs.Count)];
        if (prefab == null) return;
        Quaternion rotation = facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : prefab.transform.rotation;
        var instance = Instantiate(prefab, start, rotation, spawnedParent != null ? spawnedParent : transform);
        actors.Add(instance);
        instance.speed *= RandomBetween(speedMultiplierRange, 0.01f);
        instance.waitAtWaypoint += RandomBetween(extraWaypointWaitRange, 0f);
        var fade = instance.GetComponent<WaypointActorFade>();
        if (fade == null) fade = instance.gameObject.AddComponent<WaypointActorFade>();
        fade.fadeDuration = fadeDuration;
        instance.SetOneWayRoute(routePoints, offset);
    }

    private void OnDestroy()
    {
        foreach (var actor in actors) if (actor != null) Destroy(actor.gameObject);
    }
}