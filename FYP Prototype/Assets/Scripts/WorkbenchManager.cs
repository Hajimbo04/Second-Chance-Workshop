using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System;

public class PrecisionWorkbenchManager : MonoBehaviour
{
    // =========================================================
    // INSPECTION
    // =========================================================

    [Header("Inspect Anchors")]
    public Transform inspectCenterPoint;

    [Header("Workbench Systems")]
    [SerializeField] private WorkbenchFeedback workbenchFeedback;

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


    // =========================================================
    // FEATURE #4 - CLEANING
    // =========================================================

    [Header("Cleaning System")]

    [Tooltip("How much dirt is removed for each successful wipe.")]
    public float cleaningStrength = 5f;

    [Tooltip("How many screen pixels the mouse must travel before another cleaning tick occurs.")]
    public float cleaningStrokeDistance = 25f;

    [Tooltip("Only allow cleaning when a device is being inspected.")]
    public bool cleaningRequiresInspection = true;

    // =========================================================
    // EVENTS
    // =========================================================

    public event Action OnFoleyEvent;
    public event Action OnSnapEvent;
    public event Action OnDetachEvent;

    public Camera mainCamera;

    // =========================================================
    // STATE TRACKING
    // =========================================================

    private InspectableItem mainBody;
    private InspectableItem draggingPart;
    private InspectableItem pendingDetachPart;

    private bool isRotatingMainBody = false;
    private bool isPanningMainBody = false;
    private bool isMagneticPreviewActive = false;
    private bool isAnimatingFlight = false;
    private bool hasExitedSnapZone = true;

    // =========================================================
    // DRAG MATH
    // =========================================================

    private Plane dragPlane;
    private Vector3 dragOffset;
    private float panZDepth;
    private Vector2 clickStartPosition;

    // =========================================================
    // CLEANING STATE
    // =========================================================

    private Vector2 lastCleaningMousePosition;
    private CleanableSurface currentCleaningSurface;
    private bool hasCleaningPosition = false;

    // =========================================================
    // UNITY
    // =========================================================

    private void OnEnable()
    {
        // Safety lock:
        // Make sure we're using the inspection camera.
        if (mainCamera == null ||
            mainCamera.name != "Inspect_Camera")
        {
            GameObject inspectCamObj =
                GameObject.Find("Inspect_Camera");

            if (inspectCamObj != null)
            {
                mainCamera =
                    inspectCamObj.GetComponent<Camera>();
            }
        }
    }

    void Update()
    {
        // Do not allow normal workbench interaction
        // while a minigame is active.
        if (MinigameManager.Instance != null &&
            MinigameManager.Instance.IsInMinigame)
        {
            return;
        }

        if (Mouse.current == null ||
            isAnimatingFlight)
        {
            return;
        }

        HandleMouseInput();
    }

    // =========================================================
    // MAIN INPUT
    // =========================================================

