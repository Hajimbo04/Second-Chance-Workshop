using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System; // Required for Events

public class PrecisionWorkbenchManager : MonoBehaviour
{
    [Header("Inspect Anchors")]
    public Transform inspectCenterPoint;

    [Header("Control Tuning")]
    public float centerPanRadius = 0.25f;
    public float rotationSpeed = 0.5f;
    public float snapThreshold = 1.0f;
    public float detachPullThreshold = 40f;

    [Header("Game Juice Tuning")]
    public float dragSmoothSpeed = 15f;
    public float transitionDuration = 0.35f;
    public float bounceStrength = 0.15f;

    [Header("Disassembly Tray Anchors")]
    [Tooltip("Drag empty transforms on your workbench table here where disassembled parts should sit.")]
    public Transform[] partTrayAnchors;

    // --- EVENT BROADCASTERS ---
    public event Action OnFoleyEvent;
    public event Action OnSnapEvent;
    public event Action OnDetachEvent;

    public Camera mainCamera;

    // State Tracking
    private InspectableItem mainBody;
    private InspectableItem draggingPart;
    private InspectableItem pendingDetachPart;

    private bool isRotatingMainBody = false;
    private bool isPanningMainBody = false;
    private bool isMagneticPreviewActive = false;
    private bool isAnimatingFlight = false;
    private bool hasExitedSnapZone = true;

    // Drag Math
    private Plane dragPlane;
    private Vector3 dragOffset;
    private float panZDepth;
    private Vector2 clickStartPosition;

    void Start()
    {

    }

    void Update()
    {
        if (Mouse.current == null || isAnimatingFlight) return;
        HandleMouseInput();
    }

