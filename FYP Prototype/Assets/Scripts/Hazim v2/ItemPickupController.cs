using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-10)]
public class ItemPickupController : MonoBehaviour
{
    [Header("Component References")]
    public WorkshopViewManager viewManager;
    public ItemHoverHandler hoverHandler;
    public Transform inspectionPoint;

    [Header("Transition Settings")]
    public float transitionDuration = 0.4f;

    [Header("Rotation Settings")]
    public float rotationSpeed = 5f;
    public float rotationDamping = 10f;

    [Header("Drag Settings")]
    public float dragHoldThreshold = 0.2f;
    public float dragSpeed = 15f;
    public bool isDraggingOnTable = false;
    private float mousePressTime = 0f;
    private bool clickedOnUIFlag = false;
    private Vector3 dragTargetPosition;
    private Plane tablePlane;

    [Header("Put Down Controls (Phase 10.1 - Fixes Bugs #2, #3, #4)")]
    [Tooltip("Dedicated key to put the held item back down on the table so misclicking screws or UI never drops it.")]
    public KeyCode putDownKey = KeyCode.Space;
    [Tooltip("Optional: If true, quickly tapping Right-Click (without dragging) also puts the item down.")]
    public bool allowRightClickTapToPutDown = false;
    private float rightClickPressTime = 0f;
    private float rightClickDragDistance = 0f;

    [Header("Table Boundary Limits")]
    public Collider tableCollider;

    [Header("State Tracking")]
    public bool isPickedUp = false;
    public bool isToolModeActive = false;
    private bool isTransitioning = false;
    private float transitionTimer = 0f;
    private Vector3 originalTablePosition;
    private Quaternion originalTableRotation;
    private Vector3 startPos;
    private Quaternion startRot;
    private Vector3 targetPos;
    private Quaternion targetRot;
    private bool isRotating = false;
    private Vector3 currentAngularVelocity = Vector3.zero;
    private Vector3 targetAngularVelocity = Vector3.zero;

    void Start()
    {
        originalTablePosition = transform.position;
        originalTableRotation = transform.rotation;
        tablePlane = new Plane(Vector3.up, originalTablePosition);
        if (hoverHandler == null) hoverHandler = GetComponent<ItemHoverHandler>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
    }

    public void UpdateBaseTablePosition(Vector3 newPos, Quaternion newRot)
    {
        originalTablePosition = newPos;
        originalTableRotation = newRot;
        tablePlane = new Plane(Vector3.up, originalTablePosition);
    }

