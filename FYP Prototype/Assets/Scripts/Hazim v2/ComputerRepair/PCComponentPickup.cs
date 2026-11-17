/// <summary>Locker-spawned PC component. Components are always installation-ready.</summary>
public class PCComponentPickup : ElectricBoxPartPickup
{
    private void Reset()
    {
        partId = "PC_CPU";
        displayName = "PC Component";
    }
    private void Start() { EnsureUndamaged(); }
    public void EnsureUndamaged()
    {
        // Compatibility with prefab copies that still contain donor damage scripts.
        var legacyParts = GetComponentsInChildren<ReplaceableComponent>(true);
        foreach (var part in legacyParts) part.autoInvertTarget = null;
        foreach (var part in legacyParts)
            part.InitializeState(ReplaceableComponent.ComponentState.Repaired);
    }
}