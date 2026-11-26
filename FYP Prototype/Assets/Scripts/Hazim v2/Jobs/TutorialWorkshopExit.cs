using UnityEngine;

/// <summary>Place a trigger just OUTSIDE the workshop doorway.</summary>
[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public class TutorialWorkshopExit : MonoBehaviour
{
    public ShiftTimerManager timerManager;
    [Tooltip("Player root containing the CharacterController and body colliders. Auto-found if empty.")]
    public Transform playerRoot;

    private void Reset() { GetComponent<BoxCollider>().isTrigger = true; }
    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (playerRoot == null)
        {
            var player = FindFirstObjectByType<FirstPersonController>();
            if (player != null) playerRoot = player.transform;
        }
    }
    private void OnTriggerEnter(Collider other)
    {
        if (playerRoot == null || (other.transform != playerRoot && !other.transform.IsChildOf(playerRoot))) return;
        if (timerManager == null) timerManager = ShiftTimerManager.Instance;
        if (timerManager != null) timerManager.TryWinFromWorkshopExit();
    }
}