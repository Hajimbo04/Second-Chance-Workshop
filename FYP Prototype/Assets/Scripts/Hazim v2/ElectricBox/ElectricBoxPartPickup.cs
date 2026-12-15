using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class ElectricBoxPartPickup : MonoBehaviour
{
    [Tooltip("Must exactly match the Part ID on the assembly entry.")]
    public string partId = "FuseBlock";
    public string displayName = "Fuse Block";
}