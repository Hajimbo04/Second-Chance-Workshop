using System;
using System.Collections.Generic;
using UnityEngine;
#if FMOD_UNITY
using FMODUnity;
#endif

/// <summary>
/// Defines a tidy volume area (Pegboard row, Drawer, Tool Tray) using a BoxCollider.
/// Automatically packs tools in aligned rows, columns, or vertical stacks within its boundaries,
/// and dynamically slides remaining tools to fill gaps when any tool is removed.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ToolPlacementZone : MonoBehaviour
{
    public enum PackingAxis
    {
        X_Then_Z, // Lined up horizontally along X, wraps along Z
        Z_Then_X, // Lined up along Z, wraps along X
        X_Stack_Y, // Lined up horizontally, stacks upwards on Y
        Z_Stack_Y  // Lined up along Z, stacks upwards on Y
    }

    [Header("Zone Identity")]
    public string zoneName = "Pegboard Row 1";
    [Tooltip("Optional zone tag/category for organizational grouping.")]
    public string zoneCategory = "Pegboard";

    [Header("Type Restriction")]
    [Tooltip("If set to anything other than None, only screwdrivers of this type can be placed here.")]
    public ScrewdriverType allowedScrewdriverType = ScrewdriverType.None;

    [Header("Auto-Packing Rules")]
    public PackingAxis packingMode = PackingAxis.X_Then_Z;
    [Tooltip("Padding in meters between neighboring tools.")]
    public float toolSpacing = 0.02f;
    [Tooltip("Margin from the inner edges of the BoxCollider.")]
    public float boundaryMargin = 0.015f;
    [Tooltip("Fixed rotation applied to tools placed in this zone.")]
    public Vector3 defaultToolRotation = Vector3.zero;

    [Header("Audio Feedback Hooks")]
    public AudioSource audioSource;
    public AudioClip snapSoundClip;
    [Tooltip("Optional FMOD event path for tactile snap, e.g. 'event:/SFX/ToolSnap'")]
    public string fmodSnapEvent = "";

    [Header("Currently Placed Tools (Read Only)")]
    [SerializeField] private List<SortableTool> placedTools = new List<SortableTool>();

    public IReadOnlyList<SortableTool> PlacedTools => placedTools;
    public int PlacedCount => placedTools.Count;

    private BoxCollider boxCollider;

    public static event Action<ToolPlacementZone, SortableTool> OnToolPlacedInZone;
    public static event Action<ToolPlacementZone, SortableTool> OnToolRemovedFromZone;
    public static event Action<ToolPlacementZone, SortableTool, string> OnToolRejectedFromZone;

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    /// <summary>
    /// Checks whether the candidate tool is allowed in this zone based on type restrictions.
    /// </summary>
    public bool CanAcceptTool(SortableTool tool, out string rejectReason)
    {
        rejectReason = string.Empty;
        if (tool == null) return false;

        if (allowedScrewdriverType == ScrewdriverType.None) return true;

        ScrewdriverTool driver = tool.GetComponent<ScrewdriverTool>();
        if (driver == null || driver.type != allowedScrewdriverType)
        {
            rejectReason = $"Only {allowedScrewdriverType.ToDisplayName()} tools allowed!";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Calculates the next auto-sorted coordinate for the incoming candidate tool.
    /// Checks whether the tool fits within the BoxCollider bounds.
    /// </summary>
    public bool TryCalculateNextSlot(SortableTool candidateTool, out Vector3 worldPos, out Quaternion worldRot)
    {
        worldPos = Vector3.zero;
        worldRot = transform.rotation * Quaternion.Euler(defaultToolRotation + (candidateTool != null ? candidateTool.placementRotationOffset : Vector3.zero));

        if (boxCollider == null || candidateTool == null) return false;
        if (!CanAcceptTool(candidateTool, out _)) return false;

        Vector3 toolFootprint = GetZoneLocalFootprint(candidateTool, out Vector3 pivotOffsetZoneLocal);
        Vector3 colliderSize = boxCollider.size;
        Vector3 colliderCenter = boxCollider.center;

        // Effective usable area
        Vector3 minBound = colliderCenter - (colliderSize * 0.5f) + new Vector3(boundaryMargin, boundaryMargin, boundaryMargin);
        Vector3 maxBound = colliderCenter + (colliderSize * 0.5f) - new Vector3(boundaryMargin, boundaryMargin, boundaryMargin);

        Vector3 nextLocalPos = minBound;

        // Calculate position based on packing mode
        switch (packingMode)
        {
            case PackingAxis.X_Then_Z:
            {
                float currentX = minBound.x;
                float currentZ = minBound.z;
                float maxRowHeightY = minBound.y;

                for (int i = 0; i < placedTools.Count; i++)
                {
                    SortableTool existing = placedTools[i];
                    Vector3 size = existing != null ? GetZoneLocalFootprint(existing, out _) : toolFootprint;

                    if (currentX + size.x > maxBound.x)
                    {
                        currentX = minBound.x;
                        currentZ += size.z + toolSpacing;
                    }
                    currentX += size.x + toolSpacing;
                }

                // Check candidate placement
                if (currentX + toolFootprint.x > maxBound.x)
                {
                    currentX = minBound.x;
                    currentZ += toolFootprint.z + toolSpacing;
                }

                if (currentZ + toolFootprint.z > maxBound.z)
                {
                    return false; // Exceeds box bounds!
                }

                nextLocalPos = new Vector3(currentX + (toolFootprint.x * 0.5f), minBound.y + (toolFootprint.y * 0.5f), currentZ + (toolFootprint.z * 0.5f));
                break;
            }

            case PackingAxis.Z_Then_X:
            {
                float currentX = minBound.x;
                float currentZ = minBound.z;

                for (int i = 0; i < placedTools.Count; i++)
                {
                    SortableTool existing = placedTools[i];
                    Vector3 size = existing != null ? GetZoneLocalFootprint(existing, out _) : toolFootprint;

                    if (currentZ + size.z > maxBound.z)
                    {
                        currentZ = minBound.z;
                        currentX += size.x + toolSpacing;
                    }
                    currentZ += size.z + toolSpacing;
                }

                if (currentZ + toolFootprint.z > maxBound.z)
                {
                    currentZ = minBound.z;
                    currentX += toolFootprint.x + toolSpacing;
                }

                if (currentX + toolFootprint.x > maxBound.x)
                {
                    return false; // Exceeds box bounds!
                }

                nextLocalPos = new Vector3(currentX + (toolFootprint.x * 0.5f), minBound.y + (toolFootprint.y * 0.5f), currentZ + (toolFootprint.z * 0.5f));
                break;
            }

            case PackingAxis.X_Stack_Y:
            {
                // Line up on X; if full on X, stack on Y
                float currentX = minBound.x;
                float currentY = minBound.y;

                for (int i = 0; i < placedTools.Count; i++)
                {
                    SortableTool existing = placedTools[i];
                    Vector3 size = existing != null ? GetZoneLocalFootprint(existing, out _) : toolFootprint;

                    if (currentX + size.x > maxBound.x)
                    {
                        currentX = minBound.x;
                        currentY += size.y + toolSpacing;
                    }
                    currentX += size.x + toolSpacing;
                }

                if (currentX + toolFootprint.x > maxBound.x)
                {
                    currentX = minBound.x;
                    currentY += toolFootprint.y + toolSpacing;
                }

                if (currentY + toolFootprint.y > maxBound.y)
                {
                    return false; // Exceeds height bounds!
                }

                nextLocalPos = new Vector3(currentX + (toolFootprint.x * 0.5f), currentY + (toolFootprint.y * 0.5f), minBound.z + (toolFootprint.z * 0.5f));
                break;
            }

            case PackingAxis.Z_Stack_Y:
            {
                float currentZ = minBound.z;
                float currentY = minBound.y;

                for (int i = 0; i < placedTools.Count; i++)
                {
                    SortableTool existing = placedTools[i];
                    Vector3 size = existing != null ? GetZoneLocalFootprint(existing, out _) : toolFootprint;

                    if (currentZ + size.z > maxBound.z)
                    {
                        currentZ = minBound.z;
                        currentY += size.y + toolSpacing;
                    }
                    currentZ += size.z + toolSpacing;
                }

                if (currentZ + toolFootprint.z > maxBound.z)
                {
                    currentZ = minBound.z;
                    currentY += toolFootprint.y + toolSpacing;
                }

                if (currentY + toolFootprint.y > maxBound.y)
                {
                    return false; // Exceeds height bounds!
                }

                nextLocalPos = new Vector3(minBound.x + (toolFootprint.x * 0.5f), currentY + (toolFootprint.y * 0.5f), currentZ + (toolFootprint.z * 0.5f));
                break;
            }
        }

        // Slot is the footprint center; shift so the tool's mesh center (not its pivot) lands there
        worldPos = transform.TransformPoint(nextLocalPos - pivotOffsetZoneLocal);
        return true;
    }

    /// <summary>
    /// Returns the tool's footprint (as rotated for this zone) in the zone's local units,
    /// plus the offset from the tool's pivot to its geometric center in zone-local units.
    /// </summary>
    private Vector3 GetZoneLocalFootprint(SortableTool tool, out Vector3 pivotOffsetZoneLocal)
    {
        Quaternion toolWorldRot = transform.rotation * Quaternion.Euler(defaultToolRotation + tool.placementRotationOffset);
        Quaternion relRot = Quaternion.Inverse(transform.rotation) * toolWorldRot;

        Vector3 toolScale = tool.transform.lossyScale;
        Vector3 worldSize = Vector3.Scale(tool.localSize, toolScale);
        Vector3 zoneScale = transform.lossyScale;

        // Rotate the box size into zone space (abs of rotation matrix * size)
        Vector3 r0 = relRot * Vector3.right;
        Vector3 r1 = relRot * Vector3.up;
        Vector3 r2 = relRot * Vector3.forward;
        Vector3 rotated = new Vector3(
            Mathf.Abs(r0.x) * worldSize.x + Mathf.Abs(r1.x) * worldSize.y + Mathf.Abs(r2.x) * worldSize.z,
            Mathf.Abs(r0.y) * worldSize.x + Mathf.Abs(r1.y) * worldSize.y + Mathf.Abs(r2.y) * worldSize.z,
            Mathf.Abs(r0.z) * worldSize.x + Mathf.Abs(r1.z) * worldSize.y + Mathf.Abs(r2.z) * worldSize.z);

        pivotOffsetZoneLocal = DivideSafe(relRot * Vector3.Scale(tool.localCenterOffset, toolScale), zoneScale);
        return DivideSafe(rotated, zoneScale);
    }

    private static Vector3 DivideSafe(Vector3 v, Vector3 s)
    {
        return new Vector3(
            Mathf.Abs(s.x) > 1e-5f ? v.x / s.x : v.x,
            Mathf.Abs(s.y) > 1e-5f ? v.y / s.y : v.y,
            Mathf.Abs(s.z) > 1e-5f ? v.z / s.z : v.z);
    }

    /// <summary>
    /// Confirms placement of a tool into this zone, plays tactile audio, and registers it.
    /// </summary>
    public bool PlaceTool(SortableTool tool)
    {
        if (tool == null) return false;

        if (!CanAcceptTool(tool, out string rejectReason))
        {
            Debug.Log($"[Tool Placement] {rejectReason}", this);
            OnToolRejectedFromZone?.Invoke(this, tool, rejectReason);
            return false;
        }

        if (TryCalculateNextSlot(tool, out Vector3 targetPos, out Quaternion targetRot))
        {
            placedTools.Add(tool);
            tool.OnPlacedIntoZone(this, targetPos, targetRot);

            PlaySnapAudio();
            OnToolPlacedInZone?.Invoke(this, tool);
            return true;
        }

        OnToolRejectedFromZone?.Invoke(this, tool, $"{zoneName} Full!");
        return false;
    }

    /// <summary>
    /// Called by SortableTool when picked up. Automatically recalculates layout
    /// and smoothly shifts remaining tools to fill the gap!
    /// </summary>
    public void NotifyToolRemoved(SortableTool tool)
    {
        if (placedTools.Remove(tool))
        {
            OnToolRemovedFromZone?.Invoke(this, tool);
            RecalculateAndShiftLayout();
        }
    }

    /// <summary>
    /// Smoothly glides all remaining tools into their compacted auto-sorted positions.
    /// </summary>
    public void RecalculateAndShiftLayout()
    {
        if (boxCollider == null || placedTools.Count == 0) return;

        List<SortableTool> toolsSnapshot = new List<SortableTool>(placedTools);
        placedTools.Clear();

        for (int i = 0; i < toolsSnapshot.Count; i++)
        {
            SortableTool tool = toolsSnapshot[i];
            if (tool == null) continue;

            if (TryCalculateNextSlot(tool, out Vector3 targetPos, out Quaternion targetRot))
            {
                placedTools.Add(tool);
                tool.GlideTo(targetPos, targetRot, 0.22f);
            }
        }
    }

    private void PlaySnapAudio()
    {
        if (audioSource != null && snapSoundClip != null)
        {
            audioSource.PlayOneShot(snapSoundClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodSnapEvent))
        {
            RuntimeManager.PlayOneShot(fmodSnapEvent);
        }
#endif
    }
}

