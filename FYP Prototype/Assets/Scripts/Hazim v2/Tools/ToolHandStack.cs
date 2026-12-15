using System;
using System.Collections.Generic;
using UnityEngine;


public class ToolHandStack : MonoBehaviour
{
    public static ToolHandStack Instance { get; private set; }

    [Header("Capacity Settings")]
    [Tooltip("Maximum number of tools the player can hold simultaneously.")]
    public int maxCapacity = 5;

    [Header("First Person Visual Anchor")]
    [Tooltip("Transform child of the camera where the active tool floats. If left empty, it will auto-link to PlayerCarryController's holdPosition or create an anchor.")]
    public Transform handAnchor;
    public float carrySmoothSpeed = 14f;

    [Header("Mini Dock Settings (Bottom Right HUD Preview)")]
    [Tooltip("Optional: Drag a UI RectTransform (empty GameObject on your Canvas) here! The 3D mini tools will lock to this UI position on your screen.")]
    public RectTransform uiDockAnchor;
    [Tooltip("Anchor for background tools in 3D camera space. Used if uiDockAnchor is unassigned.")]
    public Transform miniDockAnchor;
    [Tooltip("Distance from the camera in meters when positioning mini tools via UI anchor.")]
    public float uiDockDistance = 0.5f;
    [Tooltip("Scale multiplier for background docked tools (e.g. 0.25 = 25% size).")]
    public float miniToolScale = 0.28f;
    [Tooltip("Horizontal spacing between docked miniature tools from left to right (in screen pixels if uiDockAnchor is used, or meters if 3D anchor is used).")]
    public float miniSpacingX = 55f;
    [Tooltip("Slight forward rotation tilt so mini tools are facing nicely towards the player camera.")]
    public Vector3 miniToolRotationOffset = new Vector3(20f, -15f, 5f);

    [Header("Currently Carried Tools (Read Only)")]
    [SerializeField] private List<SortableTool> carriedTools = new List<SortableTool>();

    public int EffectiveMaxCapacity => maxCapacity + (UpgradeManager.Instance != null ? UpgradeManager.Instance.GetHandStackBonus() : 0);
    public int Count => carriedTools.Count;
    public bool IsFull => carriedTools.Count >= EffectiveMaxCapacity;
    public bool IsEmpty => carriedTools.Count == 0;
    public int RemainingCapacity => Mathf.Max(0, EffectiveMaxCapacity - carriedTools.Count);
    public IReadOnlyList<SortableTool> CarriedTools => carriedTools;

    public static event Action<int, int> OnHandCountChanged; 

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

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

        if (uiDockAnchor == null && miniDockAnchor == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                GameObject dockGO = new GameObject("ToolMiniDockAnchor");
                dockGO.transform.SetParent(cam.transform);
                dockGO.transform.localPosition = new Vector3(0.24f, -0.28f, 0.55f);
                dockGO.transform.localRotation = Quaternion.identity;
                miniDockAnchor = dockGO.transform;
            }
        }
    }

    private void Update()
    {
        UpdateHandToolPositions();
    }


    private void UpdateHandToolPositions()
    {
        if (handAnchor == null || carriedTools.Count == 0) return;

        int latestIdx = carriedTools.Count - 1;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        for (int i = 0; i < carriedTools.Count; i++)
        {
            SortableTool tool = carriedTools[i];
            if (tool == null) continue;

            if (i == latestIdx)
            {
                tool.transform.position = Vector3.Lerp(tool.transform.position, handAnchor.position, dt * carrySmoothSpeed);
                tool.transform.rotation = Quaternion.Slerp(tool.transform.rotation, handAnchor.rotation, dt * carrySmoothSpeed);
                tool.transform.localScale = tool.OriginalLocalScale; 
            }
            else
            {
                Vector3 targetWorldPos;
                Quaternion targetWorldRot;

                if (uiDockAnchor != null)
                {
                    Camera cam = Camera.main;
                    Canvas parentCanvas = uiDockAnchor.GetComponentInParent<Canvas>();
                    Camera eventCam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? parentCanvas.worldCamera : null;

                    Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(eventCam, uiDockAnchor.position);
                    screenPos.x += i * miniSpacingX;

                    if (cam != null)
                    {
                        targetWorldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, uiDockDistance));
                        targetWorldRot = cam.transform.rotation * Quaternion.Euler(miniToolRotationOffset);
                    }
                    else
                    {
                        targetWorldPos = uiDockAnchor.position;
                        targetWorldRot = Quaternion.Euler(miniToolRotationOffset);
                    }
                }
                else
                {
                    Transform dock = miniDockAnchor != null ? miniDockAnchor : handAnchor;
                    Vector3 localDockOffset = new Vector3(i * (miniSpacingX > 1f ? miniSpacingX * 0.001f : miniSpacingX), 0f, 0f);
                    targetWorldPos = dock.TransformPoint(localDockOffset);
                    targetWorldRot = dock.rotation * Quaternion.Euler(miniToolRotationOffset);
                }

                Vector3 targetMiniScale = tool.OriginalLocalScale * miniToolScale;

                tool.transform.position = Vector3.Lerp(tool.transform.position, targetWorldPos, dt * carrySmoothSpeed);
                tool.transform.rotation = Quaternion.Slerp(tool.transform.rotation, targetWorldRot, dt * carrySmoothSpeed);
                tool.transform.localScale = Vector3.Lerp(tool.transform.localScale, targetMiniScale, dt * carrySmoothSpeed);
            }
        }
    }


    public bool TryAddTool(SortableTool tool)
    {
        if (tool == null || IsFull) return false;

        ElectricBoxInteractor ebInteractor = FindFirstObjectByType<ElectricBoxInteractor>();
        if (ebInteractor != null && ebInteractor.HeldPart != null)
        {
            Debug.LogWarning("[Tool Hand] Cannot pick up screwdriver while holding an electric box part!");
            return false;
        }

        ScrewdriverTool screwdriver = tool.GetComponent<ScrewdriverTool>();
        if (screwdriver != null) screwdriver.RecordPickup(tool.CurrentZone);
        tool.OnPickedUpIntoHand();
        tool.transform.SetParent(null); 
        tool.RestoreOriginalScale();
        carriedTools.Add(tool);

        OnHandCountChanged?.Invoke(carriedTools.Count, EffectiveMaxCapacity);
        return true;
    }


    public SortableTool PeekNextTool()
    {
        if (carriedTools.Count == 0) return null;
        return carriedTools[carriedTools.Count - 1];
    }

    public SortableTool PopNextTool()
    {
        if (carriedTools.Count == 0) return null;

        int lastIdx = carriedTools.Count - 1;
        SortableTool tool = carriedTools[lastIdx];
        carriedTools.RemoveAt(lastIdx);

        if (tool != null)
        {
            tool.RestoreOriginalScale();
        }

        OnHandCountChanged?.Invoke(carriedTools.Count, EffectiveMaxCapacity);
        return tool;
    }

>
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
        OnHandCountChanged?.Invoke(0, EffectiveMaxCapacity);
    }
}
