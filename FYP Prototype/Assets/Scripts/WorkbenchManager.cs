using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System; // Required for Events and Array sorting

public class PrecisionWorkbenchManager : MonoBehaviour
{
    [Header("Inspect Anchors")]
    public Transform inspectCenterPoint;

    [Header("Control Tuning")]
    public float centerPanRadius = 0.25f;
    public float rotationSpeed = 0.5f;
    public float snapThreshold = 1.0f;
    public float detachPullThreshold = 10f;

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

    private void OnEnable()
    {
        // Safety lock: ensure we are using the Workbench camera,
        // not the warehouse/player camera.
        if (mainCamera == null || mainCamera.name != "Inspect_Camera")
        {
            GameObject inspectCamObj = GameObject.Find("Inspect_Camera");

            if (inspectCamObj != null)
            {
                mainCamera = inspectCamObj.GetComponent<Camera>();
            }
        }
    }

    void Update()
    {
        // Do not run normal workbench controls while inside a minigame.
        if (MinigameManager.Instance != null &&
            MinigameManager.Instance.IsInMinigame)
        {
            return;
        }

        if (Mouse.current == null || isAnimatingFlight)
            return;

        HandleMouseInput();
    }

    private void HandleMouseInput()
    {
        Vector2 mousePos = Mouse.current.position.ReadValue();

        // =========================================================
        // 1. LEFT CLICK DOWN
        // =========================================================
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(mousePos);

            // RaycastAll lets us pierce through larger chassis colliders.
            RaycastHit[] hits = Physics.RaycastAll(ray);

            if (hits.Length > 0)
            {
                // Process hits from nearest to furthest.
                Array.Sort(
                    hits,
                    (a, b) => a.distance.CompareTo(b.distance)
                );

                // =================================================
                // SCREW & MINIGAME INTERCEPTION
                // =================================================

                if (mainBody != null)
                {
                    foreach (RaycastHit hit in hits)
                    {
                        // First priority: screws.
                        if (hit.collider.TryGetComponent<ScrewComponent>(
                            out ScrewComponent screw))
                        {
                            screw.InteractScrew();
                            return;
                        }

                        // Second priority: repair minigame panels.
                        if (hit.collider.TryGetComponent<RepairMinigameTrigger>(
                            out RepairMinigameTrigger puzzleZone))
                        {
                            puzzleZone.TriggerZoomedMinigame();
                            return;
                        }
                    }
                }

                // =================================================
                // FIND INSPECTABLE ITEM
                // =================================================

                InspectableItem clickedItem = null;
                InspectableItem firstHitItem = null;

                foreach (RaycastHit hit in hits)
                {
                    InspectableItem item =
                        hit.collider.GetComponentInParent<InspectableItem>();

                    if (item != null)
                    {
                        if (firstHitItem == null)
                        {
                            firstHitItem = item;
                        }

                        // Prioritize attached internal parts over the
                        // larger main-body collider.
                        if (mainBody != null &&
                            item != mainBody &&
                            item.isSnapped &&
                            item.transform.IsChildOf(mainBody.transform))
                        {
                            clickedItem = item;
                            break;
                        }
                    }
                }

                if (clickedItem == null)
                {
                    clickedItem = firstHitItem;
                }

                if (clickedItem != null)
                {
                    // =============================================
                    // GATE 1: ENTER INSPECTION
                    // =============================================

                    if (mainBody == null)
                    {
                        InspectableItem rootAssembly =
                            GetRootMainBody(clickedItem);

                        if (rootAssembly != null)
                        {
                            mainBody = rootAssembly;

                            mainBody.FreezePhysics();

                            // Remove table parenting so rotation occurs
                            // cleanly in world space.
                            mainBody.transform.SetParent(null, true);

                            // Force uniform scale to prevent skewing.
                            float maxScale = Mathf.Max(
                                mainBody.transform.localScale.x,
                                mainBody.transform.localScale.y,
                                mainBody.transform.localScale.z
                            );

                            mainBody.transform.localScale =
                                new Vector3(
                                    maxScale,
                                    maxScale,
                                    maxScale
                                );

                            StartCoroutine(
                                AnimateFlight(
                                    mainBody.transform,
                                    inspectCenterPoint.position,
                                    inspectCenterPoint.rotation,
                                    true
                                )
                            );
                        }

                        return;
                    }

                    // =============================================
                    // GATE 2: CONSOLE IS ALREADY FLOATING
                    // =============================================

                    bool isAttachedPart =
                        clickedItem.isSnapped &&
                        clickedItem.transform.IsChildOf(
                            mainBody.transform
                        );

                    if (clickedItem == mainBody || isAttachedPart)
                    {
                        if (isAttachedPart)
                        {
                            pendingDetachPart = clickedItem;
                            clickStartPosition = mousePos;
                        }

                        OnFoleyEvent?.Invoke();

                        Vector3 screenCenter =
                            mainCamera.WorldToScreenPoint(
                                mainBody.transform.position
                            );

                        float distanceToCenter =
                            Vector2.Distance(
                                mousePos,
                                new Vector2(
                                    screenCenter.x,
                                    screenCenter.y
                                )
                            );

                        if (distanceToCenter <
                            Screen.height * centerPanRadius)
                        {
                            isPanningMainBody = true;

                            panZDepth = screenCenter.z;

                            dragOffset =
                                mainBody.transform.position -
                                GetMouseWorldPos(
                                    mousePos,
                                    panZDepth
                                );
                        }
                        else
                        {
                            isRotatingMainBody = true;
                        }
                    }
                    else if (
                        !clickedItem.isMainBody &&
                        !clickedItem.isSnapped
                    )
                    {
                        // Loose tray part.
                        StartDraggingPart(
                            clickedItem,
                            mousePos
                        );
                    }
                }
            }
        }

