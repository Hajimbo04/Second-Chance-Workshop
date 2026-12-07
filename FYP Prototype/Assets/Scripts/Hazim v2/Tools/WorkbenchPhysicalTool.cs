using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public enum WorkbenchToolKind
{
    Screwdriver = 0,
    CleaningCloth = 1,
    SprayPaint = 2
}

/// <summary>
/// Attach to each physical 3D tool sitting on the workbench surface (4 screwdrivers,
/// 1 cleaning cloth, 1 spray paint can). Left-clicking picks it up so the 3D model
/// follows the mouse cursor in Workbench View; pressing Space puts it back on its dock.
/// </summary>
public class WorkbenchPhysicalTool : MonoBehaviour
{
    [Header("Tool Identity")]
    public WorkbenchToolKind toolKind = WorkbenchToolKind.Screwdriver;
    [Tooltip("Used when Tool Kind is Screwdriver (Type1 - Type4).")]
    public ScrewdriverType screwdriverType = ScrewdriverType.Type1;
    public string displayName = "";

    [Header("3D Cursor Follow & Alignment")]
    [Tooltip("Optional child Transform at the screwdriver tip / cloth contact / spray nozzle. Defaults to this transform if empty.")]
    public Transform tipPivot;
    [Tooltip("Local axis along the screwdriver shaft pointing FROM handle TOWARD tip (e.g. (0,-1,0) if tip points down, (0,0,1) if tip points forward).")]
    public Vector3 localTipAxis = Vector3.down;
    [Tooltip("When true (recommended for screwdrivers), automatically points Local Tip Axis toward the workbench/appliance while following the mouse cursor.")]
    public bool alignTipAxisWhileHovering = true;
    [Tooltip("Hover rotation offset relative to the workbench camera while following the mouse cursor.")]
    public Vector3 heldEulerOffset = new Vector3(20f, 0f, 0f);
    [Tooltip("Fallback distance in front of the workbench camera when hovering over empty space.")]
    public float defaultHoverDistance = 0.45f;
    [Tooltip("Small clearance from hit surfaces so the 3D model doesn't clip into the appliance.")]
    public float surfaceHoverOffset = 0.025f;
    public float followSmoothSpeed = 24f;
    public float returnDuration = 0.18f;

    [Header("Table Anti-Clipping")]
    [Tooltip("Prevents the bottom of this tool from sinking below its resting workbench surface height.")]
    public bool preventTableClipping = true;
    [Tooltip("When true, only applies anti-clipping to Spray Paint cans (leaves screwdrivers & cleaning cloth untouched).")]
    public bool antiClipSprayPaintOnly = true;
    [Tooltip("Extra upward clearance (meters) above the workbench table surface.")]
    public float tableFloorClearance = 0.01f;

    [Header("Screwing Animation QOL (Screwdrivers Only)")]
    [Tooltip("Multiplier for visible screwdriver spin speed when screwing/unscrewing a bolt.")]
    public float spinSpeedMultiplier = 1f;
    [Tooltip("Small clearance along the bolt's unscrew axis so the tip rests right on the screw head.")]
    public float boltTipClearance = 0.005f;
    [Tooltip("Optional subtle back-and-forth plunge amplitude while turning a screw (meters).")]
    public float plungeAmplitude = 0.003f;

    [Header("Optional Locked Visual (Spray Paint < Level 2)")]
    [Tooltip("Optional child lock icon/overlay shown while Spray Paint is locked below Workshop Level 2.")]
    public GameObject lockedIndicatorObject;

    [Header("Events (Audio / VFX Hooks)")]
    public UnityEvent onPickedUp;
    public UnityEvent onPutDown;
    public UnityEvent onLockedClick;

    public bool IsHeld { get; private set; }

    private Transform dockParent;
    private Vector3 dockWorldPos;
    private Quaternion dockWorldRot;
    private Vector3 dockLocalScale;
    private Collider[] toolColliders;
    private Coroutine returnCoroutine;
    private float currentSpinAngle = 0f;
    private bool isEngagedOnBolt = false;
    private float dockTableSurfaceY = 0f;
    private float cachedBottomDropFromRoot = 0f;
    private bool hasDockBounds = false;

