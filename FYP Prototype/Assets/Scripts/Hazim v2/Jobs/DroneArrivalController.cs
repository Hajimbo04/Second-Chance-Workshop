using UnityEngine;

public class DroneArrivalController : MonoBehaviour
{
    [Header("Route")]
    public Transform startPoint;
    public Transform windowPoint;

    [Header("Timing")]
    [Tooltip("Total approach time in the final seconds of the shift, including travel and turning.")]
    [Min(0.1f)]
    public float approachDuration = 30f;

    [Tooltip("Final portion of the approach reserved for turning at the window. Zero turns during travel.")]
    [Min(0f)]
    public float turnDuration = 5f;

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
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnTimeUpdated -= UpdatePosition;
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

        transform.SetPositionAndRotation(
            Vector3.Lerp(startPoint.position, windowPoint.position, moveProgress),
            Quaternion.Slerp(startPoint.rotation, windowPoint.rotation, turnProgress)
        );
    }
    private void ResetPosition()
    {
        if (startPoint != null)
        {
            transform.SetPositionAndRotation(
                startPoint.position, startPoint.rotation);
        }
    }
}