        // =========================================================
        // 2. HOLD LEFT CLICK
        // =========================================================
        if (Mouse.current.leftButton.isPressed)
        {
            // -----------------------------------------------------
            // DETACH PART
            // -----------------------------------------------------

            if (pendingDetachPart != null)
            {
                if (Vector2.Distance(
                        mousePos,
                        clickStartPosition
                    ) > detachPullThreshold)
                {
                    // Mark the old part as detached.
                    // This automatically makes its slot available
                    // to another part.
                    pendingDetachPart.isSnapped = false;

                    OnDetachEvent?.Invoke();

                    isPanningMainBody = false;
                    isRotatingMainBody = false;

                    StartDraggingPart(
                        pendingDetachPart,
                        mousePos
                    );

                    pendingDetachPart = null;
                }
            }

            // -----------------------------------------------------
            // PAN MAIN BODY
            // -----------------------------------------------------

            if (isPanningMainBody &&
                mainBody != null &&
                draggingPart == null)
            {
                Vector3 targetPan =
                    GetMouseWorldPos(
                        mousePos,
                        panZDepth
                    ) + dragOffset;

                mainBody.transform.position =
                    Vector3.Lerp(
                        mainBody.transform.position,
                        targetPan,
                        Time.deltaTime * dragSmoothSpeed
                    );
            }

            // -----------------------------------------------------
            // ROTATE MAIN BODY
            // -----------------------------------------------------

            else if (
                isRotatingMainBody &&
                mainBody != null &&
                draggingPart == null
            )
            {
                Vector2 mouseDelta =
                    Mouse.current.delta.ReadValue();

                mainBody.transform.Rotate(
                    Vector3.up,
                    -mouseDelta.x * rotationSpeed,
                    Space.World
                );

                mainBody.transform.Rotate(
                    mainCamera.transform.right,
                    mouseDelta.y * rotationSpeed,
                    Space.World
                );
            }

            // -----------------------------------------------------
            // DRAG LOOSE / DETACHED PART
            // -----------------------------------------------------

            else if (draggingPart != null)
            {
                HandlePartDragging(mousePos);
            }
        }

        // =========================================================
        // 3. LEFT CLICK RELEASE
        // =========================================================
        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            pendingDetachPart = null;

