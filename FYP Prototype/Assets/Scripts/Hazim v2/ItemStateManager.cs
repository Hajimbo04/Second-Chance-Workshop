using UnityEngine;

public enum ItemState
{
    Inspection,
    Disassembly,
    InternalRepair,
    SurfacePrep,
    Finishing,
    Reassembly,
    Completed // Phase 10.3: Added so items only finish after all bolts are screwed back in!
}

public class ItemStateManager : MonoBehaviour
{
    [Header("Current Phase")]
    public ItemState currentState = ItemState.Disassembly;

    public void ChangeState(ItemState newState)
    {
        currentState = newState;
        Debug.Log($"[State Manager] Game Phase updated to: {currentState}");
    }

    public bool IsInState(ItemState stateToCheck)
    {
        return currentState == stateToCheck;
    }
}