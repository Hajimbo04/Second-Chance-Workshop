using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class ShiftDoorTrigger : MonoBehaviour
{
    [Header("Detection Settings")]
    [Tooltip("Tag used to identify the player GameObject.")]
    public string playerTag = "Player";

    [Tooltip("If true, this trigger will only activate once and ignore subsequent collisions.")]
    public bool triggerOnce = true;

    public ShiftTimerManager timerManager;

    [Header("Feedback")]
    public AudioSource audioSource;
    public AudioClip triggerSound;

    [Header("Optional Events")]
    public UnityEvent onShiftTriggered;

    private bool hasTriggered = false;

    private void Awake()
    {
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
            if (timerManager.startFromDayButton) return;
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

    public void ResetTrigger()
    {
        hasTriggered = false;
    }
}

