using UnityEngine;

/// <summary>Runtime link between a real installed model and its assembly slot.</summary>
[DisallowMultipleComponent]
public class InstalledAssemblyPart : MonoBehaviour
{
    public ElectricBoxAssemblyController Assembly { get; private set; }
    public ElectricBoxSocket Socket { get; private set; }
    public string PartId { get; private set; }
    public void Configure(ElectricBoxAssemblyController assembly, ElectricBoxSocket socket, string id)
    {
        Assembly = assembly; Socket = socket; PartId = id;
    }
}