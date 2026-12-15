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
        if (localSize != Vector3.zero) return;

        Bounds localBounds = new Bounds();
        bool foundBounds = false;

        Quaternion originalRot = transform.rotation;
        transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        if (toolColliders != null && toolColliders.Length > 0)
        {
            foreach (Collider col in toolColliders)
            {
                if (col == null || col.isTrigger) continue;
                if (!foundBounds)
                {
                    localBounds = col.bounds;
                    foundBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(col.bounds);
                }
            }
        }

        if (!foundBounds)
        {
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer rend in rends)
            {
                if (rend == null) continue;
                if (!foundBounds)
                {
                    localBounds = rend.bounds;
                    foundBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(rend.bounds);
                }
            }
        }

        transform.rotation = originalRot;
        Physics.SyncTransforms();

        if (foundBounds)
        {
            localCenterOffset = transform.InverseTransformPoint(localBounds.center);

            Vector3 worldSize = localBounds.size;
            Vector3 lossy = transform.lossyScale;
            localSize = new Vector3(
                Mathf.Abs(lossy.x) > 1e-5f ? worldSize.x / Mathf.Abs(lossy.x) : worldSize.x,
                Mathf.Abs(lossy.y) > 1e-5f ? worldSize.y / Mathf.Abs(lossy.y) : worldSize.y,
                Mathf.Abs(lossy.z) > 1e-5f ? worldSize.z / Mathf.Abs(lossy.z) : worldSize.z
            );
        }
        else
        {
            localSize = new Vector3(0.08f, 0.05f, 0.25f);
        }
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
            transform.localScale = originalLocalScale;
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

