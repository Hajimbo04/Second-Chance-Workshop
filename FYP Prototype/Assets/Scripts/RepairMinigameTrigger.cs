using UnityEngine;

public class RepairMinigameTrigger : MonoBehaviour
{
    [Header("Minigame Configuration")]
    public string minigameType = "WireFix";

    [Tooltip("Drag the child 3D container object belonging to THIS prefab asset here.")]
    public GameObject minigame3DGroup;

    [Header("Mechanical Dependencies")]
    [SerializeField] private DonorDevice parentDevice;

    private void Awake()
    {
        if (parentDevice == null)
        {
            parentDevice = GetComponentInParent<DonorDevice>();
        }

        // Keep it turned off right when it spawns into the world
        if (minigame3DGroup != null)
        {
            minigame3DGroup.SetActive(false);
        }
    }

    public void TriggerZoomedMinigame()
    {
        // Optional safety gate check from before
        if (parentDevice != null && !parentDevice.isChassisUnbolted)
        {
            Debug.LogWarning($"[Minigame] Can't access {minigameType}! Chassis is bolted.");
            return;
        }

        if (MinigameManager.Instance != null)
        {
            MinigameManager.Instance.StartMinigame(this);
        }
    }
}