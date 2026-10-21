using UnityEngine;

public enum ItemState
{
    Inspection,
    Disassembly,
    InternalRepair,
    SurfacePrep,
    Finishing,
    Reassembly,
    Completed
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