    private void HandleMouseInput()
    {
        Vector2 mousePos = Mouse.current.position.ReadValue();

        // ---------------------------------------------------------
        // 1. LEFT CLICK DOWN
        // ---------------------------------------------------------
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                InspectableItem clickedItem = hit.collider.GetComponentInParent<InspectableItem>();

                if (clickedItem != null)
                {
                    // --- GATE 1: IS THE CONSOLE ON THE TABLE? ---
                    // If we aren't currently inspecting the main console yet...
                    if (mainBody == null)
                    {
                        InspectableItem rootAssembly = GetRootMainBody(clickedItem);

                        if (rootAssembly != null)
                        {
                            // ONLY pick up the main console body! Ignore any clicks on loose parts!
                            mainBody = rootAssembly;
                            mainBody.FreezePhysics();
                            StartCoroutine(AnimateFlight(mainBody.transform, inspectCenterPoint.position, inspectCenterPoint.rotation, true));
                        }
                        return; // HARD STOP: Do not allow dragging or detaching of child parts!
                    }

                    // --- GATE 2: CONSOLE IS FLOATING IN INSPECT MODE ---
                    // Now that mainBody is active, we unlock part interaction!
                    bool isAttachedPart = clickedItem.isSnapped && clickedItem.transform.IsChildOf(mainBody.transform);

                    if (clickedItem == mainBody || isAttachedPart)
                    {
                        if (isAttachedPart)
                        {
                            pendingDetachPart = clickedItem;
                            clickStartPosition = mousePos;
                        }

                        OnFoleyEvent?.Invoke();

                        Vector3 screenCenter = mainCamera.WorldToScreenPoint(mainBody.transform.position);
                        float distanceToCenter = Vector2.Distance(mousePos, new Vector2(screenCenter.x, screenCenter.y));

                        if (distanceToCenter < Screen.height * centerPanRadius)
                        {
                            isPanningMainBody = true;
                            panZDepth = screenCenter.z;
                            dragOffset = mainBody.transform.position - GetMouseWorldPos(mousePos, panZDepth);
                        }
                        else
                        {
                            isRotatingMainBody = true;
                        }
                    }
                    else if (!clickedItem.isMainBody && !clickedItem.isSnapped)
                    {
                        // Allow grabbing loose parts that are already laying on the tray
                        StartDraggingPart(clickedItem, mousePos);
                    }
                }
            }
        }

        if (Mouse.current.leftButton.isPressed)
        {
            if (pendingDetachPart != null)
            {
                if (Vector2.Distance(mousePos, clickStartPosition) > detachPullThreshold)
                {
                    pendingDetachPart.ResetState();

                    // FOLEY TRIGGER: Yanking part off
                    OnDetachEvent?.Invoke();

                    isPanningMainBody = false;
                    isRotatingMainBody = false;
                    StartDraggingPart(pendingDetachPart, mousePos);
                    pendingDetachPart = null;
                }
            }

            if (isPanningMainBody && mainBody != null && draggingPart == null)
            {
                Vector3 targetPan = GetMouseWorldPos(mousePos, panZDepth) + dragOffset;
                mainBody.transform.position = Vector3.Lerp(mainBody.transform.position, targetPan, Time.deltaTime * dragSmoothSpeed);
            }
            else if (isRotatingMainBody && mainBody != null && draggingPart == null)
            {
                Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                mainBody.transform.Rotate(Vector3.up, -mouseDelta.x * rotationSpeed, Space.World);
                mainBody.transform.Rotate(mainCamera.transform.right, mouseDelta.y * rotationSpeed, Space.World);
            }
            else if (draggingPart != null)
            {
                HandlePartDragging(mousePos);
            }
        }

        // ---------------------------------------------------------
        // 3. LEFT CLICK RELEASE
        // ---------------------------------------------------------
        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            pendingDetachPart = null;

            if (isPanningMainBody && mainBody != null)
            {
                isPanningMainBody = false;
                StartCoroutine(AnimateFlight(mainBody.transform, inspectCenterPoint.position, mainBody.transform.rotation, false));
            }

            isRotatingMainBody = false;

            if (draggingPart != null)
            {
                AudioHintSystem hint = draggingPart.GetComponent<AudioHintSystem>();

                if (isMagneticPreviewActive)
                {
                    draggingPart.isSnapped = true;
                    AlignToAnchor(draggingPart, mainBody.snapTargetLocation);


                    draggingPart.transform.SetParent(mainBody.snapTargetLocation, true);

                    draggingPart.transform.localScale = draggingPart.OriginalScale;
                    draggingPart.UpdateHomeTransform();

                    StartCoroutine(AnimateSnapBounce(draggingPart));

                    // SNAP TRIGGER: Successful Attachment
                    OnSnapEvent?.Invoke();
                    if (hint != null) Destroy(hint);
                }
                else
                {
                    // PART IS DROPPED IN MID-AIR -> ROUTE TO THE NEAREST DESK TRAY ANCHOR!
                    Transform targetTray = GetNearestEmptyTrayAnchor(draggingPart.transform.position);

                    if (targetTray != null)
                    {
                        // Parent it to the desk tray slot so it stays organized
                        draggingPart.transform.SetParent(targetTray, true);
                        draggingPart.transform.localScale = draggingPart.OriginalScale; // Keep proportions pure!
                        draggingPart.isSnapped = false;

                        // Fly smoothly onto the desk tray slot
                        StartCoroutine(AnimateFlight(draggingPart.transform, targetTray.position, targetTray.rotation, false));
                    }
                    else
                    {
                        // Failsafe: If all desk tray slots are full, just drop it safely on the desk surface
                        draggingPart.transform.SetParent(null, true);
                        draggingPart.transform.localScale = draggingPart.OriginalScale;
                        draggingPart.isSnapped = false;
                        draggingPart.UnfreezePhysics(); // Let gravity drop it onto the wood
                    }

                    OnFoleyEvent?.Invoke();
                    if (hint != null) hint.isTemporarilyMuted = false;
                }

                draggingPart = null;
                isMagneticPreviewActive = false;
            }
        }

        // ---------------------------------------------------------
        // 4. RIGHT CLICK (Exit)
        // ---------------------------------------------------------
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            // If you are currently dragging a loose part, drop it back to where it was
            if (draggingPart != null)
            {
                draggingPart.ResetState();
                StartCoroutine(AnimateFlight(draggingPart.transform, draggingPart.OriginalPosition, draggingPart.OriginalRotation, false));
                OnFoleyEvent?.Invoke();

                AudioHintSystem hint = draggingPart.GetComponent<AudioHintSystem>();
                if (hint != null) hint.isTemporarilyMuted = false;

                draggingPart = null;
                isMagneticPreviewActive = false;
                return;
            }

            // If you are inspecting the main console in floating view, return it to the table
            if (mainBody != null)
            {
                ExitInspectMode();
                return;
            }
        }

        // ---------------------------------------------------------
        // 5. EXPLICIT EXIT (TAB or ESC to Leave Workbench)
        // ---------------------------------------------------------
        if (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // Safety: Put the main body down automatically before switching cameras
            if (mainBody != null)
            {
                ExitInspectMode();
            }

            // Tell the master manager to swap the cameras back to Li Xuan
            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance.ExitWorkbenchState();
            }
        }
    }

    #region Drag & Math Helpers
    private void StartDraggingPart(InspectableItem part, Vector2 mousePos)
    {
        draggingPart = part;
        draggingPart.FreezePhysics();
        isMagneticPreviewActive = false;

        hasExitedSnapZone = !part.isSnapped;
        draggingPart.transform.SetParent(null, true);
        draggingPart.transform.localScale = Vector3.one;

        dragPlane = new Plane(-mainCamera.transform.forward, inspectCenterPoint.position);

        Ray ray = mainCamera.ScreenPointToRay(mousePos);
        if (dragPlane.Raycast(ray, out float distance))
        {
            dragOffset = draggingPart.transform.position - ray.GetPoint(distance);
        }

        // FOLEY TRIGGER: Pick up loose part
        OnFoleyEvent?.Invoke();

        AudioHintSystem hint = part.GetComponent<AudioHintSystem>();
        if (hint != null) hint.isTemporarilyMuted = true;
    }

    private void HandlePartDragging(Vector2 mousePos)
    {
        Ray ray = mainCamera.ScreenPointToRay(mousePos);
        if (dragPlane.Raycast(ray, out float distance))
        {
            Vector3 targetRootPosition = ray.GetPoint(distance) + dragOffset;
            Transform partAnchor = draggingPart.GetAnchor();

            if (mainBody != null && mainBody.snapTargetLocation != null)
            {
                Vector3 socketScreenPos = mainCamera.WorldToScreenPoint(mainBody.snapTargetLocation.position);
                float pixelDistance = Vector2.Distance(mousePos, new Vector2(socketScreenPos.x, socketScreenPos.y));

                // 1. If we are currently locked inside the socket we just left, check if we escaped!
                if (!hasExitedSnapZone)
                {
                    if (pixelDistance > 80f)
                    {
                        hasExitedSnapZone = true; // We broke free! Snapping is re-enabled for this drag.
                    }
                }

                // 2. ONLY allow magnetic preview to trigger if we have successfully escaped the zone!
                if (hasExitedSnapZone && pixelDistance <= 80f)
                {
                    isMagneticPreviewActive = true;
                    Vector3 currentPos = draggingPart.transform.position;
                    Quaternion currentRot = draggingPart.transform.rotation;

                    AlignToAnchor(draggingPart, mainBody.snapTargetLocation);
                    Vector3 magTargetPos = draggingPart.transform.position;
                    Quaternion magTargetRot = draggingPart.transform.rotation;

                    draggingPart.transform.position = currentPos;
                    draggingPart.transform.rotation = currentRot;

                    draggingPart.transform.position = Vector3.Lerp(currentPos, magTargetPos, Time.deltaTime * dragSmoothSpeed);
                    draggingPart.transform.rotation = Quaternion.Lerp(currentRot, magTargetRot, Time.deltaTime * dragSmoothSpeed);
                    return;
                }
            }

            isMagneticPreviewActive = false;
            draggingPart.transform.position = Vector3.Lerp(draggingPart.transform.position, targetRootPosition, Time.deltaTime * dragSmoothSpeed);
            draggingPart.transform.rotation = Quaternion.Lerp(draggingPart.transform.rotation, inspectCenterPoint.rotation, Time.deltaTime * dragSmoothSpeed * 0.5f);
        }
    }

    private void AlignToAnchor(InspectableItem part, Transform target)
    {
        Transform anchor = part.GetAnchor();
        if (part.attachmentAnchor != null)
        {
            // Calculate true rotational offset between root and anchor in world space
            Quaternion worldRotOffset = Quaternion.Inverse(part.transform.rotation) * anchor.rotation;
            part.transform.rotation = target.rotation * Quaternion.Inverse(worldRotOffset);
        }
        else
        {
            part.transform.rotation = target.rotation;
        }

        // Force Unity to update transform matrices immediately so position calculation is 100% accurate
        Physics.SyncTransforms();

        Vector3 posOffset = part.transform.position - anchor.position;
        part.transform.position = target.position + posOffset;
    }

    private Vector3 GetMouseWorldPos(Vector2 screenPos, float zDepth)
    {
        Vector3 point = new Vector3(screenPos.x, screenPos.y, zDepth);
        return mainCamera.ScreenToWorldPoint(point);
    }

    private InspectableItem GetRootMainBody(InspectableItem clickedItem)
    {
        if (clickedItem.isMainBody) return clickedItem;
        if (clickedItem.isSnapped && clickedItem.transform.parent != null)
            return clickedItem.transform.parent.GetComponentInParent<InspectableItem>();
        return null;
    }

    private void ExitInspectMode()
    {
        // ONLY reset loose parts that were left floating in mid-air or being dragged, NEVER docked parts!
        if (draggingPart != null)
        {
            draggingPart.ResetState();
            draggingPart = null;
        }

        mainBody.ResetState();
        StartCoroutine(AnimateFlight(mainBody.transform, mainBody.OriginalPosition, mainBody.OriginalRotation, false));

        mainBody = null;
        pendingDetachPart = null;

        OnFoleyEvent?.Invoke();
    }
    #endregion

    #region Game Juice Animations (Coroutines)
    private IEnumerator AnimateFlight(Transform targetObj, Vector3 targetPos, Quaternion targetRot, bool playPickupAudio)
    {
        isAnimatingFlight = true;
        float time = 0;
        Vector3 startPos = targetObj.position;
        Quaternion startRot = targetObj.rotation;

        // FOLEY TRIGGER: Lifting main body
        if (playPickupAudio) OnFoleyEvent?.Invoke();

        while (time < 1f)
        {
            time += Time.deltaTime / transitionDuration;
            float curve = Mathf.SmoothStep(0f, 1f, time);

            targetObj.position = Vector3.Lerp(startPos, targetPos, curve);
            targetObj.rotation = Quaternion.Lerp(startRot, targetRot, curve);
            yield return null;
        }

        targetObj.position = targetPos;
        targetObj.rotation = targetRot;
        isAnimatingFlight = false;
    }

    private IEnumerator AnimateSnapBounce(InspectableItem part)
    {
        float time = 0;
        float duration = 0.2f;
        Vector3 baseScale = part.OriginalScale;

        while (time < 1f)
        {
            time += Time.deltaTime / duration;
            float sineArch = Mathf.Sin(time * Mathf.PI);
            float scaleMultiplier = 1.0f + (sineArch * bounceStrength);

            part.transform.localScale = baseScale * scaleMultiplier;
            yield return null;
        }

        part.transform.localScale = baseScale;
    }

    /// <summary>
    /// Finds the closest tray anchor on the desk that doesn't already have a part sitting on it.
    /// </summary>
    private Transform GetNearestEmptyTrayAnchor(Vector3 dropPosition)
    {
        if (partTrayAnchors == null || partTrayAnchors.Length == 0) return null;

        Transform bestAnchor = null;
        float closestDistance = Mathf.Infinity;

        foreach (Transform anchor in partTrayAnchors)
        {
            // If childCount is 0, the slot is completely empty and available!
            if (anchor.childCount == 0)
            {
                float dist = Vector3.Distance(dropPosition, anchor.position);
                if (dist < closestDistance)
                {
                    closestDistance = dist;
                    bestAnchor = anchor;
                }
            }
        }

        return bestAnchor;
    }
    #endregion

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (Application.isPlaying && mainBody != null && mainCamera != null && !isPanningMainBody)
        {
            float dist = Vector3.Distance(mainCamera.transform.position, mainBody.transform.position);
            float worldRadius = centerPanRadius * 2.0f * dist * Mathf.Tan(mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            UnityEditor.Handles.color = Color.green;
            UnityEditor.Handles.DrawWireDisc(mainBody.transform.position, mainCamera.transform.forward, worldRadius);
        }
    }
#endif
}