    private void Awake()
    {
        toolColliders = GetComponentsInChildren<Collider>(true);
    }

    private void Start()
    {
        CaptureDockPose();
        RefreshLockVisual();
    }

    public void CaptureDockPose()
    {
        dockParent = transform.parent;
        dockWorldPos = transform.position;
        dockWorldRot = transform.rotation;
        dockLocalScale = transform.localScale;
        CaptureDockFloorBounds();
    }

    private void CaptureDockFloorBounds()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(false);
        bool found = false;
        Bounds combined = default;
        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled) continue;
            if (lockedIndicatorObject != null && r.transform.IsChildOf(lockedIndicatorObject.transform)) continue;
            if (!found)
            {
                combined = r.bounds;
                found = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }

        if (found)
        {
            dockTableSurfaceY = combined.min.y;
            cachedBottomDropFromRoot = Mathf.Max(0f, transform.position.y - combined.min.y);
            hasDockBounds = true;
        }
    }

    private bool ShouldPreventTableClipping()
    {
        if (!preventTableClipping) return false;
        if (antiClipSprayPaintOnly && toolKind != WorkbenchToolKind.SprayPaint) return false;
        return true;
    }

    public string GetDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(displayName)) return displayName;
        switch (toolKind)
        {
            case WorkbenchToolKind.Screwdriver: return screwdriverType.ToScrewdriverName();
            case WorkbenchToolKind.CleaningCloth: return "Cleaning Cloth";
            case WorkbenchToolKind.SprayPaint: return "Spray Paint Can";
            default: return gameObject.name;
        }
    }

    public void RefreshLockVisual(SaveManager saveManager = null)
    {
        if (lockedIndicatorObject == null) return;
        if (toolKind != WorkbenchToolKind.SprayPaint)
        {
            lockedIndicatorObject.SetActive(false);
            return;
        }
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        bool unlocked = saveManager == null || saveManager.IsToolUnlocked(2);
        lockedIndicatorObject.SetActive(!unlocked);
    }

    public void OnPickedUp()
    {
        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
            returnCoroutine = null;
        }

        if (!IsHeld)
        {
            CaptureDockPose();
        }

        IsHeld = true;
        isEngagedOnBolt = false;
        currentSpinAngle = 0f;
        SetCollidersEnabled(false);
        transform.SetParent(null, true);
        onPickedUp?.Invoke();
    }

    public void ReturnToDock(bool instant = false)
    {
        IsHeld = false;
        isEngagedOnBolt = false;

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
            returnCoroutine = null;
        }

        if (instant || !gameObject.activeInHierarchy || returnDuration <= 0.01f)
        {
            SnapToDockImmediate();
        }
        else
        {
            returnCoroutine = StartCoroutine(ReturnToDockRoutine());
        }

        onPutDown?.Invoke();
    }

    private void SnapToDockImmediate()
    {
        transform.SetParent(dockParent, true);
        transform.SetPositionAndRotation(dockWorldPos, dockWorldRot);
        transform.localScale = dockLocalScale;
        SetCollidersEnabled(true);
    }

    private IEnumerator ReturnToDockRoutine()
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;

        while (elapsed < returnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / returnDuration));
            transform.position = Vector3.Lerp(startPos, dockWorldPos, t);
            transform.rotation = Quaternion.Slerp(startRot, dockWorldRot, t);
            yield return null;
        }

        returnCoroutine = null;
        SnapToDockImmediate();
    }

    private void SetCollidersEnabled(bool enabled)
    {
        if (toolColliders == null) return;
        foreach (Collider col in toolColliders)
        {
            if (col != null) col.enabled = enabled;
        }
    }

    /// <summary>
    /// Smoothly tracks the mouse cursor in 3D space so the tool tip hovers right under the pointer.
    /// </summary>
    public void UpdateCursorFollow(Camera cam)
    {
        if (!IsHeld || cam == null) return;
        isEngagedOnBolt = false;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Vector3 tipTargetPos;

        if (Physics.Raycast(ray, out RaycastHit hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            tipTargetPos = hit.point - ray.direction * surfaceHoverOffset;
        }
        else
        {
            tipTargetPos = ray.GetPoint(defaultHoverDistance);
        }

        Quaternion targetRot;
        if (alignTipAxisWhileHovering && toolKind == WorkbenchToolKind.Screwdriver)
        {
            Vector3 localAxis = localTipAxis.sqrMagnitude > 0.0001f ? localTipAxis.normalized : Vector3.down;
            Vector3 desiredTipDir = (cam.transform.rotation * Quaternion.Euler(heldEulerOffset)) * Vector3.forward;
            targetRot = Quaternion.FromToRotation(localAxis, desiredTipDir);
        }
        else
        {
            // Keep the tool's natural upright orientation from the workbench (+ optional heldEulerOffset tilt)
            // instead of inheriting the top-down workbench camera's 90-degree pitch.
            targetRot = dockWorldRot * Quaternion.Euler(heldEulerOffset);
        }
        Vector3 targetRootPos = ComputeRootPosForTip(tipTargetPos, targetRot);

        if (ShouldPreventTableClipping() && hasDockBounds)
        {
            float minRootY = dockTableSurfaceY + cachedBottomDropFromRoot + tableFloorClearance;
            if (targetRootPos.y < minRootY)
            {
                targetRootPos.y = minRootY;
            }
        }

        float lerpT = Mathf.Clamp01(Time.deltaTime * followSmoothSpeed);
        transform.position = Vector3.Lerp(transform.position, targetRootPos, lerpT);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, lerpT);
    }

    /// <summary>
    /// Snaps the 3D screwdriver onto the active bolt head, aligns its shaft along the bolt's
    /// unscrew axis, and spins it visually in sync with DisassemblyController.
    /// </summary>
    public void UpdateBoltScrewingPose(Transform boltTransform, Vector3 worldUnscrewDir, float spinSpeedDegPerSec, bool isReassembling)
    {
        if (!IsHeld || boltTransform == null) return;

        Vector3 axisOut = worldUnscrewDir.sqrMagnitude > 0.0001f ? worldUnscrewDir.normalized : Vector3.up;
        Vector3 desiredTipWorldDir = -axisOut; // Shaft points from handle toward bolt head

        Vector3 localAxis = localTipAxis.sqrMagnitude > 0.0001f ? localTipAxis.normalized : Vector3.down;
        Quaternion alignRot = Quaternion.FromToRotation(localAxis, desiredTipWorldDir);

        float dirSign = isReassembling ? -1f : 1f;
        currentSpinAngle = (currentSpinAngle + dirSign * spinSpeedDegPerSec * spinSpeedMultiplier * Time.deltaTime) % 360f;
        Quaternion spinRot = Quaternion.AngleAxis(currentSpinAngle, axisOut);
        Quaternion targetRot = spinRot * alignRot;

        float plunge = plungeAmplitude > 0f ? Mathf.Sin(currentSpinAngle * Mathf.Deg2Rad * 2f) * plungeAmplitude : 0f;
        Vector3 tipTargetPos = boltTransform.position + axisOut * (boltTipClearance + plunge);
        Vector3 targetRootPos = ComputeRootPosForTip(tipTargetPos, targetRot);

        if (!isEngagedOnBolt)
        {
            isEngagedOnBolt = true;
            transform.SetPositionAndRotation(targetRootPos, targetRot);
        }
        else
        {
            float snapT = Mathf.Clamp01(Time.deltaTime * 35f);
            transform.position = Vector3.Lerp(transform.position, targetRootPos, snapT);
            transform.rotation = targetRot;
        }
    }

    private Vector3 ComputeRootPosForTip(Vector3 desiredTipWorldPos, Quaternion targetRootRot)
    {
        if (tipPivot == null) return desiredTipWorldPos;
        // Calculate tip offset relative to root in local space (accounting for scale)
        Vector3 localTipPos = transform.InverseTransformPoint(tipPivot.position);
        Vector3 scaledOffset = Vector3.Scale(localTipPos, transform.lossyScale);
        return desiredTipWorldPos - (targetRootRot * scaledOffset);
    }
}
