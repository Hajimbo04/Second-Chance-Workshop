using UnityEngine;

/// <summary>Dedicated look target for electric-box and PC repair views.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class RepairViewEntryCollider : MonoBehaviour
{
    [Tooltip("The ElectricBoxCloseupView on the electric box or Full PC root.")]
    public ElectricBoxCloseupView targetView;

    private void Reset()
    {
        targetView = GetComponentInParent<ElectricBoxCloseupView>();
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        if (targetView == null) targetView = GetComponentInParent<ElectricBoxCloseupView>();
        // Interaction only: must not push loose parts or block the player's body.
        GetComponent<BoxCollider>().isTrigger = true;
    }

    public ElectricBoxCloseupView TargetView => targetView;
}