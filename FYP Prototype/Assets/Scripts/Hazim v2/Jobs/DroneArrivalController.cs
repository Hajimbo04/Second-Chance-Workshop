using System.Collections;
using UnityEngine;

public class DroneArrivalController : MonoBehaviour
{
    [Header("Route")]
    [Tooltip("Optional child transform to move (e.g. DroneRoot/DroneModel). Leave empty to move this GameObject.")]
    public Transform droneTarget;
    public Transform startPoint;
    public Transform windowPoint;

    [Header("Timing")]
    [Tooltip("Total approach time in the final seconds of the shift, including travel and turning.")]
    [Min(0.1f)]
    public float approachDuration = 30f;

    [Tooltip("Final portion of the approach reserved for turning at the window. Zero turns during travel.")]
    [Min(0f)]
    public float turnDuration = 5f;

    [Header("Hover Motion")]
    public bool enableHover = true;
    [Tooltip("Maximum vertical offset in world units. 0.025 is 2.5 cm at normal Unity scale.")]
    [Min(0f)] public float hoverHeight = 0.025f;
    [Tooltip("Maximum sideways offset relative to the drone facing direction.")]
    [Min(0f)] public float sidewaysSway = 0.008f;
    [Tooltip("Up/down cycles per second.")]
    [Min(0f)] public float hoverFrequency = 0.6f;
    [Tooltip("Left/right cycles per second.")]
    [Min(0f)] public float swayFrequency = 0.35f;

    [Header("Audio Integration")]
    [SerializeField] private DroneAudioBridge audioBridge;

    [Header("Workshop Explosion")]
    [Tooltip("Transform where the explosion VFX/sound will spawn (e.g., just beyond the workshop window).")]
    public Transform explosionPoint;
    [Tooltip("Explosion VFX prefab to instantiate at the explosion point.")]
    public GameObject explosionVfxPrefab;
    [Tooltip("Delay in seconds between missile trigger and explosion.")]
    [Min(0f)] public float explosionDelay = 1.5f;

    private bool hasTriggeredScan = false;
    private bool hasTriggeredMissile = false;
    private bool hasTriggeredExplosion = false;
    private Coroutine explosionCoroutine;
    private bool attemptArmed = false;

    private Vector3 routePosition;
    private Quaternion routeRotation;
    private bool hasRoutePose;
    private float hoverTime;

    private void OnEnable()
    {
        ShiftTimerManager.OnTimeUpdated += UpdatePosition;
    }

    private void Start()
    {
        // Synchronise if this component becomes active after the timer starts.
        var timer = ShiftTimerManager.Instance;

        if (timer != null &&
            timer.CurrentState != ShiftTimerManager.ShiftState.NotStarted)
        {
            UpdatePosition(timer.TimeRemaining, timer.TotalDuration);
        }
        else
        {
            ResetPosition();
        }

        if (audioBridge != null && droneTarget != null)
        {
            audioBridge.FollowTarget = droneTarget;
        }
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnTimeUpdated -= UpdatePosition;
        CancelPendingExplosion();
    }

