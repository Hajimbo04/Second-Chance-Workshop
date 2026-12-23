using System;
using System.Collections;
using UnityEngine;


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
    [Tooltip("If true and placementRotationOffset is (0,0,0), automatically derives the offset from its initial scene placement relative to the nearest zone or parent.")]
    public bool autoDetectPlacementRotation = true;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool isCarried = false;
    [SerializeField] private bool isPlacedInZone = false;
    [SerializeField] private ToolPlacementZone currentZone = null;

    public bool IsCarried => isCarried;
    public bool IsPlacedInZone => isPlacedInZone;
    public ToolPlacementZone CurrentZone => currentZone;

    public static event Action<SortableTool> OnToolPickedUp;
    public static event Action<SortableTool> OnToolDropped;

    private Rigidbody rb;
    private static readonly System.Collections.Generic.List<SortableTool> allTools = new System.Collections.Generic.List<SortableTool>();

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
        AutoDetectPlacementRotationIfNeeded();
        RegisterAndIgnoreOtherTools();
    }

    private void OnDestroy()
    {
        allTools.Remove(this);
    }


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


    public void CalculateLocalBounds()
    {
        Bounds modelBounds = new Bounds();
        bool found = false;

        // Measure the visible model in tool-local space, including handle and pivot offset.
        foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds bounds = filter.sharedMesh.bounds;
            Matrix4x4 matrix = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 signs = new Vector3((corner & 1) == 0 ? -1 : 1,
                    (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                Vector3 point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, signs));
                if (!found) { modelBounds = new Bounds(point, Vector3.zero); found = true; }
                else modelBounds.Encapsulate(point);
            }
        }

        if (!found && toolColliders != null)
        {
            foreach (Collider col in toolColliders)
            {
                if (col == null || col.isTrigger || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                Bounds bounds = col.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 signs = new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    Vector3 point = transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, signs));
                    if (!found) { modelBounds = new Bounds(point, Vector3.zero); found = true; }
                    else modelBounds.Encapsulate(point);
                }
            }
        }

        if (found)
        {
            localCenterOffset = modelBounds.center;
            localSize = Vector3.Max(localSize, modelBounds.size);
        }
        else if (localSize == Vector3.zero) localSize = new Vector3(0.08f, 0.05f, 0.25f);
    }

    public void AutoDetectPlacementRotationIfNeeded()
    {
        if (!autoDetectPlacementRotation) return;
        if (placementRotationOffset != Vector3.zero) return;

        ToolPlacementZone targetZone = GetComponentInParent<ToolPlacementZone>();
        if (targetZone == null)
        {
            ToolPlacementZone[] zones = FindObjectsByType<ToolPlacementZone>(FindObjectsSortMode.None);
            float nearestDist = 3f;
            foreach (ToolPlacementZone z in zones)
            {
                if (z == null) continue;
                float d = Vector3.Distance(transform.position, z.transform.position);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    targetZone = z;
                }
            }
        }

        if (targetZone != null)
        {
            Quaternion zoneBaseRot = targetZone.transform.rotation * Quaternion.Euler(targetZone.defaultToolRotation);
            Quaternion rel = Quaternion.Inverse(zoneBaseRot) * transform.rotation;
            placementRotationOffset = rel.eulerAngles;
        }
        else if (transform.parent != null)
        {
            placementRotationOffset = transform.localEulerAngles;
        }
    }


    [ContextMenu("Capture Current Rotation As Placement Offset")]
    public void CaptureCurrentRotationAsOffset()
    {
        placementRotationOffset = Vector3.zero;
        autoDetectPlacementRotation = true;
        AutoDetectPlacementRotationIfNeeded();
        #if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        #endif
    }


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

        OnToolPickedUp?.Invoke(this);
    }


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
        RestoreOriginalScale();
        GlideTo(targetWorldPos, targetWorldRot, slideDuration);
    }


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

        OnToolDropped?.Invoke(this);
    }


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
                // When carried or organized in hand, disable colliders so they don't push player
                // When dropped or free, re-enable them so they collide with the world.
                if (c != null)
                {
                    c.enabled = enabled;
                }
            }
        }
    }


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


    public void RestoreOriginalScale()
    {
        if (hasRecordedScale)
        {
            if (isPlacedInZone && currentZone != null && transform.parent == currentZone.transform)
            {
                Vector3 parentScale = transform.parent.lossyScale;
                transform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 1e-5f ? originalLocalScale.x / parentScale.x : originalLocalScale.x,
                    Mathf.Abs(parentScale.y) > 1e-5f ? originalLocalScale.y / parentScale.y : originalLocalScale.y,
                    Mathf.Abs(parentScale.z) > 1e-5f ? originalLocalScale.z / parentScale.z : originalLocalScale.z);
            }
            else transform.localScale = originalLocalScale;
        }
    }
    public Vector3 OriginalLocalScale => hasRecordedScale ? originalLocalScale : transform.localScale;


    public void SetVisible(bool visible)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}

