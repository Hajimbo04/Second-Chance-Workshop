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
    public float detachPullThreshold = 10f; // Lowered to make pulling feel responsive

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
        // Safety lock: ensure we are using the Workbench camera, not Li Xuan's player camera
        if (mainCamera == null || mainCamera.name != "Inspect_Camera")
        {
            GameObject inspectCamObj = GameObject.Find("Inspect_Camera");
            if (inspectCamObj != null) mainCamera = inspectCamObj.GetComponent<Camera>();
        }
    }

    void Update()
    {
        // SAFETY GATE: If the player is currently inside a zoomed mini-game puzzle overlay,
        // do not run the normal chassis grabbing / rotation math passes!
        if (MinigameManager.Instance != null && MinigameManager.Instance.IsInMinigame) return;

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
            
            // UPGRADE: Use RaycastAll to pierce through padded hitboxes!
            RaycastHit[] hits = Physics.RaycastAll(ray);

            if (hits.Length > 0)
            {
                // Sort by distance so we process them front-to-back
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                // =========================================================================
                // SCREW & MINIGAME INTERCEPTION GATES (UPDATED)
                // =========================================================================
                // Only allow clicking screws or mini-game panels if the main console is already 
                // up on the workbench floating anchor position!
                if (mainBody != null)
                {
                    foreach (RaycastHit hit in hits)
                    {
                        // FIRST PRIORITY: Check if the player clicked an exterior chassis screw placeholder
                        if (hit.collider.TryGetComponent<ScrewComponent>(out ScrewComponent screw))
                        {
                            screw.InteractScrew();
                            return; // HARD STOP: Intercept input path completely
                        }

                        // SECOND PRIORITY: Check if the player clicked an internal sub-mesh puzzle panel
                        if (hit.collider.TryGetComponent<RepairMinigameTrigger>(out RepairMinigameTrigger puzzleZone))
                        {
                            puzzleZone.TriggerZoomedMinigame();
                            return; // HARD STOP: Hand execution over to the minigame manager state
                        }
                    }
                }
                // =========================================================================

                InspectableItem clickedItem = null;
                InspectableItem firstHitItem = null;

                foreach (RaycastHit hit in hits)
                {
                    InspectableItem item = hit.collider.GetComponentInParent<InspectableItem>();
                    if (item != null)
                    {
                        if (firstHitItem == null) firstHitItem = item;

                        // PIERCE THE FAT HITBOX: If we are in Inspect Mode, prioritize attached child parts
                        // over the main chassis so the console's padded floor-pickup hitbox doesn't swallow the click!
                        if (mainBody != null && item != mainBody && item.isSnapped && item.transform.IsChildOf(mainBody.transform))
                        {
                            clickedItem = item;
                            break;
                        }
                    }
                }

                // If no priority part was pierced, default to the first valid item we hit (usually the main console)
                if (clickedItem == null) clickedItem = firstHitItem;

                if (clickedItem != null)
                {
                    // GATE 1: IS THE CONSOLE ON THE TABLE?
                    if (mainBody == null)
                    {
                        InspectableItem rootAssembly = GetRootMainBody(clickedItem);

                        if (rootAssembly != null)
                        {
                            mainBody = rootAssembly;
                            mainBody.FreezePhysics();
                            
                            // De-parent from the table to rotate purely in world space
                            mainBody.transform.SetParent(null, true);
                            
                            // THE SKEW KILLER: Force the console to have a strictly uniform scale!
                            // By grabbing the max axis, we preserve its visual size but eliminate all 
                            // table-inherited squashing that causes the rotation skew.
                            float maxScale = Mathf.Max(mainBody.transform.localScale.x, mainBody.transform.localScale.y, mainBody.transform.localScale.z);
                            mainBody.transform.localScale = new Vector3(maxScale, maxScale, maxScale);

                            StartCoroutine(AnimateFlight(mainBody.transform, inspectCenterPoint.position, inspectCenterPoint.rotation, true));
                        }
                        return; // HARD STOP: Do not allow dragging child parts yet
                    }

                    // GATE 2: CONSOLE IS FLOATING
                    // Restored explicit isSnapped requirement to safely identify attached parts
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
                        // Allow grabbing loose parts that are laying on the tray
                        StartDraggingPart(clickedItem, mousePos);
                    }
                }
            }
        }

        // ---------------------------------------------------------
        // 2. HOLDING LEFT CLICK (Drag/Rotate)
        // ---------------------------------------------------------
        if (Mouse.current.leftButton.isPressed)
        {
            if (pendingDetachPart != null)
            {
                if (Vector2.Distance(mousePos, clickStartPosition) > detachPullThreshold)
                {
                    pendingDetachPart.isSnapped = false;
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
                    // SUCCESSFUL SNAP TO CONSOLE
                    draggingPart.isSnapped = true;
                    
                    // 1. Parent to socket FIRST
                    draggingPart.transform.SetParent(mainBody.snapTargetLocation, true);

                    // 2. Force local scale to perfect 1,1,1 to erase all shear mathematically
                    draggingPart.transform.localScale = Vector3.one;

                    // 3. Align it cleanly now that the scale is pure
                    AlignToAnchor(draggingPart, mainBody.snapTargetLocation);
                    
                    draggingPart.UpdateHomeTransform();
                    StartCoroutine(AnimateSnapBounce(draggingPart));

                    OnSnapEvent?.Invoke();
                    if (hint != null) Destroy(hint);
                }
                else
                {
                    // DROPPED TO TRAY OR DESK
                    Transform targetTray = GetNearestEmptyTrayAnchor(draggingPart.transform.position);

                    draggingPart.transform.SetParent(null, true);
                    
                    // Lock scale to the console's uniform scale so it never shrinks or grows!
                    if (mainBody != null) draggingPart.transform.localScale = mainBody.transform.localScale;
                    
                    draggingPart.isSnapped = false;

                    if (targetTray != null)
                    {
                        StartCoroutine(AnimateFlight(draggingPart.transform, targetTray.position, targetTray.rotation, false));
                    }
                    else
                    {
                        draggingPart.UnfreezePhysics();
                    }

                    OnFoleyEvent?.Invoke();
                    if (hint != null) hint.isTemporarilyMuted = false;
                }

                draggingPart = null;
                isMagneticPreviewActive = false;
            }
        }

        // ---------------------------------------------------------
        // 4. RIGHT CLICK
        // ---------------------------------------------------------
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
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

            if (mainBody != null)
            {
                ExitInspectMode();
                return;
            }
        }

        // ---------------------------------------------------------
        // 5. EXPLICIT EXIT
        // ---------------------------------------------------------
        if (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (mainBody != null) ExitInspectMode();
            if (GameLoopManager.Instance != null) GameLoopManager.Instance.ExitWorkbenchState();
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
        
        // Lock the dragged part's scale to match the console so it stays consistent!
        if (mainBody != null)
        {
            draggingPart.transform.localScale = mainBody.transform.localScale;
        }

        dragPlane = new Plane(-mainCamera.transform.forward, inspectCenterPoint.position);

        Ray ray = mainCamera.ScreenPointToRay(mousePos);
        if (dragPlane.Raycast(ray, out float distance))
        {
            dragOffset = draggingPart.transform.position - ray.GetPoint(distance);
        }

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

            if (mainBody != null && mainBody.snapTargetLocation != null)
            {
                Vector3 socketScreenPos = mainCamera.WorldToScreenPoint(mainBody.snapTargetLocation.position);
                float pixelDistance = Vector2.Distance(mousePos, new Vector2(socketScreenPos.x, socketScreenPos.y));

                if (!hasExitedSnapZone && pixelDistance > 80f)
                {
                    hasExitedSnapZone = true;
                }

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
            // Use world-space rotational offsets to prevent gap rotation issues
            Quaternion worldRotOffset = Quaternion.Inverse(part.transform.rotation) * anchor.rotation;
            part.transform.rotation = target.rotation * Quaternion.Inverse(worldRotOffset);
        }
        else 
        { 
            part.transform.rotation = target.rotation; 
        }

        // CRUCIAL: Force Unity to update the internal matrices before calculating position so gaps don't form!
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
        // Restored explicit isMainBody and isSnapped checks!
        if (clickedItem.isMainBody) return clickedItem;

        if (clickedItem.isSnapped && clickedItem.transform.parent != null)
        {
            InspectableItem parentItem = clickedItem.transform.parent.GetComponentInParent<InspectableItem>();
            if (parentItem != null && parentItem.isMainBody)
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

        // Send the main body back to the table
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
        // Use current local scale instead of OriginalScale to prevent inflation pops!
        Vector3 baseScale = part.transform.localScale;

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

    private Transform GetNearestEmptyTrayAnchor(Vector3 dropPosition)
    {
        if (partTrayAnchors == null || partTrayAnchors.Length == 0) return null;

        Transform bestAnchor = null;
        float closestDistance = Mathf.Infinity;

        foreach (Transform anchor in partTrayAnchors)
        {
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