    private void HandleMouseInput()
    {
        Vector2 mousePos =
            Mouse.current.position.ReadValue();

        // =====================================================
        // 1. LEFT CLICK DOWN
        // =====================================================

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray =
                mainCamera.ScreenPointToRay(mousePos);

            RaycastHit[] hits =
                Physics.RaycastAll(ray);

            if (hits.Length > 0)
            {
                Array.Sort(
                    hits,
                    (a, b) =>
                        a.distance.CompareTo(b.distance)
                );

                // =============================================
                // FEATURE #3
                // CLICK PARTICLE
                // =============================================
                if (workbenchFeedback != null)
                {
                    workbenchFeedback.SpawnClickParticle(hits[0]);
                }
                // =============================================
                // SCREWS & MINIGAMES
                // =============================================

                if (mainBody != null)
                {
                    foreach (RaycastHit hit in hits)
                    {
                        // Screw
                        ScrewComponent screw =
                            hit.collider
                                .GetComponent<ScrewComponent>();

                        if (screw == null)
                        {
                            screw =
                                hit.collider
                                    .GetComponentInParent<ScrewComponent>();
                        }

                        if (screw != null)
                        {
                            screw.InteractScrew();
                            return;
                        }

                        // Minigame
                        RepairMinigameTrigger puzzleZone =
                            hit.collider
                                .GetComponent<RepairMinigameTrigger>();

                        if (puzzleZone == null)
                        {
                            puzzleZone =
                                hit.collider
                                    .GetComponentInParent<RepairMinigameTrigger>();
                        }

                        if (puzzleZone != null)
                        {
                            puzzleZone.TriggerZoomedMinigame();
                            return;
                        }
                    }
                }

                // =============================================
                // FIND INSPECTABLE ITEM
                // =============================================

                InspectableItem clickedItem = null;
                InspectableItem firstHitItem = null;

                foreach (RaycastHit hit in hits)
                {
                    InspectableItem item =
                        hit.collider
                            .GetComponentInParent<InspectableItem>();

                    if (item == null)
                        continue;

                    if (firstHitItem == null)
                    {
                        firstHitItem = item;
                    }

                    // Prioritize attached child parts.
                    if (mainBody != null &&
                        item != mainBody &&
                        item.isSnapped &&
                        item.transform.IsChildOf(
                            mainBody.transform))
                    {
                        clickedItem = item;
                        break;
                    }
                }

                if (clickedItem == null)
                {
                    clickedItem = firstHitItem;
                }

                if (clickedItem != null)
                {
                    // =========================================
                    // DEVICE IS NOT YET BEING INSPECTED
                    // =========================================

                    if (mainBody == null)
                    {
                        InspectableItem rootAssembly =
                            GetRootMainBody(clickedItem);

                        if (rootAssembly != null)
                        {
                            mainBody = rootAssembly;

                            mainBody.FreezePhysics();

                            mainBody.transform.SetParent(
                                null,
                                true
                            );

                            // Force uniform scale.
                            float maxScale =
                                Mathf.Max(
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

                    // =========================================
                    // DEVICE IS ALREADY BEING INSPECTED
                    // =========================================

                    bool isAttachedPart =
                        clickedItem.isSnapped &&
                        clickedItem.transform.IsChildOf(
                            mainBody.transform
                        );

                    if (clickedItem == mainBody ||
                        isAttachedPart)
                    {
                        if (isAttachedPart)
                        {
                            pendingDetachPart =
                                clickedItem;

                            clickStartPosition =
                                mousePos;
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
                            Screen.height *
                            centerPanRadius)
                        {
                            isPanningMainBody = true;

                            panZDepth =
                                screenCenter.z;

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

                    // Loose replacement part
                    else if (!clickedItem.isMainBody &&
                             !clickedItem.isSnapped)
                    {
                        StartDraggingPart(
                            clickedItem,
                            mousePos
                        );
                    }
                }
            }
        }

        // =====================================================
        // 2. HOLD LEFT CLICK
        // =====================================================

        if (Mouse.current.leftButton.isPressed)
        {
            // =============================================
            // FEATURE #4
            // CLEANING
            // =============================================

            HandleCleaning(mousePos);

            // =============================================
            // DETACH PART
            // =============================================

            if (pendingDetachPart != null)
            {
                if (Vector2.Distance(
                        mousePos,
                        clickStartPosition
                    ) > detachPullThreshold)
                {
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

            // =============================================
            // PAN MAIN BODY
            // =============================================

            if (isPanningMainBody &&
                mainBody != null &&
                draggingPart == null)
            {
                Vector3 targetPan =
                    GetMouseWorldPos(
                        mousePos,
                        panZDepth
                    ) +
                    dragOffset;

                mainBody.transform.position =
                    Vector3.Lerp(
                        mainBody.transform.position,
                        targetPan,
                        Time.deltaTime *
                        dragSmoothSpeed
                    );
            }

            // =============================================
            // ROTATE MAIN BODY
            // =============================================

            else if (isRotatingMainBody &&
                     mainBody != null &&
                     draggingPart == null)
            {
                Vector2 mouseDelta =
                    Mouse.current.delta.ReadValue();

                mainBody.transform.Rotate(
                    Vector3.up,
                    -mouseDelta.x *
                    rotationSpeed,
                    Space.World
                );

                mainBody.transform.Rotate(
                    mainCamera.transform.right,
                    mouseDelta.y *
                    rotationSpeed,
                    Space.World
                );
            }

            // =============================================
            // DRAG PART
            // =============================================

            else if (draggingPart != null)
            {
                HandlePartDragging(mousePos);
            }
        }

        // =====================================================
        // 3. LEFT CLICK RELEASE
        // =====================================================

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            // Stop current cleaning stroke.
            ResetCleaningStroke();

            pendingDetachPart = null;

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
                    draggingPart
                        .GetComponent<AudioHintSystem>();

                if (isMagneticPreviewActive)
                {
                    Transform target =
                        mainBody != null
                            ? mainBody.snapTargetLocation
                            : null;

                    // =====================================
                    // FEATURE #2
                    // CHECK SLOT OCCUPANCY
                    // =====================================

                    if (target != null &&
                        !IsSnapTargetOccupied(
                            target,
                            draggingPart
                        ))
                    {
                        // Successful snap.
                        draggingPart.isSnapped = true;

                        draggingPart.transform.SetParent(
                            target,
                            true
                        );

                        draggingPart.transform.localScale =
                            Vector3.one;

                        AlignToAnchor(
                            draggingPart,
                            target
                        );

                        draggingPart.UpdateHomeTransform();

                        StartCoroutine(
                            AnimateSnapBounce(
                                draggingPart
                            )
                        );

                        Debug.Log(
                            "[Snap Success] " +
                            draggingPart.gameObject.name +
                            " snapped to " +
                            target.name
                        );

                        OnSnapEvent?.Invoke();

                        if (hint != null)
                        {
                            Destroy(hint);
                        }
                    }
                    else
                    {
                        Debug.LogWarning(
                            "[Snap Blocked] " +
                            draggingPart.gameObject.name +
                            " cannot snap because the target " +
                            "is already occupied."
                        );

                        DropPartToTrayOrDesk(
                            draggingPart,
                            hint
                        );
                    }
                }
                else
                {
                    DropPartToTrayOrDesk(
                        draggingPart,
                        hint
                    );
                }

                draggingPart = null;
                isMagneticPreviewActive = false;
            }
        }

        // =====================================================
        // 4. RIGHT CLICK
        // =====================================================

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            ResetCleaningStroke();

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
                    draggingPart
                        .GetComponent<AudioHintSystem>();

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

        // =====================================================
        // 5. EXIT WORKBENCH
        // =====================================================

        if (Keyboard.current.tabKey.wasPressedThisFrame ||
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ResetCleaningStroke();

            if (mainBody != null)
            {
                ExitInspectMode();
            }

            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance
                    .ExitWorkbenchState();
            }
        }
    }



    // =========================================================
    // FEATURE #4
    // CLEANING
    // =========================================================

private void HandleCleaning(Vector2 mousePos)
{
    // Cleaning is only available once the device
    // has been brought into inspection mode.
    if (cleaningRequiresInspection &&
        mainBody == null)
    {
        ResetCleaningStroke();
        return;
    }

    Ray ray =
        mainCamera.ScreenPointToRay(
            mousePos
        );

    RaycastHit[] hits =
        Physics.RaycastAll(ray);

    if (hits.Length == 0)
    {
        ResetCleaningStroke();
        return;
    }

    Array.Sort(
        hits,
        (a, b) =>
            a.distance.CompareTo(b.distance)
    );

    CleanableSurface surface = null;
    RaycastHit cleaningHit = default;

    // Search through the objects under the mouse
    // for something with CleanableSurface.
    foreach (RaycastHit hit in hits)
    {
        surface =
            hit.collider
                .GetComponentInParent<CleanableSurface>();

        if (surface != null)
        {
            cleaningHit = hit;
            break;
        }
    }

    // Nothing cleanable underneath mouse.
    if (surface == null)
    {
        ResetCleaningStroke();
        return;
    }

    // Already finished.
    if (surface.IsFullyClean)
    {
        ResetCleaningStroke();
        return;
    }

    // First frame touching this surface.
    if (currentCleaningSurface != surface ||
        !hasCleaningPosition)
    {
        currentCleaningSurface = surface;

        lastCleaningMousePosition =
            mousePos;

        hasCleaningPosition = true;

        return;
    }

    float movedDistance =
        Vector2.Distance(
            mousePos,
            lastCleaningMousePosition
        );

    // Require actual wiping movement.
    if (movedDistance <
        cleaningStrokeDistance)
    {
        return;
    }

    // =============================================
    // SUCCESSFUL CLEANING WIPE
    // =============================================

    surface.ApplyCleaning(
        cleaningStrength
    );

    // Spawn the particle using the new
    // WorkbenchFeedback component.
    if (workbenchFeedback != null)
    {
        workbenchFeedback.SpawnClickParticle(
            cleaningHit
        );
    }

    lastCleaningMousePosition =
        mousePos;
}

private void ResetCleaningStroke()
{
    currentCleaningSurface = null;
    hasCleaningPosition = false;
}
    // =========================================================
    // DRAGGING
    // =========================================================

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

        draggingPart.transform.SetParent(
            null,
            true
        );

        // Keep dragged part at the same scale
        // as the inspected console.
        if (mainBody != null)
        {
            draggingPart.transform.localScale =
                mainBody.transform.localScale;
        }

        dragPlane =
            new Plane(
                -mainCamera.transform.forward,
                inspectCenterPoint.position
            );

        Ray ray =
            mainCamera.ScreenPointToRay(
                mousePos
            );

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
            mainCamera.ScreenPointToRay(
                mousePos
            );

        if (dragPlane.Raycast(
                ray,
                out float distance
            ))
        {
            Vector3 targetRootPosition =
                ray.GetPoint(distance) +
                dragOffset;

            if (mainBody != null &&
                mainBody.snapTargetLocation != null)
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

                if (!hasExitedSnapZone &&
                    pixelDistance > 80f)
                {
                    hasExitedSnapZone = true;
                }

                // =============================================
                // FEATURE #2
                // SLOT OCCUPANCY CHECK
                // =============================================

                bool targetOccupied =
                    IsSnapTargetOccupied(
                        target,
                        draggingPart
                    );

                if (hasExitedSnapZone &&
                    pixelDistance <= 80f &&
                    !targetOccupied)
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

                    Vector3 magneticTargetPosition =
                        draggingPart.transform.position;

                    Quaternion magneticTargetRotation =
                        draggingPart.transform.rotation;

                    // Restore before smoothing.
                    draggingPart.transform.position =
                        currentPos;

                    draggingPart.transform.rotation =
                        currentRot;

                    draggingPart.transform.position =
                        Vector3.Lerp(
                            currentPos,
                            magneticTargetPosition,
                            Time.deltaTime *
                            dragSmoothSpeed
                        );

                    draggingPart.transform.rotation =
                        Quaternion.Lerp(
                            currentRot,
                            magneticTargetRotation,
                            Time.deltaTime *
                            dragSmoothSpeed
                        );

                    return;
                }
            }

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

    // =========================================================
    // FEATURE #2
    // CHECK IF A SNAP SLOT IS OCCUPIED
    // =========================================================

    private bool IsSnapTargetOccupied(
        Transform target,
        InspectableItem partTryingToSnap
    )
    {
        if (target == null)
            return false;

        InspectableItem[] allItems =
            FindObjectsByType<InspectableItem>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        foreach (InspectableItem item in allItems)
        {
            if (item == null)
                continue;

            if (item == partTryingToSnap)
                continue;

            // Main device itself does not count
            // as occupying the replacement slot.
            if (item.isMainBody)
                continue;

            if (!item.isSnapped)
                continue;

            // Same logical snap target.
            if (item.snapTargetLocation == target)
            {
                Debug.Log(
                    "[Snap Occupied] " +
                    target.name +
                    " is occupied by " +
                    item.gameObject.name
                );

                return true;
            }

            // Or physically parented underneath target.
            if (item.transform.parent == target ||
                item.transform.IsChildOf(target))
            {
                Debug.Log(
                    "[Snap Occupied] " +
                    target.name +
                    " contains " +
                    item.gameObject.name
                );

                return true;
            }
        }

        return false;
    }

    // =========================================================
    // DROP PART
    // =========================================================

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

    // =========================================================
    // ALIGNMENT
    // =========================================================

    private void AlignToAnchor(
        InspectableItem part,
        Transform target
    )
    {
        Transform anchor =
            part.GetAnchor();

        if (part.attachmentAnchor != null)
        {
            Quaternion worldRotOffset =
                Quaternion.Inverse(
                    part.transform.rotation
                ) *
                anchor.rotation;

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

        Physics.SyncTransforms();

        Vector3 posOffset =
            part.transform.position -
            anchor.position;

        part.transform.position =
            target.position +
            posOffset;
    }

    // =========================================================
    // MOUSE WORLD POSITION
    // =========================================================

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

    // =========================================================
    // FIND ROOT DEVICE
    // =========================================================

    private InspectableItem GetRootMainBody(
        InspectableItem clickedItem
    )
    {
        if (clickedItem.isMainBody)
        {
            return clickedItem;
        }

        if (clickedItem.isSnapped &&
            clickedItem.transform.parent != null)
        {
            InspectableItem parentItem =
                clickedItem.transform.parent
                    .GetComponentInParent<InspectableItem>();

            if (parentItem != null &&
                parentItem.isMainBody)
            {
                return parentItem;
            }
        }

        return null;
    }

    // =========================================================
    // EXIT INSPECTION
    // =========================================================

    private void ExitInspectMode()
    {
        ResetCleaningStroke();

        if (draggingPart != null)
        {
            draggingPart.ResetState();
            draggingPart = null;
        }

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

    // =========================================================
    // FLIGHT ANIMATION
    // =========================================================

    private IEnumerator AnimateFlight(
        Transform targetObj,
        Vector3 targetPos,
        Quaternion targetRot,
        bool playPickupAudio
    )
    {
        isAnimatingFlight = true;

        float time = 0f;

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

    // =========================================================
    // SNAP BOUNCE
    // =========================================================

    private IEnumerator AnimateSnapBounce(
        InspectableItem part
    )
    {
        float time = 0f;
        float duration = 0.2f;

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
                sineArch *
                bounceStrength;

            part.transform.localScale =
                baseScale *
                scaleMultiplier;

            yield return null;
        }

        part.transform.localScale =
            baseScale;
    }

    // =========================================================
    // TRAY ANCHOR
    // =========================================================

    private Transform GetNearestEmptyTrayAnchor(
        Vector3 dropPosition
    )
    {
        if (partTrayAnchors == null ||
            partTrayAnchors.Length == 0)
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

                if (dist <
                    closestDistance)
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

    // =========================================================
    // EDITOR GIZMOS
    // =========================================================

#if UNITY_EDITOR

    private void OnDrawGizmos()
    {
        if (Application.isPlaying &&
            mainBody != null &&
            mainCamera != null &&
            !isPanningMainBody)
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