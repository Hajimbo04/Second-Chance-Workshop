using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages the player's multi-tool buffer (carrying up to 5 tools at once).
/// Neatly fans/stacks the carried tools in first-person view.
/// </summary>
public class ToolHandStack : MonoBehaviour
{
    public static ToolHandStack Instance { get; private set; }

    [Header("Capacity Settings")]
    [Tooltip("Maximum number of tools the player can hold simultaneously.")]
    public int maxCapacity = 5;

    [Header("First Person Visual Anchor")]
    [Tooltip("Transform child of the camera where carried tools float. If left empty, it will auto-link to PlayerCarryController's holdPosition or create an anchor.")]
    public Transform handAnchor;
    public float carrySmoothSpeed = 14f;
    [Tooltip("If true, only the most recently picked up tool is shown in hand; older tools are temporarily hidden from view.")]
    public bool showOnlyLatestTool = true;
    [Tooltip("Offset per item when fanning tools in hand (only used when showOnlyLatestTool is false).")]
    public Vector3 stackOffsetPerItem = new Vector3(0.04f, 0.03f, 0.05f);
    public Vector3 stackRotationOffset = new Vector3(-10f, 15f, 0f);

    [Header("Currently Carried Tools (Read Only)")]
    [SerializeField] private List<SortableTool> carriedTools = new List<SortableTool>();

    public int Count => carriedTools.Count;
    public bool IsFull => carriedTools.Count >= maxCapacity;
    public bool IsEmpty => carriedTools.Count == 0;
    public int RemainingCapacity => Mathf.Max(0, maxCapacity - carriedTools.Count);
    public IReadOnlyList<SortableTool> CarriedTools => carriedTools;

    public static event Action<int, int> OnHandCountChanged; // (currentCount, maxCapacity)

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // Auto-find PlayerCarryController's holdPosition if handAnchor is not assigned
        if (handAnchor == null)
        {
            PlayerCarryController carryController = FindFirstObjectByType<PlayerCarryController>();
            if (carryController != null && carryController.holdPosition != null)
            {
                handAnchor = carryController.holdPosition;
            }
            else
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    GameObject anchorGO = new GameObject("ToolHandAnchor");
                    anchorGO.transform.SetParent(cam.transform);
                    anchorGO.transform.localPosition = new Vector3(0.32f, -0.3f, 0.55f);
                    anchorGO.transform.localRotation = Quaternion.Euler(15f, -10f, 5f);
                    handAnchor = anchorGO.transform;
                }
            }
        }
    }

    private void Update()
    {
        UpdateHandToolPositions();
    }

    /// <summary>
    /// Smoothly updates the visual position of all tools held in the hand stack.
    /// </summary>
    private void UpdateHandToolPositions()
    {
        if (handAnchor == null || carriedTools.Count == 0) return;

        int latestIdx = carriedTools.Count - 1;

        for (int i = 0; i < carriedTools.Count; i++)
        {
            SortableTool tool = carriedTools[i];
            if (tool == null) continue;

            if (showOnlyLatestTool)
            {
                // Only latest tool in stack is rendered and moved
                if (i == latestIdx)
                {
                    tool.transform.position = Vector3.Lerp(tool.transform.position, handAnchor.position, Time.deltaTime * carrySmoothSpeed);
                    tool.transform.rotation = Quaternion.Slerp(tool.transform.rotation, handAnchor.rotation, Time.deltaTime * carrySmoothSpeed);
                }
            }
            else
            {
                // Offset each tool slightly so they stack neatly like cards/tools in hand
                Vector3 targetLocalPos = stackOffsetPerItem * i;
                Quaternion targetLocalRot = Quaternion.Euler(stackRotationOffset * i);

                Vector3 targetWorldPos = handAnchor.TransformPoint(targetLocalPos);
                Quaternion targetWorldRot = handAnchor.rotation * targetLocalRot;

                tool.transform.position = Vector3.Lerp(tool.transform.position, targetWorldPos, Time.deltaTime * carrySmoothSpeed);
                tool.transform.rotation = Quaternion.Slerp(tool.transform.rotation, targetWorldRot, Time.deltaTime * carrySmoothSpeed);
            }
        }
    }

    /// <summary>
    /// Updates renderer visibility so only the active top tool is visible in first-person view.
    /// </summary>
    private void RefreshHandVisibility()
    {
        if (!showOnlyLatestTool)
        {
            for (int i = 0; i < carriedTools.Count; i++)
            {
                if (carriedTools[i] != null) carriedTools[i].SetVisible(true);
            }
            return;
        }

        int latestIdx = carriedTools.Count - 1;
        for (int i = 0; i < carriedTools.Count; i++)
        {
            if (carriedTools[i] != null)
            {
                carriedTools[i].SetVisible(i == latestIdx);
            }
        }
    }

    /// <summary>
    /// Adds a tool to the hand buffer if there is room.
    /// </summary>
    public bool TryAddTool(SortableTool tool)
    {
        if (tool == null || IsFull) return false;

        tool.OnPickedUpIntoHand();
        tool.transform.SetParent(handAnchor != null ? handAnchor : transform);
        carriedTools.Add(tool);

        RefreshHandVisibility();
        OnHandCountChanged?.Invoke(carriedTools.Count, maxCapacity);
        return true;
    }

    /// <summary>
    /// Peeks at the next tool to be placed (top of stack).
    /// </summary>
    public SortableTool PeekNextTool()
    {
        if (carriedTools.Count == 0) return null;
        return carriedTools[carriedTools.Count - 1];
    }

    /// <summary>
    /// Pops the next tool out of the hand stack to be placed into a zone.
    /// </summary>
    public SortableTool PopNextTool()
    {
        if (carriedTools.Count == 0) return null;

        int lastIdx = carriedTools.Count - 1;
        SortableTool tool = carriedTools[lastIdx];
        carriedTools.RemoveAt(lastIdx);

        // Ensure popped tool is visible as it leaves hand
        if (tool != null) tool.SetVisible(true);

        RefreshHandVisibility();
        OnHandCountChanged?.Invoke(carriedTools.Count, maxCapacity);
        return tool;
    }

    /// <summary>
    /// Drops all held tools with physics onto the floor or workbench.
    /// </summary>
    public void DropAllTools(Vector3 dropOrigin, Vector3 forwardDir)
    {
        if (carriedTools.Count == 0) return;

        for (int i = 0; i < carriedTools.Count; i++)
        {
            SortableTool tool = carriedTools[i];
            if (tool != null)
            {
                Vector3 spread = UnityEngine.Random.insideUnitSphere * 0.15f;
                Vector3 dropPos = dropOrigin + spread;
                Vector3 tossVel = (forwardDir * 1.5f) + (Vector3.up * 0.8f) + (spread * 0.5f);
                tool.OnDroppedLoose(dropPos, tossVel);
            }
        }

        carriedTools.Clear();
        OnHandCountChanged?.Invoke(0, maxCapacity);
    }
}
