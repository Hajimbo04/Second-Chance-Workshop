using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public class TutorialWorkshopEntry : MonoBehaviour
{
    public ShiftTimerManager timerManager;
    public Transform playerRoot;

    private void Reset() { GetComponent<BoxCollider>().isTrigger = true; }
    private void Awake() { GetComponent<BoxCollider>().isTrigger = true; }

    private void OnTriggerEnter(Collider other)
    {
        if (playerRoot == null)
        {
            var player = FindFirstObjectByType<FirstPersonController>();
            if (player != null) playerRoot = player.transform;
        }
        if (playerRoot == null || (other.transform != playerRoot && !other.transform.IsChildOf(playerRoot))) return;
        if (timerManager == null) timerManager = ShiftTimerManager.Instance;
        if (timerManager != null) timerManager.RegisterTutorialWorkshopEntry();
    }
}