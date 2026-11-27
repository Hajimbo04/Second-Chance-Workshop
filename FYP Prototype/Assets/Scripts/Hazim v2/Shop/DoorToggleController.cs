using UnityEngine;
using UnityEngine.Events;

/// <summary>Door movement and legacy visibility swapping, independent of buttons and objectives.</summary>
[DisallowMultipleComponent]
public class DoorToggleController : MonoBehaviour
{
    [Header("Animated Movement")]
    [Tooltip("Enable to move a real door instead of swapping closed/open objects.")]
    public bool useAnimatedMovement = false;
    [Tooltip("Hinge pivot or sliding-door transform. Its initial local pose is the CLOSED pose.")]
    public Transform doorPivot;
    [Tooltip("Rotation relative to the closed pose. For a hinged door try (0, 90, 0) or (0, -90, 0).")]
    public Vector3 openRotationOffset = new Vector3(0f, 90f, 0f);
    [Tooltip("Translation relative to the closed pose, in parent-local coordinates. Use for sliding doors.")]
    public Vector3 openPositionOffset = Vector3.zero;
    [Min(0f)] public float animationDuration = 1f;

    [Header("Optional Second Door Leaf")]
    [Tooltip("For double doors, assign the other leaf's hinge. Use separate sibling hinges, not nested hinges.")]
    public Transform secondDoorPivot;
    public Vector3 secondOpenRotationOffset = new Vector3(0f, -90f, 0f);
    public Vector3 secondOpenPositionOffset = Vector3.zero;

    [Header("Legacy Visibility Mode (Ignored During Animated Movement)")]
    [Tooltip("Closed visuals: hidden when open, shown when closed.")]
    public GameObject[] objectsToHide;
    [Tooltip("Open visuals: shown when open, hidden when closed.")]
    public GameObject[] objectsToShow;

    [Header("Initial State")]
    public bool startOpen = false;
    public bool IsOpen { get; private set; }
    public bool IsLocked { get; private set; }
    public bool IsMoving { get; private set; }

    [Header("Optional Events (Audio Setup By Yong Seng)")]
    public UnityEvent onOpening = new UnityEvent();
    public UnityEvent onClosing = new UnityEvent();
    public UnityEvent onOpened = new UnityEvent();
    public UnityEvent onClosed = new UnityEvent();

    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Vector3 secondClosedPosition;
    private Quaternion secondClosedRotation;
    private float progress;
    private bool Animate => useAnimatedMovement && doorPivot != null;

    private void Awake()
    {
        if (doorPivot != null)
        {
            closedPosition = doorPivot.localPosition;
            closedRotation = doorPivot.localRotation;
        }
        if (secondDoorPivot != null)
        {
            if (secondDoorPivot == doorPivot || (doorPivot != null &&
                (secondDoorPivot.IsChildOf(doorPivot) || doorPivot.IsChildOf(secondDoorPivot))))
            {
                Debug.LogWarning("[Door] Double-door hinges must be separate, not the same or nested transforms. Second leaf ignored.", this);
                secondDoorPivot = null;
            }
            else
            {
                secondClosedPosition = secondDoorPivot.localPosition;
                secondClosedRotation = secondDoorPivot.localRotation;
            }
        }
        if (useAnimatedMovement && doorPivot == null)
            Debug.LogWarning("[Door] Assign Door Pivot to animate. Falling back to legacy visibility mode.", this);
        IsOpen = startOpen;
        progress = startOpen ? 1f : 0f;
        if (Animate) ApplyAnimatedPose();
        else ApplyVisibility();
    }

    public void SetLocked(bool locked)
    {
        IsLocked = locked;
        if (locked) CloseDoor();
    }

    public void OpenDoor() { if (!IsLocked) SetDoorState(true); }
    public void CloseDoor() { SetDoorState(false); }
    public void ToggleDoor() { if (!IsLocked) SetDoorState(!IsOpen); }

    private void SetDoorState(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        IsMoving = Animate;
        if (open) onOpening?.Invoke();
        else onClosing?.Invoke();
        // A listener may reverse the requested state or disable this component.
        if (IsOpen != open) return;
        if (Animate && animationDuration > 0f && isActiveAndEnabled) return;
        FinishMovement();
    }

    private void Update()
    {
        if (!IsMoving) return;
        float target = IsOpen ? 1f : 0f;
        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / Mathf.Max(0.001f, animationDuration));
        ApplyAnimatedPose();
        if (Mathf.Approximately(progress, target)) FinishMovement();
    }

    private void ApplyAnimatedPose()
    {
        if (doorPivot == null) return;
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        doorPivot.localPosition = closedPosition + openPositionOffset * eased;
        doorPivot.localRotation = closedRotation * Quaternion.Euler(openRotationOffset * eased);
        if (secondDoorPivot != null)
        {
            secondDoorPivot.localPosition = secondClosedPosition + secondOpenPositionOffset * eased;
            secondDoorPivot.localRotation = secondClosedRotation * Quaternion.Euler(secondOpenRotationOffset * eased);
        }
    }

    private void FinishMovement()
    {
        progress = IsOpen ? 1f : 0f;
        IsMoving = false;
        if (Animate) ApplyAnimatedPose();
        else ApplyVisibility();
        if (IsOpen) onOpened?.Invoke();
        else onClosed?.Invoke();
    }

    private void OnDisable()
    {
        // Leave a deterministic pose if the controller is disabled mid-animation.
        if (!IsMoving) return;
        progress = IsOpen ? 1f : 0f;
        IsMoving = false;
        if (Animate) ApplyAnimatedPose();
    }

    private void ApplyVisibility()
    {
        SetVisible(objectsToHide, !IsOpen);
        SetVisible(objectsToShow, IsOpen);
    }

    private static void SetVisible(GameObject[] objects, bool visible)
    {
        if (objects == null) return;
        foreach (GameObject item in objects)
            if (item != null && item.activeSelf != visible) item.SetActive(visible);
    }
}