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
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.GetComponentInParent<ItemHoverHandler>() == this)
            {
                hittingThisObject = true;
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
