using UnityEngine;

public class PhysicalReplacementPart : MonoBehaviour 
{ 
    [Tooltip("The ID linking this physical object to the PartsBin UI count.")]
    public string partID;

    [Tooltip("Euler rotation offset applied while this part is held by the tweezers, to correct for the model's pivot/axis orientation.")]
    public Vector3 heldRotationOffset = Vector3.zero;
}