    void Update()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode || isTransitioning)
            return;

        // PHASE 10.1: Dedicated Put-Down Key (e.g., Spacebar) while holding the item
        if (isPickedUp && Input.GetKeyDown(putDownKey))
        {
            TryPutDownItem();
            return;
        }

        // Check if the mouse pointer is currently hovering over any 2D UI element (Parts Bin, Clipboard, Buttons)
        bool isPointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetMouseButtonDown(0))
        {
            if (isPointerOverUI)
            {
                clickedOnUIFlag = true;
                return;
            }

            clickedOnUIFlag = false;
            mousePressTime = Time.time;
        }

        if (Input.GetMouseButton(0))
        {
            if (clickedOnUIFlag) return;

            if (!isPickedUp && hoverHandler != null && hoverHandler.IsHovered)
            {
                float holdDuration = Time.time - mousePressTime;
                if (holdDuration >= dragHoldThreshold && !isDraggingOnTable)
                {
                    isDraggingOnTable = true;
                    dragTargetPosition = transform.position;
                    Debug.Log("Table Drag Mode Activated!");
                }
            }
            if (isDraggingOnTable)
            {
                HandleTableDragging();
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            // If this click started on a UI button or ended over a UI button, ignore 3D table actions completely (Fixes Bug #3)
            if (clickedOnUIFlag || isPointerOverUI)
            {
                clickedOnUIFlag = false;
                isDraggingOnTable = false;
                return;
            }

            float holdDuration = Time.time - mousePressTime;
            if (isDraggingOnTable)
            {
                isDraggingOnTable = false;
                originalTablePosition = transform.position;
                Debug.Log("Table Drag Mode Ended. New origin point saved.");
            }
            else if (holdDuration < dragHoldThreshold)
            {
                // Pick up the item when clicking it on the table
                if (!isPickedUp && hoverHandler != null && hoverHandler.IsHovered)
                {
                    StartPickup();
                }
                // NOTE (Fixes Bugs #2 & #4): We intentionally no longer call StartPutDown() on background left-clicks!
                // This prevents edge-screw misses and GhostSocket collider disabling from ever dropping the item.
            }
        }

        if (isPickedUp && !isToolModeActive)
        {
            HandleRotationInput();
        }
    }

    void LateUpdate()
    {
        if (isTransitioning)
        {
            transitionTimer += Time.deltaTime;
            float t = Mathf.Clamp01(transitionTimer / transitionDuration);
            float smoothT = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(startPos, targetPos, smoothT);
            transform.rotation = Quaternion.Lerp(startRot, targetRot, smoothT);
            if (t >= 1f)
            {
                isTransitioning = false;
                Debug.Log(isPickedUp ? "Item fully picked up. (Press [Space] to put down)" : "Item fully put down.");
            }
        }
        else if (isPickedUp && !isTransitioning)
        {
            ApplyRotationDampening();
        }
    }

    /// <summary>
    /// Public method to safely put the item back on the table.
    /// Can be triggered by the Put-Down Key (Space) or a UI Button.
    /// </summary>
    public void TryPutDownItem()
    {
        if (!isPickedUp || isTransitioning) return;

        if (isToolModeActive)
        {
            Debug.Log("Cannot put item down while a Tool is active! Unequip the tool first.");
            return;
        }

        // Ensure rotation cursor lock is cleanly released if the player puts the item down mid-rotation
        if (isRotating)
        {
            isRotating = false;
            targetAngularVelocity = Vector3.zero;
            if (viewManager != null) viewManager.RefreshCursorState();
        }

        StartPutDown();
    }

    public void SetToolModeState(bool isActive)
    {
        isToolModeActive = isActive;
    }

    private void HandleTableDragging()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (tablePlane.Raycast(ray, out float enterDistance))
        {
            Vector3 hitPoint = ray.GetPoint(enterDistance);

            float clampedX = hitPoint.x;
            float clampedZ = hitPoint.z;
            if (tableCollider != null)
            {
                clampedX = Mathf.Clamp(hitPoint.x, tableCollider.bounds.min.x, tableCollider.bounds.max.x);
                clampedZ = Mathf.Clamp(hitPoint.z, tableCollider.bounds.min.z, tableCollider.bounds.max.z);
            }
            else
            {
                Debug.LogWarning("Table Collider is missing!");
            }
            dragTargetPosition = new Vector3(clampedX, originalTablePosition.y, clampedZ);
        }
        transform.position = Vector3.Lerp(transform.position, dragTargetPosition, Time.deltaTime * dragSpeed);
    }

    private void HandleRotationInput()
    {
        if (Input.GetMouseButtonDown(1))
        {
            // Ignore right-click orbit if clicking on a UI panel
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            isRotating = true;
            rightClickPressTime = Time.time;
            rightClickDragDistance = 0f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Input.GetMouseButtonUp(1) && isRotating)
        {
            isRotating = false;
            if (viewManager != null)
            {
                viewManager.RefreshCursorState();
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            // Optional convenience: Quick Right-Click tap (without dragging) puts the item down
            if (allowRightClickTapToPutDown &&
                (Time.time - rightClickPressTime) < 0.2f &&
                rightClickDragDistance < 0.5f)
            {
                TryPutDownItem();
                return;
            }
        }

        if (isRotating)
        {
            float mouseX = Input.GetAxisRaw("Mouse X");
            float mouseY = Input.GetAxisRaw("Mouse Y");
            rightClickDragDistance += Mathf.Abs(mouseX) + Mathf.Abs(mouseY);
            targetAngularVelocity = new Vector3(mouseY, -mouseX, 0f) * rotationSpeed;
        }
        else
        {
            targetAngularVelocity = Vector3.zero;
        }
    }

    private void ApplyRotationDampening()
    {
        currentAngularVelocity = Vector3.Lerp(currentAngularVelocity, targetAngularVelocity, Time.deltaTime * rotationDamping);
        if (currentAngularVelocity.sqrMagnitude < 0.001f)
        {
            currentAngularVelocity = Vector3.zero;
        }
        else
        {
            Transform camTransform = Camera.main.transform;
            transform.RotateAround(transform.position, camTransform.right, currentAngularVelocity.x * Time.deltaTime * 100f);
            transform.RotateAround(transform.position, camTransform.up, currentAngularVelocity.y * Time.deltaTime * 100f);
        }
    }

    private void StartPickup()
    {
        isPickedUp = true;
        isTransitioning = true;
        transitionTimer = 0f;
        if (viewManager != null) viewManager.isItemOnTable = false;
        if (hoverHandler != null)
        {
            hoverHandler.ForceClearHover();
            hoverHandler.enabled = false;
        }
        startPos = transform.position;
        startRot = transform.rotation;
        targetPos = inspectionPoint.position;
        targetRot = inspectionPoint.rotation;
        Debug.Log("Starting Pick Up Transition...");
    }

    private void StartPutDown()
    {
        isPickedUp = false;
        isTransitioning = true;
        transitionTimer = 0f;
        if (viewManager != null) viewManager.isItemOnTable = true;
        if (hoverHandler != null) hoverHandler.enabled = true;
        startPos = transform.position;
        startRot = transform.rotation;
        targetPos = originalTablePosition;
        targetRot = originalTableRotation;
        Debug.Log("Starting Put Down Transition...");
    }
}