            // Return panned console to inspection center.
            if (isPanningMainBody &&
                mainBody != null)
            {
                isPanningMainBody = false;

                StartCoroutine(
                    AnimateFlight(
                        mainBody.transform,
                        inspectCenterPoint.position,
                        mainBody.transform.rotation,
                        false
                    )
                );
            }

            isRotatingMainBody = false;

            if (draggingPart != null)
            {
                AudioHintSystem hint =
                    draggingPart.GetComponent<AudioHintSystem>();

                // =================================================
                // TRY TO SNAP
                // =================================================

                if (isMagneticPreviewActive)
                {
                    Transform target =
                        mainBody != null
                            ? mainBody.snapTargetLocation
                            : null;

                    // ---------------------------------------------
                    // FINAL OCCUPANCY CHECK
                    // ---------------------------------------------
                    // We check again here even though magnetic
                    // preview already checks it.
                    //
                    // This prevents two parts from claiming the
                    // same target on release.
                    // ---------------------------------------------

                    if (target != null &&
                        !IsSnapTargetOccupied(
                            target,
                            draggingPart
                        ))
                    {
                        // =========================================
                        // SUCCESSFUL SNAP
                        // =========================================

                        draggingPart.isSnapped = true;

                        // Parent to the socket first.
                        draggingPart.transform.SetParent(
                            target,
                            true
                        );

                        // Remove inherited scaling/shear.
                        draggingPart.transform.localScale =
                            Vector3.one;

                        // Align the attachment anchor exactly.
                        AlignToAnchor(
                            draggingPart,
                            target
                        );

                        // This becomes the part's new home state.
                        draggingPart.UpdateHomeTransform();

                        StartCoroutine(
                            AnimateSnapBounce(
                                draggingPart
                            )
                        );

                        Debug.Log(
                            $"[Snap Success] " +
                            $"{draggingPart.gameObject.name} " +
                            $"snapped to {target.name}."
                        );

                        OnSnapEvent?.Invoke();

                        if (hint != null)
                        {
                            Destroy(hint);
                        }
                    }
                    else
                    {
                        // =========================================
                        // SLOT OCCUPIED
                        // =========================================

                        Debug.LogWarning(
                            $"[Snap Blocked] " +
                            $"{draggingPart.gameObject.name} " +
                            $"cannot snap because " +
                            $"{target?.name ?? "the target"} " +
                            $"is already occupied."
                        );

                        // Treat this like a normal tray/desk drop.
                        DropPartToTrayOrDesk(
                            draggingPart,
                            hint
                        );
                    }
                }
                else
                {
                    // Normal tray/desk drop.
                    DropPartToTrayOrDesk(
                        draggingPart,
                        hint
                    );
                }

                draggingPart = null;
                isMagneticPreviewActive = false;
            }
        }

        // =========================================================
        // 4. RIGHT CLICK
        // =========================================================
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            if (draggingPart != null)
            {
                draggingPart.ResetState();

                StartCoroutine(
                    AnimateFlight(
                        draggingPart.transform,
                        draggingPart.OriginalPosition,
                        draggingPart.OriginalRotation,
                        false
                    )
                );

                OnFoleyEvent?.Invoke();

                AudioHintSystem hint =
                    draggingPart.GetComponent<AudioHintSystem>();

                if (hint != null)
                {
                    hint.isTemporarilyMuted = false;
                }

                draggingPart = null;
                isMagneticPreviewActive = false;

                return;
            }

            if (mainBody != null)
            {
                ExitInspectMode();
                return;
            }
        }

        // =========================================================
        // 5. EXPLICIT EXIT
        // =========================================================
        if (
            Keyboard.current.tabKey.wasPressedThisFrame ||
            Keyboard.current.escapeKey.wasPressedThisFrame
        )
        {
            if (mainBody != null)
            {
                ExitInspectMode();
            }

            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance.ExitWorkbenchState();
            }
        }
    }

    // =============================================================
    // DRAG & MATH HELPERS
    // =============================================================

    #region Drag & Math Helpers

    private void StartDraggingPart(
        InspectableItem part,
        Vector2 mousePos
    )
    {
        draggingPart = part;

        draggingPart.FreezePhysics();

        isMagneticPreviewActive = false;

        hasExitedSnapZone =
            !part.isSnapped;

        // Remove from old parent while dragging.
        draggingPart.transform.SetParent(
            null,
            true
        );

        // Match the console's uniform scale.
        if (mainBody != null)
        {
            draggingPart.transform.localScale =
                mainBody.transform.localScale;
        }

        dragPlane = new Plane(
            -mainCamera.transform.forward,
            inspectCenterPoint.position
        );

        Ray ray =
            mainCamera.ScreenPointToRay(mousePos);

        if (dragPlane.Raycast(
                ray,
                out float distance
            ))
        {
            dragOffset =
                draggingPart.transform.position -
                ray.GetPoint(distance);
        }

        OnFoleyEvent?.Invoke();

        AudioHintSystem hint =
            part.GetComponent<AudioHintSystem>();

        if (hint != null)
        {
            hint.isTemporarilyMuted = true;
        }
    }

    private void HandlePartDragging(
        Vector2 mousePos
    )
    {
        Ray ray =
            mainCamera.ScreenPointToRay(mousePos);

        if (dragPlane.Raycast(
                ray,
                out float distance
            ))
        {
            Vector3 targetRootPosition =
                ray.GetPoint(distance) +
                dragOffset;

            if (
                mainBody != null &&
                mainBody.snapTargetLocation != null
            )
            {
                Transform target =
                    mainBody.snapTargetLocation;

                Vector3 socketScreenPos =
                    mainCamera.WorldToScreenPoint(
                        target.position
                    );

                float pixelDistance =
                    Vector2.Distance(
                        mousePos,
                        new Vector2(
                            socketScreenPos.x,
                            socketScreenPos.y
                        )
                    );

                // Require the player to leave the snap zone
                // after detaching before snapping again.
                if (
                    !hasExitedSnapZone &&
                    pixelDistance > 80f
                )
                {
                    hasExitedSnapZone = true;
                }

                // =================================================
                // NEW: TARGET OCCUPANCY CHECK
                // =================================================

                bool targetOccupied =
                    IsSnapTargetOccupied(
                        target,
                        draggingPart
                    );

                // Only enable magnetic preview when:
                // 1. We have exited the original snap zone.
                // 2. Mouse is close enough.
                // 3. No other part owns the target.
                if (
                    hasExitedSnapZone &&
                    pixelDistance <= 80f &&
                    !targetOccupied
                )
                {
                    isMagneticPreviewActive = true;

                    Vector3 currentPos =
                        draggingPart.transform.position;

                    Quaternion currentRot =
                        draggingPart.transform.rotation;

                    AlignToAnchor(
                        draggingPart,
                        target
                    );

                    Vector3 magTargetPos =
                        draggingPart.transform.position;

                    Quaternion magTargetRot =
                        draggingPart.transform.rotation;

                    // Restore current transform before lerping.
                    draggingPart.transform.position =
                        currentPos;

                    draggingPart.transform.rotation =
                        currentRot;

                    draggingPart.transform.position =
                        Vector3.Lerp(
                            currentPos,
                            magTargetPos,
                            Time.deltaTime *
                            dragSmoothSpeed
                        );

                    draggingPart.transform.rotation =
                        Quaternion.Lerp(
                            currentRot,
                            magTargetRot,
                            Time.deltaTime *
                            dragSmoothSpeed
                        );

                    return;
                }
            }

            // No valid snap available.
            isMagneticPreviewActive = false;

            draggingPart.transform.position =
                Vector3.Lerp(
                    draggingPart.transform.position,
                    targetRootPosition,
                    Time.deltaTime *
                    dragSmoothSpeed
                );

            draggingPart.transform.rotation =
                Quaternion.Lerp(
                    draggingPart.transform.rotation,
                    inspectCenterPoint.rotation,
                    Time.deltaTime *
                    dragSmoothSpeed *
                    0.5f
                );
        }
    }

    // =============================================================
    // NEW: CHECK WHETHER A SNAP TARGET IS ALREADY OCCUPIED
    // =============================================================

    private bool IsSnapTargetOccupied(
        Transform target,
        InspectableItem partTryingToSnap
    )
    {
        if (target == null)
            return false;

        // Search all InspectableItems currently loaded.
        InspectableItem[] allItems =
            FindObjectsByType<InspectableItem>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        foreach (InspectableItem item in allItems)
        {
            if (item == null)
                continue;

            // Do not compare the dragged part against itself.
            if (item == partTryingToSnap)
                continue;

            // Main bodies are not replacement components.
            if (item.isMainBody)
                continue;

            // Only snapped parts can occupy a socket.
            if (!item.isSnapped)
                continue;

            // =====================================================
            // PRIMARY CHECK
            // =====================================================
            // Another snapped item uses this exact target.
            // =====================================================

            if (item.snapTargetLocation == target)
            {
                Debug.Log(
                    $"[Snap Occupied] {target.name} " +
                    $"is already occupied by " +
                    $"{item.gameObject.name}."
                );

                return true;
            }

            // =====================================================
            // SECONDARY CHECK
            // =====================================================
            // The part is physically parented under the target.
            //
            // This helps with older/pre-existing objects whose
            // snapTargetLocation reference may not have been
            // configured correctly.
            // =====================================================

            if (
                item.transform.parent == target ||
                item.transform.IsChildOf(target)
            )
            {
                Debug.Log(
                    $"[Snap Occupied] {target.name} " +
                    $"already contains " +
                    $"{item.gameObject.name}."
                );

                return true;
            }
        }

        return false;
    }

    // =============================================================
    // NORMAL DROP HANDLING
    // =============================================================

    private void DropPartToTrayOrDesk(
        InspectableItem part,
        AudioHintSystem hint
    )
    {
        Transform targetTray =
            GetNearestEmptyTrayAnchor(
                part.transform.position
            );

        part.transform.SetParent(
            null,
            true
        );

        // Keep scale consistent with console.
        if (mainBody != null)
        {
            part.transform.localScale =
                mainBody.transform.localScale;
        }

        part.isSnapped = false;

        if (targetTray != null)
        {
            StartCoroutine(
                AnimateFlight(
                    part.transform,
                    targetTray.position,
                    targetTray.rotation,
                    false
                )
            );
        }
        else
        {
            part.UnfreezePhysics();
        }

        OnFoleyEvent?.Invoke();

        if (hint != null)
        {
            hint.isTemporarilyMuted = false;
        }
    }

    private void AlignToAnchor(
        InspectableItem part,
        Transform target
    )
    {
        Transform anchor =
            part.GetAnchor();

        if (part.attachmentAnchor != null)
        {
            // Use world-space rotational offsets to prevent
            // gaps caused by rotation.
            Quaternion worldRotOffset =
                Quaternion.Inverse(
                    part.transform.rotation
                ) * anchor.rotation;

            part.transform.rotation =
                target.rotation *
                Quaternion.Inverse(
                    worldRotOffset
                );
        }
        else
        {
            part.transform.rotation =
                target.rotation;
        }

        // Update internal transform matrices before
        // calculating position.
        Physics.SyncTransforms();

        Vector3 posOffset =
            part.transform.position -
            anchor.position;

        part.transform.position =
            target.position +
            posOffset;
    }

    private Vector3 GetMouseWorldPos(
        Vector2 screenPos,
        float zDepth
    )
    {
        Vector3 point =
            new Vector3(
                screenPos.x,
                screenPos.y,
                zDepth
            );

        return mainCamera.ScreenToWorldPoint(
            point
        );
    }

    private InspectableItem GetRootMainBody(
        InspectableItem clickedItem
    )
    {
        if (clickedItem.isMainBody)
        {
            return clickedItem;
        }

        if (
            clickedItem.isSnapped &&
            clickedItem.transform.parent != null
        )
        {
            InspectableItem parentItem =
                clickedItem.transform.parent
                    .GetComponentInParent<InspectableItem>();

            if (
                parentItem != null &&
                parentItem.isMainBody
            )
            {
                return parentItem;
            }
        }

        return null;
    }

    private void ExitInspectMode()
    {
        if (draggingPart != null)
        {
            draggingPart.ResetState();
            draggingPart = null;
        }

        // Send main body back to table.
        mainBody.ResetState();

        StartCoroutine(
            AnimateFlight(
                mainBody.transform,
                mainBody.OriginalPosition,
                mainBody.OriginalRotation,
                false
            )
        );

        mainBody = null;
        pendingDetachPart = null;

        OnFoleyEvent?.Invoke();
    }

    #endregion

    // =============================================================
    // GAME JUICE ANIMATIONS
    // =============================================================

    #region Game Juice Animations (Coroutines)

    private IEnumerator AnimateFlight(
        Transform targetObj,
        Vector3 targetPos,
        Quaternion targetRot,
        bool playPickupAudio
    )
    {
        isAnimatingFlight = true;

        float time = 0;

        Vector3 startPos =
            targetObj.position;

        Quaternion startRot =
            targetObj.rotation;

        if (playPickupAudio)
        {
            OnFoleyEvent?.Invoke();
        }

        while (time < 1f)
        {
            time +=
                Time.deltaTime /
                transitionDuration;

            float curve =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    time
                );

            targetObj.position =
                Vector3.Lerp(
                    startPos,
                    targetPos,
                    curve
                );

            targetObj.rotation =
                Quaternion.Lerp(
                    startRot,
                    targetRot,
                    curve
                );

            yield return null;
        }

        targetObj.position =
            targetPos;

        targetObj.rotation =
            targetRot;

        isAnimatingFlight = false;
    }

    private IEnumerator AnimateSnapBounce(
        InspectableItem part
    )
    {
        float time = 0;
        float duration = 0.2f;

        // Use current scale to avoid inflation pops.
        Vector3 baseScale =
            part.transform.localScale;

        while (time < 1f)
        {
            time +=
                Time.deltaTime /
                duration;

            float sineArch =
                Mathf.Sin(
                    time *
                    Mathf.PI
                );

            float scaleMultiplier =
                1.0f +
                (sineArch *
                 bounceStrength);

            part.transform.localScale =
                baseScale *
                scaleMultiplier;

            yield return null;
        }

        part.transform.localScale =
            baseScale;
    }

    private Transform GetNearestEmptyTrayAnchor(
        Vector3 dropPosition
    )
    {
        if (
            partTrayAnchors == null ||
            partTrayAnchors.Length == 0
        )
        {
            return null;
        }

        Transform bestAnchor = null;

        float closestDistance =
            Mathf.Infinity;

        foreach (Transform anchor in partTrayAnchors)
        {
            if (anchor == null)
                continue;

            if (anchor.childCount == 0)
            {
                float dist =
                    Vector3.Distance(
                        dropPosition,
                        anchor.position
                    );

                if (dist < closestDistance)
                {
                    closestDistance =
                        dist;

                    bestAnchor =
                        anchor;
                }
            }
        }

        return bestAnchor;
    }

    #endregion

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (
            Application.isPlaying &&
            mainBody != null &&
            mainCamera != null &&
            !isPanningMainBody
        )
        {
            float dist =
                Vector3.Distance(
                    mainCamera.transform.position,
                    mainBody.transform.position
                );

            float worldRadius =
                centerPanRadius *
                2.0f *
                dist *
                Mathf.Tan(
                    mainCamera.fieldOfView *
                    0.5f *
                    Mathf.Deg2Rad
                );

            UnityEditor.Handles.color =
                Color.green;

            UnityEditor.Handles.DrawWireDisc(
                mainBody.transform.position,
                mainCamera.transform.forward,
                worldRadius
            );
        }
    }
#endif
}