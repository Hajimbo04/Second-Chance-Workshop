using UnityEngine;

/// <summary>Attach to the Bolt-tagged screw root, not its collider child.</summary>
[DisallowMultipleComponent]
public class ScrewTypeRequirement : MonoBehaviour
{
    public ScrewdriverType requiredType = ScrewdriverType.Type1;
}