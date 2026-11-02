using System.Collections;
using UnityEngine;

/// <summary>
/// Attached to any tidy-able workshop tool (screwdrivers, wrenches, pliers, brushes, hammers, multimeters, etc.).
/// Manages physical dimensions, carry states, and smooth gap-filling animation when organized in zones.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SortableTool : MonoBehaviour
{
    [Header("Tool Identity")]
    public string toolName = "Workshop Tool";
    [Tooltip("Visual category used for categorization or metrics.")]
    public string toolCategory = "General";

    [Header("Physical Footprint")]
    [Tooltip("Size in meters of this tool along its local axes (auto-calculated from bounds if zero).")]
    public Vector3 localSize = Vector3.zero;
    [Tooltip("Custom rotation offset applied when placed flat inside a placement zone.")]
    public Vector3 placementRotationOffset = Vector3.zero;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool isCarried = false;
    [SerializeField] private bool isPlacedInZone = false;
    [SerializeField] private ToolPlacementZone currentZone = null;

    public bool IsCarried => isCarried;
    public bool IsPlacedInZone => isPlacedInZone;
    public ToolPlacementZone CurrentZone => currentZone;

    private Rigidbody rb;
    private static readonly System.Collections.Generic.List<SortableTool> allTools = new System.Collections.Generic.List<SortableTool>();

    /// <summary>Offset (tool-local units) from the pivot to the geometric center of the tool's bounds.</summary>
    [HideInInspector] public Vector3 localCenterOffset = Vector3.zero;
    private Collider[] toolColliders;
    private InteractableOutline outline;
    private Coroutine currentGlideCoroutine;

    private Vector3 originalLocalScale = Vector3.one;
    private bool hasRecordedScale = false;

    private void Awake()
    {
        if (!hasRecordedScale)
        {
            originalLocalScale = transform.localScale;
            hasRecordedScale = true;
        }

        rb = GetComponent<Rigidbody>();
        toolColliders = GetComponentsInChildren<Collider>(true);
        outline = GetComponent<InteractableOutline>();

        CalculateLocalBounds();
        RegisterAndIgnoreOtherTools();
    }

    private void OnDestroy()
    {
        allTools.Remove(this);
    }

    /// <summary>
    /// Makes this tool's colliders never collide with any other SortableTool's colliders
    /// (they still collide with the world and can still be hit by raycasts).
    /// </summary>
    private void RegisterAndIgnoreOtherTools()
    {
        foreach (SortableTool other in allTools)
        {
            if (other == null || other == this) continue;
            foreach (Collider a in toolColliders)
            {
                if (a == null) continue;
                foreach (Collider b in other.toolColliders)
                {
                    if (b != null) Physics.IgnoreCollision(a, b, true);
                }
            }
        }
        allTools.Add(this);
    }

    /// <summary>
    /// Computes the local bounding box of the tool from its colliders or renderers.
    /// </summary>
    public void CalculateLocalBounds()
    {
        if (localSize != Vector3.zero) return;

        Bounds b = new Bounds();
        bool foundBounds = false;

        if (toolColliders != null && toolColliders.Length > 0)
        {
            foreach (Collider col in toolColliders)
            {
                if (col.isTrigger) continue;
                if (!foundBounds)
                {
                    b = col.bounds;
                    foundBounds = true;
                }
                else
                {
                    b.Encapsulate(col.bounds);
                }
            }
        }

        if (!foundBounds)
        {
            Renderer rend = GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                b = rend.bounds;
                foundBounds = true;
            }
        }

        if (foundBounds)
        {
            localCenterOffset = transform.InverseTransformPoint(b.center);

            // Transform world bounds extents into local object scale
            Vector3 worldSize = b.size;
            Vector3 lossy = transform.lossyScale;
            localSize = new Vector3(
                lossy.x > 0f ? worldSize.x / lossy.x : worldSize.x,
                lossy.y > 0f ? worldSize.y / lossy.y : worldSize.y,
                lossy.z > 0f ? worldSize.z / lossy.z : worldSize.z
            );
        }
        else
        {
            localSize = new Vector3(0.08f, 0.05f, 0.25f); // Reasonable default tool size
        }
    }

    /// <summary>
    /// Called when the player scoops this tool into their multi-tool hand stack.
    /// </summary>
    public void OnPickedUpIntoHand()
    {
        StopCurrentGlide();

        if (currentZone != null)
        {
            currentZone.NotifyToolRemoved(this);
            currentZone = null;
        }

        isCarried = true;
        isPlacedInZone = false;

        SetPhysicsEnabled(false);
        SetOutline(false);
        RestoreOriginalScale();
        SetVisible(true);
    }

    /// <summary>
    /// Called when placed neatly into a ToolPlacementZone.
    /// </summary>
    public void OnPlacedIntoZone(ToolPlacementZone zone, Vector3 targetWorldPos, Quaternion targetWorldRot, float slideDuration = 0.25f)
    {
        StopCurrentGlide();

        currentZone = zone;
        isCarried = false;
        isPlacedInZone = true;

        SetPhysicsEnabled(false);
        SetOutline(false);
        RestoreOriginalScale();
        SetVisible(true);
        EnableCollidersForRaycast();
        transform.SetParent(zone.transform);
        GlideTo(targetWorldPos, targetWorldRot, slideDuration);
    }

    /// <summary>
    /// Called when tossed or dropped with loose physics onto the floor or workbench.
    /// </summary>
    public void OnDroppedLoose(Vector3 dropPosition, Vector3 velocity = default)
    {
        StopCurrentGlide();

        if (currentZone != null)
        {
            currentZone.NotifyToolRemoved(this);
            currentZone = null;
        }

        isCarried = false;
        isPlacedInZone = false;

        SetVisible(true);
        RestoreOriginalScale();
        transform.SetParent(null);
        transform.position = dropPosition;

        SetPhysicsEnabled(true);
        if (rb != null)
        {
            rb.linearVelocity = velocity;
        }
    }

    /// <summary>
    /// Smoothly glides the tool to target coordinates (for auto-sorting & gap-shifting).
    /// </summary>
    public void GlideTo(Vector3 targetWorldPos, Quaternion targetWorldRot, float duration = 0.25f)
    {
        StopCurrentGlide();
        currentGlideCoroutine = StartCoroutine(GlideRoutine(targetWorldPos, targetWorldRot, duration));
    }

    private IEnumerator GlideRoutine(Vector3 endPos, Quaternion endRot, float duration)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(startPos, endPos, smoothT);
            transform.rotation = Quaternion.Slerp(startRot, endRot, smoothT);
            yield return null;
        }

        transform.position = endPos;
        transform.rotation = endRot;
        currentGlideCoroutine = null;
    }

    private void StopCurrentGlide()
    {
        if (currentGlideCoroutine != null)
        {
            StopCoroutine(currentGlideCoroutine);
            currentGlideCoroutine = null;
        }
    }

    public void SetPhysicsEnabled(bool enabled)
    {
        if (rb != null)
        {
            rb.isKinematic = !enabled;
            rb.useGravity = enabled;
            if (!enabled)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        if (toolColliders != null)
        {
            foreach (Collider c in toolColliders)
            {
                // When carried or organized in hand, disable colliders so they don't push the player!
                // When dropped or free, re-enable them so they collide with the world.
                if (c != null)
                {
                    c.enabled = enabled;
                }
            }
        }
    }

    /// <summary>
    /// Re-enables colliders when placed in a zone so raycasting can detect the tool to pick it up again.
    /// </summary>
    public void EnableCollidersForRaycast()
    {
        if (toolColliders != null)
        {
            foreach (Collider c in toolColliders)
            {
                if (c != null) c.enabled = true;
            }
        }
    }

    public void SetOutline(bool active)
    {
        if (outline != null)
        {
            if (active) outline.ShowOutline();
            else outline.HideOutline();
        }
    }

    /// <summary>
    /// Restores the tool's original recorded local scale.
    /// </summary>
    public void RestoreOriginalScale()
    {
        if (hasRecordedScale)
        {
            transform.localScale = originalLocalScale;
        }
    }

    /// <summary>
    /// Gets the tool's recorded full scale.
    /// </summary>
    public Vector3 OriginalLocalScale => hasRecordedScale ? originalLocalScale : transform.localScale;

    /// <summary>
    /// Shows or hides all renderers of this tool (useful for hiding older tools in hand stack).
    /// </summary>
    public void SetVisible(bool visible)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}

