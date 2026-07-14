using UnityEngine;

public class MinigameManager : MonoBehaviour
{
    public static MinigameManager Instance { get; private set; }

    // Public getter so the PrecisionWorkbenchManager knows when to block interactions
    public bool IsInMinigame => isInMinigame;

    private bool isInMinigame = false;
    private RepairMinigameTrigger activeTrigger;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void StartMinigame(RepairMinigameTrigger trigger)
    {
        if (isInMinigame) return;
        
        activeTrigger = trigger;
        isInMinigame = true;

        // Turn on the 3D puzzle elements packed inside the spawned prefab
        if (activeTrigger.minigame3DGroup != null)
        {
            activeTrigger.minigame3DGroup.SetActive(true);
            Debug.Log($"[Minigame State] Activated 3D Puzzle on spawned prefab: {activeTrigger.minigameType}");
        }
    }

    public void ExitMinigame()
    {
        if (!isInMinigame) return;

        // Hide the 3D puzzle elements on the prefab
        if (activeTrigger != null && activeTrigger.minigame3DGroup != null)
        {
            activeTrigger.minigame3DGroup.SetActive(false);
        }

        isInMinigame = false;
        activeTrigger = null;
    }
}