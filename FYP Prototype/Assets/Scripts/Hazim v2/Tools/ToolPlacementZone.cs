using System;
using System.Collections.Generic;
using UnityEngine;
#if FMOD_UNITY
using FMODUnity;
#endif


[RequireComponent(typeof(BoxCollider))]
public class ToolPlacementZone : MonoBehaviour
{
    public enum PackingAxis
    {
        X_Then_Z,
        Z_Then_X, 
        X_Stack_Y,
        Z_Stack_Y  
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


    public bool TryCalculateNextSlot(SortableTool candidateTool, out Vector3 worldPos, out Quaternion worldRot)
    {
        worldPos = Vector3.zero;
        worldRot = transform.rotation * Quaternion.Euler(defaultToolRotation + (candidateTool != null ? candidateTool.placementRotationOffset : Vector3.zero));

        if (boxCollider == null || candidateTool == null) return false;
        if (!CanAcceptTool(candidateTool, out _)) return false;

        Vector3 margin = Vector3.one * Mathf.Max(0f, boundaryMargin);
        Vector3 minBound = boxCollider.center - boxCollider.size * 0.5f + margin;
        Vector3 maxBound = boxCollider.center + boxCollider.size * 0.5f - margin;

        int primary = packingMode == PackingAxis.Z_Then_X || packingMode == PackingAxis.Z_Stack_Y ? 2 : 0;
        int secondary = packingMode == PackingAxis.X_Stack_Y || packingMode == PackingAxis.Z_Stack_Y ? 1 :
            (primary == 0 ? 2 : 0);
        float cursor = minBound[primary];
        float row = minBound[secondary];
        float rowExtent = 0f;
        float gap = Mathf.Max(0f, toolSpacing);

        // Replay the same layout for previews and real placement. Use the widest
        // extent in the previous row when wrapping, including differently sized tools.
        for (int i = 0; i <= placedTools.Count; i++)
        {
            bool candidate = i == placedTools.Count;
            SortableTool tool = candidate ? candidateTool : placedTools[i];
            if (tool == null) continue;
            Vector3 size = GetZoneLocalFootprint(tool, out Vector3 offset);
            if (size[primary] > maxBound[primary] - minBound[primary] ||
                size[secondary] > maxBound[secondary] - minBound[secondary]) return false;

            if (cursor + size[primary] > maxBound[primary] + 0.00001f)
            {
                cursor = minBound[primary];
                row += rowExtent + gap;
                rowExtent = 0f;
            }
            if (row + size[secondary] > maxBound[secondary] + 0.00001f) return false;

            if (candidate)
            {
                Vector3 center = minBound + size * 0.5f;
                center[primary] = cursor + size[primary] * 0.5f;
                center[secondary] = row + size[secondary] * 0.5f;
                worldPos = transform.TransformPoint(center - offset);
                return true;
            }
            cursor += size[primary] + gap;
            rowExtent = Mathf.Max(rowExtent, size[secondary]);
        }
        return false;
    }

    private Vector3 GetZoneLocalFootprint(SortableTool tool, out Vector3 pivotOffsetZoneLocal)
    {
        Quaternion toolWorldRot = transform.rotation * Quaternion.Euler(defaultToolRotation + tool.placementRotationOffset);
        Quaternion relRot = Quaternion.Inverse(transform.rotation) * toolWorldRot;

        Vector3 toolScale = DivideSafe(tool.OriginalLocalScale, transform.lossyScale);
        Vector3 worldSize = Vector3.Scale(tool.localSize, new Vector3(Mathf.Abs(toolScale.x), Mathf.Abs(toolScale.y), Mathf.Abs(toolScale.z)));

        Vector3 r0 = relRot * Vector3.right;
        Vector3 r1 = relRot * Vector3.up;
        Vector3 r2 = relRot * Vector3.forward;
        Vector3 rotated = new Vector3(
            Mathf.Abs(r0.x) * worldSize.x + Mathf.Abs(r1.x) * worldSize.y + Mathf.Abs(r2.x) * worldSize.z,
            Mathf.Abs(r0.y) * worldSize.x + Mathf.Abs(r1.y) * worldSize.y + Mathf.Abs(r2.y) * worldSize.z,
            Mathf.Abs(r0.z) * worldSize.x + Mathf.Abs(r1.z) * worldSize.y + Mathf.Abs(r2.z) * worldSize.z);

        pivotOffsetZoneLocal = relRot * Vector3.Scale(tool.localCenterOffset, toolScale);
        return rotated;
    }

    private static Vector3 DivideSafe(Vector3 v, Vector3 s)
    {
        return new Vector3(
            Mathf.Abs(s.x) > 1e-5f ? v.x / s.x : v.x,
            Mathf.Abs(s.y) > 1e-5f ? v.y / s.y : v.y,
            Mathf.Abs(s.z) > 1e-5f ? v.z / s.z : v.z);
    }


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


    public void NotifyToolRemoved(SortableTool tool)
    {
        if (placedTools.Remove(tool))
        {
            OnToolRemovedFromZone?.Invoke(this, tool);
            RecalculateAndShiftLayout();
        }
    }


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
            else placedTools.Add(tool);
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

