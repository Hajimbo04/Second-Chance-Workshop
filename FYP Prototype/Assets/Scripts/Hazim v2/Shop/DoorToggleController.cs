using UnityEngine;

/// <summary>Swaps closed/open visuals independently of buttons and spawning.</summary>
[DisallowMultipleComponent]
public class DoorToggleController : MonoBehaviour
{
    [Tooltip("Closed visuals: hidden when open, shown when closed.")]
    public GameObject[] objectsToHide;
    [Tooltip("Open visuals: shown when open, hidden when closed.")]
    public GameObject[] objectsToShow;
    public bool startOpen = false;
    public bool IsOpen { get; private set; }

    private void Awake() { SetDoorState(startOpen); }
    public void OpenDoor() { SetDoorState(true); }
    public void CloseDoor() { SetDoorState(false); }
    public void ToggleDoor() { SetDoorState(!IsOpen); }

    private void SetDoorState(bool open)
    {
        IsOpen = open;
        SetVisible(objectsToHide, !open);
        SetVisible(objectsToShow, open);
    }

    private static void SetVisible(GameObject[] objects, bool visible)
    {
        if (objects == null) return;
        foreach (GameObject item in objects)
            if (item != null && item.activeSelf != visible) item.SetActive(visible);
    }
}