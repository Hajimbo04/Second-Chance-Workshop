using UnityEngine;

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
        GetComponent<BoxCollider>().isTrigger = true;
    }

    public ElectricBoxCloseupView TargetView => targetView;
}