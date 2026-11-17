using UnityEngine;

/// <summary>Keep this object active and separate from the hidden installed model.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class ElectricBoxSocket : MonoBehaviour
{
    [Tooltip("Optional duplicate mesh with a translucent material. No pickup scripts on it.")]
    public GameObject ghostVisual;
    [Tooltip("Hide the ghost until this socket is highlighted. Collider objects stay active for raycasts.")]
    public bool showGhostOnlyWhenHighlighted = true;
    private Renderer[] ghostRenderers;

    protected virtual void Awake()
    {
        CacheGhostRenderers();
        UpdateGhostVisibility(false);
    }
    private void CacheGhostRenderers()
    {
        ghostRenderers = ghostVisual != null ? ghostVisual.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
    }
    private void UpdateGhostVisibility(bool show)
    {
        if (ghostRenderers == null) CacheGhostRenderers();
        bool visible = !IsInstalled && isActiveAndEnabled && (!showGhostOnlyWhenHighlighted || show);
        foreach (Renderer renderer in ghostRenderers)
            if (renderer != null) renderer.enabled = visible;
    }
    [Tooltip("Optional InteractableOutline on this socket, encompassing its ghost mesh.")]
    public InteractableOutline outline;
    public ElectricBoxAssemblyController Assembly { get; private set; }
    public string PartId { get; private set; }
    public bool IsInstalled { get; private set; }
    private bool highlighted;
    private bool heldPartGuidance;

    public void Bind(ElectricBoxAssemblyController assembly, string id)
    {
        Assembly = assembly;
        PartId = id;
        IsInstalled = false;
        gameObject.SetActive(true);
        heldPartGuidance = false;
        if (ghostVisual != null && ghostVisual != gameObject) ghostVisual.SetActive(true);
        CacheGhostRenderers();
        if (outline == null) outline = GetComponent<InteractableOutline>();
        SetHighlight(false);
    }
    public void SetHighlight(bool show)
    {
        show = (show || heldPartGuidance) && !IsInstalled && isActiveAndEnabled;
        UpdateGhostVisibility(show);
        if (highlighted == show) return;
        highlighted = show;
        if (outline == null) return;
        if (show) outline.ShowOutline(); else outline.HideOutline();
    }
    public void SetHeldPartGuidance(bool show)
    {
        heldPartGuidance = show;
        SetHighlight(false);
    }
    public void MarkInstalled()
    {
        heldPartGuidance = false;
        IsInstalled = true;
        SetHighlight(false);
        if (ghostVisual != null) ghostVisual.SetActive(false);
        gameObject.SetActive(false);
    }
    protected virtual void OnDisable() { heldPartGuidance = false; SetHighlight(false); }
}