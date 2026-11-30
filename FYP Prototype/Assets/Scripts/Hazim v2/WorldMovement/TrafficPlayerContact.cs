using UnityEngine;

/// <summary>Car pushback / respawn, or gentle pedestrian separation. No audio or UI.</summary>
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
[DisallowMultipleComponent]
public class TrafficPlayerContact : MonoBehaviour
{
    public enum ContactMode { Pushback, Respawn }
    public ContactMode contactMode = ContactMode.Pushback;
    [Min(0f)] public float pushSpeed = 8f;
    [Min(0.01f)] public float pushDuration = 0.45f;
    [Min(0f)] public float hitCooldown = 1.5f;
    [Tooltip("Used only by Respawn mode. Put just outside the shop, clear of the road.")]
    public Transform respawnPoint;
    public bool logHits = true;
    private BoxCollider hitBox;
    private Vector3 previousCenter;
    private bool hasPreviousCenter;
    private FirstPersonController lastPlayer;
    private float nextAllowedHit;
    private RaycastHit[] sweepHits = new RaycastHit[16];

    private void Awake()
    {
        hitBox = GetComponent<BoxCollider>();
        hitBox.isTrigger = true;
        var body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
    }

    private void OnTriggerEnter(Collider other) { TryContact(other); }
    private void OnTriggerStay(Collider other) { TryContact(other); }

    private void FixedUpdate()
    {
        // Sweep the contact box between physics steps to reduce missed fast-car hits.
        Vector3 center = transform.TransformPoint(hitBox.center);
        Vector3 motion = center - previousCenter;
        if (hasPreviousCenter && motion.sqrMagnitude > 0.000001f)
        {
            Vector3 scale = transform.lossyScale;
            Vector3 halfSize = Vector3.Scale(hitBox.size * 0.5f,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int count;
            do
            {
                count = Physics.BoxCastNonAlloc(previousCenter, halfSize, motion.normalized, sweepHits,
                    transform.rotation, motion.magnitude, Physics.AllLayers, QueryTriggerInteraction.Collide);
                if (count < sweepHits.Length) break;
                System.Array.Resize(ref sweepHits, sweepHits.Length * 2);
            } while (true);
            for (int i = 0; i < count; i++) TryContact(sweepHits[i].collider);
        }
        previousCenter = center;
        hasPreviousCenter = true;
    }

    private void OnDisable() { hasPreviousCenter = false; }

    private void TryContact(Collider other)
    {
        if (other == null || !isActiveAndEnabled || Time.timeScale <= 0f) return;
        var player = other.GetComponentInParent<FirstPersonController>();
        if (player == null || !player.isActiveAndEnabled || !player.canMove) return;
        var timer = ShiftTimerManager.Instance;
        if (timer != null && timer.CurrentState != ShiftTimerManager.ShiftState.Active &&
            timer.CurrentState != ShiftTimerManager.ShiftState.NotStarted) return;
        if (player == lastPlayer && Time.time < nextAllowedHit) return;
        if (contactMode == ContactMode.Respawn && respawnPoint == null)
        {
            if (logHits) Debug.LogWarning("[Traffic] Assign Respawn Point before using Respawn mode.", this);
            lastPlayer = player; nextAllowedHit = Time.time + Mathf.Max(0.1f, hitCooldown);
            return;
        }
        lastPlayer = player;
        nextAllowedHit = Time.time + Mathf.Max(0.1f, hitCooldown);
        if (contactMode == ContactMode.Respawn)
        {
            player.RespawnAt(respawnPoint);
            if (logHits) Debug.Log("[Traffic] Player returned to the shop spawn point.", this);
            return;
        }
        Vector3 away = Vector3.ProjectOnPlane(player.transform.position - hitBox.bounds.center, Vector3.up);
        var walker = GetComponent<WaypointWalker>();
        Vector3 travel = walker != null ? walker.TravelDirection : transform.forward;
        if (away.sqrMagnitude < 0.001f) away = Vector3.ProjectOnPlane(travel, Vector3.up);
        if (away.sqrMagnitude < 0.001f) away = transform.right;
        player.ApplyPushback(away.normalized * pushSpeed, pushDuration);
        if (logHits) Debug.Log("[Traffic] Player pushed away from vehicle/pedestrian.", this);
    }
}