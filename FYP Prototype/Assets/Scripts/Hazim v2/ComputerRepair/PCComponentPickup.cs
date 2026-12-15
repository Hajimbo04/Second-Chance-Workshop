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
        var legacyParts = GetComponentsInChildren<ReplaceableComponent>(true);
        foreach (var part in legacyParts) part.autoInvertTarget = null;
        foreach (var part in legacyParts)
            part.InitializeState(ReplaceableComponent.ComponentState.Repaired);
    }
}