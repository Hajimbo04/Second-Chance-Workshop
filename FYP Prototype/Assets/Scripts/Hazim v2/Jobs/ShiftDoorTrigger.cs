using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Attach this script to a GameObject with a Collider (set to 'Is Trigger').
/// When the player passes through/hits the collider (e.g. entering the workshop door),
/// legacy startup is supported only when Start From Day Button is disabled on the timer.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ShiftDoorTrigger : MonoBehaviour
{
    [Header("Detection Settings")]
    [Tooltip("Tag used to identify the player GameObject.")]
    public string playerTag = "Player";

    [Tooltip("If true, this trigger will only activate once and ignore subsequent collisions.")]
    public bool triggerOnce = true;

    [Tooltip("Optional direct reference to ShiftTimerManager. If null, will automatically find Instance.")]
    public ShiftTimerManager timerManager;

    [Header("Feedback (Optional)")]
    public AudioSource audioSource;
    public AudioClip triggerSound;

    [Header("Optional Events")]
    public UnityEvent onShiftTriggered;

    private bool hasTriggered = false;

    private void Awake()
    {
        // Ensure the attached collider is marked as a trigger
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    private void Start()
    {
        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null 
                ? ShiftTimerManager.Instance 
                : FindFirstObjectByType<ShiftTimerManager>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;

        // Check if the colliding object or any of its parents has the player tag
        if (IsPlayer(other))
        {
            TryStartShift();
        }
    }

    private bool IsPlayer(Collider col)
    {
        if (string.IsNullOrEmpty(playerTag)) return true;
        return col.CompareTag(playerTag) || (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag(playerTag));
    }

    public void TryStartShift()
    {
        if (triggerOnce && hasTriggered) return;
        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null 
                ? ShiftTimerManager.Instance 
                : FindFirstObjectByType<ShiftTimerManager>();
        }

        if (timerManager != null)
        {
            // The Start Day UI owns startup in button mode, even for external calls here.
            if (timerManager.startFromDayButton) return;

            // Only start if the timer hasn't started yet
            if (timerManager.CurrentState == ShiftTimerManager.ShiftState.NotStarted)
            {
                hasTriggered = true;
                timerManager.StartShift();

                if (audioSource != null && triggerSound != null)
                {
                    audioSource.PlayOneShot(triggerSound);
                }

                onShiftTriggered?.Invoke();
                Debug.Log($"[ShiftDoorTrigger] Player triggered door '{gameObject.name}'. Shift countdown started!");
            }
        }
        else
        {
            Debug.LogWarning("[ShiftDoorTrigger] Could not find ShiftTimerManager in the scene.");
        }
    }

    /// <summary>
    /// Resets the trigger flag (useful if day restarts/retries).
    /// </summary>
    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}

