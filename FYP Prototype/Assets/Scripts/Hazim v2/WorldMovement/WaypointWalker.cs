using UnityEngine;

/// <summary>Shared simple route movement for placeholder cars and pedestrians.</summary>
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class WaypointWalker : MonoBehaviour
{
    public enum RouteMode { Loop, PingPong, StopAtEnd }
    public Transform[] waypoints;
    public RouteMode routeMode = RouteMode.Loop;
    [Min(0f)] public float speed = 3f;
    [Min(0f)] public float turnSpeed = 180f;
    [Min(0f)] public float waitAtWaypoint = 0f;
    [Min(0.01f)] public float arrivalDistance = 0.05f;
    public bool moveOnStart = true;
    public bool faceMovementDirection = true;
    [Tooltip("Keep movement at the starting height. Put waypoint markers at the actor's centre height.")]
    public bool keepStartingHeight = true;
    public bool IsMoving { get; private set; }
    public Vector3 TravelDirection { get; private set; }
    public event System.Action RouteFinished;
    private bool routeFinished;
    private Rigidbody body;
    private int index;
    private int direction = 1;
    private float waitRemaining;
    private float startingHeight;
    private Vector3 routeOffset;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        startingHeight = body.position.y;
        IsMoving = moveOnStart;
    }

    public void SetOneWayRoute(Transform[] route, Vector3 offset = default)
    {
        waypoints = route;
        routeOffset = offset;
        routeMode = RouteMode.StopAtEnd;
        index = 0;
        direction = 1;
        waitRemaining = 0f;
        routeFinished = false;
        startingHeight = transform.position.y;
        IsMoving = true;
    }

    public void StartMoving() { if (!routeFinished) IsMoving = true; }
    public void StopMoving() { IsMoving = false; TravelDirection = Vector3.zero; }

    private void FixedUpdate()
    {
        TravelDirection = Vector3.zero;
        if (!IsMoving || speed <= 0f || waypoints == null || waypoints.Length == 0) return;
        var timer = ShiftTimerManager.Instance;
        if (timer != null && (timer.CurrentState == ShiftTimerManager.ShiftState.DayWon ||
            timer.CurrentState == ShiftTimerManager.ShiftState.DayLostEviction)) return;
        if (waitRemaining > 0f) { waitRemaining -= Time.fixedDeltaTime; return; }
        index = Mathf.Clamp(index, 0, waypoints.Length - 1);
        if (waypoints[index] == null) { AdvanceWaypoint(); return; }
        Vector3 target = waypoints[index].position + routeOffset;
        if (keepStartingHeight) target.y = startingHeight;
        Vector3 delta = target - body.position;
        if (delta.sqrMagnitude <= arrivalDistance * arrivalDistance)
        {
            waitRemaining = waitAtWaypoint;
            AdvanceWaypoint();
            return;
        }
        TravelDirection = delta.normalized;
        body.MovePosition(Vector3.MoveTowards(body.position, target, speed * Time.fixedDeltaTime));
        if (faceMovementDirection)
        {
            Vector3 facing = Vector3.ProjectOnPlane(TravelDirection, Vector3.up);
            if (facing.sqrMagnitude > 0.001f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation,
                    Quaternion.LookRotation(facing), turnSpeed * Time.fixedDeltaTime));
        }
    }

    private void FinishRoute()
    {
        StopMoving();
        if (routeFinished) return;
        routeFinished = true;
        RouteFinished?.Invoke();
    }

    private void AdvanceWaypoint()
    {
        if (waypoints.Length == 1) { FinishRoute(); return; }
        int next = index + direction;
        if (next >= 0 && next < waypoints.Length) { index = next; return; }
        if (routeMode == RouteMode.StopAtEnd) { FinishRoute(); return; }
        if (routeMode == RouteMode.Loop) index = 0;
        else { direction = -direction; index += direction; }
    }
}