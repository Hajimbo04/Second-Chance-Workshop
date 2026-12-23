using System.Collections;
using UnityEngine;

public class DroneArrivalController : MonoBehaviour
{
    [Header("Route")]
    [Tooltip("Optional child transform to move (e.g. DroneRoot/DroneModel). Leave empty to move this GameObject.")]
    public Transform droneTarget;
    public Transform startPoint;
    public Transform windowPoint;

    [Header("Cutscene Visibility")]
    [Tooltip("Optional model root whose renderers are hidden outside the lose cutscene. Defaults to Drone Target or this object.")]
    public Transform droneVisualRoot;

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
    private Renderer[] droneRenderers;
    private bool[] originalForceRenderingOff;

    private void Awake()
    {
        Transform visualRoot = droneVisualRoot != null ? droneVisualRoot : (droneTarget != null ? droneTarget : transform);
        droneRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
        originalForceRenderingOff = new bool[droneRenderers.Length];
        for (int i = 0; i < droneRenderers.Length; i++)
            originalForceRenderingOff[i] = droneRenderers[i].forceRenderingOff;
        SetDroneVisible(false);
    }

    private void SetDroneVisible(bool visible)
    {
        if (droneRenderers == null) return;
        for (int i = 0; i < droneRenderers.Length; i++)
        {
            if (droneRenderers[i] != null)
                droneRenderers[i].forceRenderingOff = !visible || originalForceRenderingOff[i];
        }
    }

    private void OnEnable()
    {
        LoseCutsceneController.PlaybackStateChanged += SetDroneVisible;
        LoseCutsceneController cutscene = FindFirstObjectByType<LoseCutsceneController>();
        SetDroneVisible(cutscene != null && cutscene.IsPlaying);
        ShiftTimerManager.OnTimeUpdated += UpdatePosition;
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
        ShiftTimerManager.OnShiftWon += HandleShiftWon;
        ShiftTimerManager.OnShiftLost += HandleShiftLost;
    }

    private void Start()
    {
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
        LoseCutsceneController.PlaybackStateChanged -= SetDroneVisible;
        SetDroneVisible(false);
        ShiftTimerManager.OnTimeUpdated -= UpdatePosition;
        ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
        ShiftTimerManager.OnShiftWon -= HandleShiftWon;
        ShiftTimerManager.OnShiftLost -= HandleShiftLost;
        CancelPendingExplosion();
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        ResetPosition();
    }

    private void HandleShiftWon(ShiftTimerManager.DayConfig config)
    {
        CancelPendingExplosion();
        ResetPosition();
    }

    private void HandleShiftLost(ShiftTimerManager.DayConfig config)
    {
        TriggerAttackSequence();
    }

    private bool ShouldSuppressAttack()
    {
        var timer = ShiftTimerManager.Instance;
        if (timer == null) return false;
        if (timer.CurrentState == ShiftTimerManager.ShiftState.DayWon) return true;
        if (!timer.IsPCTutorial && timer.useRentQuotaWinRule && timer.IsCurrentShiftQuotaMet()) return true;
        return false;
    }

    private void UpdatePosition(float remaining, float total)
    {
        if (startPoint == null || windowPoint == null || total <= 0f)
            return;

        float approach = Mathf.Min(Mathf.Max(0.1f, approachDuration), total);
        float minimumTravel = Mathf.Min(0.1f, approach);
        float turn = Mathf.Clamp(turnDuration, 0f, approach - minimumTravel);
        float travel = approach - turn;

        float moveProgress = Mathf.Clamp01((approach - remaining) / travel);
        float turnProgress = turn > 0f
            ? Mathf.Clamp01((turn - remaining) / turn)
            : moveProgress;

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

        bool suppressAttack = ShouldSuppressAttack();

        if (!suppressAttack && turnProgress >= 1f && !hasTriggeredScan)
        {
            hasTriggeredScan = true;
            if (audioBridge != null)
            {
                audioBridge.PlayScanningSound();
            }
        }

        if (!suppressAttack && remaining <= 0.01f && turnProgress >= 1f && moveProgress >= 0.99f && !hasTriggeredMissile)
        {
            TriggerAttackSequence();
        }

        routePosition = Vector3.Lerp(startPoint.position, windowPoint.position, moveProgress);
        routeRotation = Quaternion.Slerp(startPoint.rotation, windowPoint.rotation, turnProgress);
        hasRoutePose = true;
    }

    private void TriggerAttackSequence()
    {
        if (audioBridge == null) audioBridge = GetComponent<DroneAudioBridge>();

        if (!hasTriggeredScan)
        {
            hasTriggeredScan = true;
            if (audioBridge != null)
            {
                audioBridge.PlayScanningSound();
            }
        }

        if (!hasTriggeredMissile)
        {
            hasTriggeredMissile = true;
            if (audioBridge != null)
            {
                audioBridge.PlayIncomingMissile();
            }

            if (!hasTriggeredExplosion && explosionPoint != null && explosionVfxPrefab != null && explosionDelay > 0f)
            {
                hasTriggeredExplosion = true;
                CancelPendingExplosion();
                explosionCoroutine = StartCoroutine(TriggerExplosionAfterDelay());
            }
            else if (!hasTriggeredExplosion && explosionPoint != null && explosionVfxPrefab != null)
            {
                hasTriggeredExplosion = true;
                TriggerExplosion();
            }
        }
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
        GameObject vfxInstance = Instantiate(explosionVfxPrefab, explosionPoint.position, explosionPoint.rotation);
        if (audioBridge != null)
        {
            audioBridge.PlayExplosionSound(explosionPoint.position);
        }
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