    private void UpdatePosition(float remaining, float total)
    {
        if (startPoint == null || windowPoint == null || total <= 0f)
            return;

        float approach = Mathf.Min(Mathf.Max(0.1f, approachDuration), total);
        // Reserve some travel time even when the shift is shorter than the turn setting.
        float minimumTravel = Mathf.Min(0.1f, approach);
        float turn = Mathf.Clamp(turnDuration, 0f, approach - minimumTravel);
        float travel = approach - turn;

        float moveProgress = Mathf.Clamp01((approach - remaining) / travel);
        float turnProgress = turn > 0f
            ? Mathf.Clamp01((turn - remaining) / turn)
            : moveProgress;

        // Re-arm triggers when a new attempt begins (e.g. Retry) so SFX/VFX fire every fail
        bool atApproachStart = remaining >= (approach - 0.05f);
        if (atApproachStart && attemptArmed && (hasTriggeredScan || hasTriggeredMissile || hasTriggeredExplosion))
        {
            ResetArrivalState();
        }
        if (!atApproachStart)
        {
            attemptArmed = true;
        }

    if (audioBridge == null) audioBridge = GetComponent<DroneAudioBridge>();

    // 1. Trigger Scan when the drone has finished turning at the window (turnProgress reaches 1.0)
    if (turnProgress >= 1f && !hasTriggeredScan)
    {
        hasTriggeredScan = true;
        if (audioBridge != null)
        {
            audioBridge.PlayScanningSound();
        }
    }

    // 2. Trigger Missile sound *after* the scan (e.g., slightly past turn completion or when moveProgress reaches max / arrival is fully settled)
    if (turnProgress >= 1f && moveProgress >= 0.99f && !hasTriggeredMissile)
    {
        // Optional short delay check or immediate trigger depending on your timing preference
        hasTriggeredMissile = true;
        if (audioBridge != null)
        {
            audioBridge.PlayIncomingMissile();
        }

        // 3. Trigger delayed workshop explosion
        if (!hasTriggeredExplosion && explosionPoint != null && explosionVfxPrefab != null && explosionDelay > 0f)
        {
            hasTriggeredExplosion = true;
            CancelPendingExplosion();
            explosionCoroutine = StartCoroutine(TriggerExplosionAfterDelay());
        }
        else if (!hasTriggeredExplosion && explosionPoint != null && explosionVfxPrefab != null)
        {
            // No delay - trigger immediately
            hasTriggeredExplosion = true;
            TriggerExplosion();
        }
    }

        routePosition = Vector3.Lerp(startPoint.position, windowPoint.position, moveProgress);
        routeRotation = Quaternion.Slerp(startPoint.rotation, windowPoint.rotation, turnProgress);
        hasRoutePose = true;
    }

    private void LateUpdate()
    {
        if (!hasRoutePose) return;
        var timer = ShiftTimerManager.Instance;
        bool paused = timer != null && timer.CurrentState == ShiftTimerManager.ShiftState.Paused;
        if (enableHover && !paused) hoverTime += Time.deltaTime;

        Vector3 offset = Vector3.zero;
        if (enableHover)
        {
            float vertical = Mathf.Sin(hoverTime * Mathf.Max(0f, hoverFrequency) * Mathf.PI * 2f)
                * Mathf.Max(0f, hoverHeight);
            float sideways = Mathf.Sin(hoverTime * Mathf.Max(0f, swayFrequency) * Mathf.PI * 2f)
                * Mathf.Max(0f, sidewaysSway);
            offset = Vector3.up * vertical + (routeRotation * Vector3.right) * sideways;
        }
        // Offset the timer-driven pose, never last frame's position, to prevent drift.
        Transform target = droneTarget != null ? droneTarget : transform;
        target.SetPositionAndRotation(routePosition + offset, routeRotation);
    }

    private void ResetPosition()
    {
        if (startPoint == null) return;
        routePosition = startPoint.position;
        routeRotation = startPoint.rotation;
        hasRoutePose = true;
        Transform target = droneTarget != null ? droneTarget : transform;
        target.SetPositionAndRotation(routePosition, routeRotation);

        ResetArrivalState();
    }

    private void ResetArrivalState()
    {
        CancelPendingExplosion();
        hasTriggeredScan = false;
        hasTriggeredMissile = false;
        hasTriggeredExplosion = false;
        attemptArmed = false;
    }

    private void CancelPendingExplosion()
    {
        if (explosionCoroutine != null)
        {
            StopCoroutine(explosionCoroutine);
            explosionCoroutine = null;
        }
    }

    private IEnumerator TriggerExplosionAfterDelay()
    {
        yield return new WaitForSeconds(explosionDelay);
        explosionCoroutine = null;
        TriggerExplosion();
    }

    private void TriggerExplosion()
    {
        if (explosionPoint == null || explosionVfxPrefab == null) return;

        // Instantiate VFX at explosion point
        GameObject vfxInstance = Instantiate(explosionVfxPrefab, explosionPoint.position, explosionPoint.rotation);

        // Play explosion sound via audio bridge (at workshop position, not drone position)
        if (audioBridge != null)
        {
            audioBridge.PlayExplosionSound(explosionPoint.position);
        }

        // Optional: auto-destroy VFX after some time (safety cleanup)
        // Most VFX prefabs handle their own lifetime, but we can add a fallback
        var ps = vfxInstance.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            float lifetime = ps.main.duration + ps.main.startLifetime.constantMax;
            Destroy(vfxInstance, Mathf.Max(lifetime, 10f));
        }
        else
        {
            Destroy(vfxInstance, 10f);
        }
    }
}