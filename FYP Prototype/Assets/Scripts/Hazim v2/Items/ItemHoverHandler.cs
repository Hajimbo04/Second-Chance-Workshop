using UnityEngine;

public class ItemHoverHandler : MonoBehaviour
{
    [Header("References")]
    public WorkshopViewManager viewManager;
    private ItemPickupController pickupController;

    [Header("Hover Visuals (Placeholder)")]
    public Color hoverTint = new Color(0.7f, 0.9f, 1f);
    private Color originalColor;
    private Renderer itemRenderer;
    private DirtyObject dirtyObject;
    public bool IsHovered { get; private set; } = false;

    void Start()
    {
        itemRenderer = GetComponent<Renderer>();
        dirtyObject = GetComponent<DirtyObject>();
        pickupController = GetComponent<ItemPickupController>();
        if (itemRenderer != null)
        {
            originalColor = itemRenderer.material.color;
        }
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
    }

    void Update()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode || Camera.main == null)
        {
            if (IsHovered) 
                SetOutlineState(false);
            
            return;
        }

        // F26: Don't highlight table items while another item is currently being inspected
        if (pickupController != null && !pickupController.isPickedUp && ItemPickupController.IsAnyOtherItemInspected(pickupController))
        {
            if (IsHovered)
                SetOutlineState(false);
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        bool hittingThisObject = false;
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;

            // Ignore invisible drop-point marker cubes (e.g. 'Drop Point workbench') that have a disabled MeshRenderer
            MeshRenderer mr = hit.collider.GetComponent<MeshRenderer>();
            if (mr != null && !mr.enabled && hit.collider.GetComponentInParent<ItemHoverHandler>() == null)
                continue;

            ItemHoverHandler hitHover = hit.collider.GetComponentInParent<ItemHoverHandler>();
            if (hitHover != null)
            {
                hittingThisObject = (hitHover == this);
                break;
            }
        }
        if (hittingThisObject && !IsHovered)
        {
            SetOutlineState(true);
        }
        else if (!hittingThisObject && IsHovered)
        {
            SetOutlineState(false);
        }
    }

    private void OnDisable() { SetOutlineState(false); }

    public void ForceClearHover()
    {
        if (IsHovered) 
            SetOutlineState(false);
    }

    private void SetOutlineState(bool state)
    {
        IsHovered = state;
        if (dirtyObject != null && dirtyObject.IsReady)
        {
            dirtyObject.SetOutline(state);
            return;
        }
        // Preserve the old tint for items without the procedural shader.
        // Example: GetComponent<Outline>().enabled = state;
        if (itemRenderer != null)
        {
            if (state)
            {
                originalColor = itemRenderer.material.color;
                itemRenderer.material.color = hoverTint;
            }
            else
            {
                itemRenderer.material.color = originalColor;
            }
        }
    }
}
