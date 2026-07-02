using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections; // Required for Coroutines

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
    public float dragSmoothSpeed = 15f;         // Lower = heavier feeling dragging
    public float transitionDuration = 0.35f;    // How long flights to/from the table take
    public float bounceStrength = 0.15f;        // How much it 'pops' when attaching (15% larger)

    [Header("Audio Reference")]
    public ContextAudioManager audioManager;

    private Camera mainCamera;

    // State Tracking
    private InspectableItem mainBody;
    private InspectableItem draggingPart;
    private InspectableItem pendingDetachPart;

    private bool isRotatingMainBody = false;
    private bool isPanningMainBody = false;
    private bool isMagneticPreviewActive = false;
    private bool isAnimatingFlight = false; // Blocks input while objects are flying

    // Drag Math
    private Plane dragPlane;
    private Vector3 dragOffset;
    private float panZDepth;
    private Vector2 clickStartPosition;

    void Start()
    {
        mainCamera = Camera.main;
        if (audioManager == null) audioManager = FindAnyObjectByType<ContextAudioManager>();
    }

    void Update()
    {
        if (Mouse.current == null || isAnimatingFlight) return; // Freeze interactions during cinematic flights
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
                InspectableItem clickedItem = hit.collider.GetComponent<InspectableItem>();

                if (clickedItem != null)
                {
                    if (mainBody == null)
                    {
                        InspectableItem rootAssembly = GetRootMainBody(clickedItem);
                        if (rootAssembly != null)
                        {
                            mainBody = rootAssembly;
                            mainBody.FreezePhysics();
                            // JUICE: Smooth flight to the camera
                            StartCoroutine(AnimateFlight(mainBody.transform, inspectCenterPoint.position, inspectCenterPoint.rotation, true));
                        }
                        else if (!clickedItem.isMainBody)
                        {
                            StartDraggingPart(clickedItem, mousePos);
                        }
                    }
                    else
                    {
                        bool isAttachedPart = clickedItem.isSnapped && clickedItem.transform.IsChildOf(mainBody.transform);

                        if (clickedItem == mainBody || isAttachedPart)
                        {
                            if (isAttachedPart)
                            {
                                pendingDetachPart = clickedItem;
                                clickStartPosition = mousePos;
                            }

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
                            StartDraggingPart(clickedItem, mousePos);
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------
        // 2. LEFT CLICK HOLD
        // ---------------------------------------------------------
        if (Mouse.current.leftButton.isPressed)
        {
            if (pendingDetachPart != null)
            {
                if (Vector2.Distance(mousePos, clickStartPosition) > detachPullThreshold)
                {
                    pendingDetachPart.ResetState(); // Breaks bond cleanly
                    if (audioManager != null) audioManager.PlayRandomInteraction();
                    isPanningMainBody = false;
                    isRotatingMainBody = false;
                    StartDraggingPart(pendingDetachPart, mousePos);
                    pendingDetachPart = null;
                }
            }

            if (isPanningMainBody && mainBody != null && draggingPart == null)
            {
                // JUICE: Smooth rubber-band panning
                Vector3 targetPan = GetMouseWorldPos(mousePos, panZDepth) + dragOffset;
                mainBody.transform.position = Vector3.Lerp(mainBody.transform.position, targetPan, Time.deltaTime * dragSmoothSpeed);
            }
            else if (isRotatingMainBody && mainBody != null && draggingPart == null)
            {
                // Instant rotation feels better for precise 1:1 control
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
                // JUICE: Snap smoothly back to exact center
                StartCoroutine(AnimateFlight(mainBody.transform, inspectCenterPoint.position, mainBody.transform.rotation, false));
            }

            isRotatingMainBody = false;

            if (draggingPart != null)
            {
                if (isMagneticPreviewActive)
                {
                    draggingPart.isSnapped = true;
                    AlignToAnchor(draggingPart, mainBody.snapTargetLocation);
                    draggingPart.transform.SetParent(mainBody.snapTargetLocation, true);

                    // JUICE: The Tactile Snap Bounce
                    StartCoroutine(AnimateSnapBounce(draggingPart));
                    if (audioManager != null) audioManager.PlayRandomInteraction();
                }
                else
                {
                    // JUICE: Smooth flight back to its specific table spot
                    draggingPart.ResetState();
                    StartCoroutine(AnimateFlight(draggingPart.transform, draggingPart.OriginalPosition, draggingPart.OriginalRotation, false));
                    if (audioManager != null) audioManager.PlayRandomInteraction();
                }

                draggingPart = null;
                isMagneticPreviewActive = false;
            }
        }

        // ---------------------------------------------------------
        // 4. RIGHT CLICK (Exit)
        // ---------------------------------------------------------
        if (Mouse.current.rightButton.wasPressedThisFrame && mainBody != null)
        {
            ExitInspectMode();
        }
    }

    #region Drag & Math Helpers
    private void StartDraggingPart(InspectableItem part, Vector2 mousePos)
    {
        draggingPart = part;
        draggingPart.FreezePhysics();
        isMagneticPreviewActive = false;

        dragPlane = new Plane(-mainCamera.transform.forward, inspectCenterPoint.position);

        Ray ray = mainCamera.ScreenPointToRay(mousePos);
        if (dragPlane.Raycast(ray, out float distance))
        {
            dragOffset = draggingPart.transform.position - ray.GetPoint(distance);
        }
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
                Vector3 offsetFromRootToAnchor = partAnchor.position - draggingPart.transform.position;
                Vector3 predictedAnchorPosition = targetRootPosition + offsetFromRootToAnchor;

                float distToSnap = Vector3.Distance(predictedAnchorPosition, mainBody.snapTargetLocation.position);

                if (distToSnap <= snapThreshold)
                {
                    isMagneticPreviewActive = true;

                    // JUICE: Magnetic Vacuum! 
                    // Temporarily calculate where it SHOULD be, then Lerp towards it smoothly.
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

            // Normal Rubber-Band Dragging
            isMagneticPreviewActive = false;
            draggingPart.transform.position = Vector3.Lerp(draggingPart.transform.position, targetRootPosition, Time.deltaTime * dragSmoothSpeed);

            // Optional: Gently rotate the part to face the camera while dragged
            draggingPart.transform.rotation = Quaternion.Lerp(draggingPart.transform.rotation, inspectCenterPoint.rotation, Time.deltaTime * dragSmoothSpeed * 0.5f);
        }
    }

    private void AlignToAnchor(InspectableItem part, Transform target)
    {
        Transform anchor = part.GetAnchor();
        if (part.attachmentAnchor != null)
        {
            Quaternion rotOffset = Quaternion.Inverse(part.attachmentAnchor.localRotation);
            part.transform.rotation = target.rotation * rotOffset;
        }
        else { part.transform.rotation = target.rotation; }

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
        // Safely return all attached parts to the table alongside the main body
        InspectableItem[] attachedParts = mainBody.GetComponentsInChildren<InspectableItem>();
        foreach (var part in attachedParts)
        {
            if (part != mainBody) part.ResetState();
        }

        mainBody.ResetState();

        // JUICE: Smooth flight back to the table
        StartCoroutine(AnimateFlight(mainBody.transform, mainBody.OriginalPosition, mainBody.OriginalRotation, false));

        mainBody = null;
        pendingDetachPart = null;
        if (audioManager != null) audioManager.PlayRandomInteraction();
    }

    private void PlayAudio(bool success)
    {
        if (audioManager != null) audioManager.HandleInteraction(true, success);
    }
    #endregion

    #region Game Juice Animations (Coroutines)

    // Smoothly flies an object from Point A to Point B
    private IEnumerator AnimateFlight(Transform targetObj, Vector3 targetPos, Quaternion targetRot, bool playPickupAudio)
    {
        isAnimatingFlight = true;
        float time = 0;
        Vector3 startPos = targetObj.position;
        Quaternion startRot = targetObj.rotation;

        if (playPickupAudio) if (audioManager != null) audioManager.PlayRandomInteraction();

        while (time < 1f)
        {
            time += Time.deltaTime / transitionDuration;
            float curve = Mathf.SmoothStep(0f, 1f, time); // Adds an Ease-In / Ease-Out curve

            targetObj.position = Vector3.Lerp(startPos, targetPos, curve);
            targetObj.rotation = Quaternion.Lerp(startRot, targetRot, curve);
            yield return null;
        }

        targetObj.position = targetPos;
        targetObj.rotation = targetRot;
        isAnimatingFlight = false;
    }

    // Creates a satisfying physical "Pop" by rapidly scaling the object up and down
    private IEnumerator AnimateSnapBounce(InspectableItem part)
    {
        float time = 0;
        float duration = 0.2f;
        Vector3 baseScale = part.OriginalScale;

        while (time < 1f)
        {
            time += Time.deltaTime / duration;

            // Creates a perfect mathematical arch (0 -> 1 -> 0)
            float sineArch = Mathf.Sin(time * Mathf.PI);

            // Inflate scale based on the bounce strength
            float scaleMultiplier = 1.0f + (sineArch * bounceStrength);

            part.transform.localScale = baseScale * scaleMultiplier;
            yield return null;
        }

        part.transform.localScale = baseScale; // Ensure it locks back perfectly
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