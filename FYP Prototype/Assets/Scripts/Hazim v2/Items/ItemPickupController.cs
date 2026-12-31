using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-10)]
public class ItemPickupController : MonoBehaviour
{
    [Header("Job Identity")]
    [Tooltip("If true, this is a paying customer's item. If false, this is a Donor Husk for salvaging parts.")]
    public bool isCustomerItem = false;

    [Header("Component References")]
    public WorkshopViewManager viewManager;
    public ItemHoverHandler hoverHandler;
    public Transform inspectionPoint;

    [Header("Transition Settings")]
    public float transitionDuration = 0.4f;

    [Header("Rotation Settings")]
    public float rotationSpeed = 5f;
    public float rotationDamping = 10f;

    [Header("Zoom Settings")]
    [Tooltip("Sensitivity of the mouse scroll wheel when zooming the inspected item.")]
    public float zoomSensitivity = 1.2f;
    [Tooltip("Maximum distance the item can be pulled closer to the camera.")]
    public float maxZoomInDistance = 0.25f;
    [Tooltip("Maximum distance the item can be pushed away from the camera.")]
    public float maxZoomOutDistance = 0.15f;
    [Tooltip("Smoothing speed for the zoom position adjustment.")]
    public float zoomSmoothSpeed = 12f;

    [Header("Drag Settings")]
    public float dragHoldThreshold = 0.2f;
    public float dragSpeed = 15f;
    public bool isDraggingOnTable = false;
    private float mousePressTime = 0f;
    private bool clickedOnUIFlag = false;
    private Vector3 dragTargetPosition;
    private Plane tablePlane;

    [Header("Put Down Controls")]
    public KeyCode putDownKey = KeyCode.Space;
    [Tooltip("Allow left-clicking an empty spot on the workbench table to put down the inspected job/donor item.")]
    public bool allowLeftClickTableToPutDown = true;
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

    private float targetZoomOffset = 0f;
    private float currentZoomOffset = 0f;
    private Vector3 inspectionCenterLocal;

    void Start()
    {
        originalTablePosition = transform.position;
        originalTableRotation = transform.rotation;
        tablePlane = new Plane(Vector3.up, originalTablePosition);
        if (hoverHandler == null) hoverHandler = GetComponent<ItemHoverHandler>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
    }

    public Vector3 OriginalTablePosition => originalTablePosition;
    public Quaternion OriginalTableRotation => originalTableRotation;
    public bool IsTransitioning => isTransitioning;

    public void UpdateBaseTablePosition(Vector3 newPos, Quaternion newRot)
    {
        originalTablePosition = newPos;
        originalTableRotation = newRot;
        tablePlane = new Plane(Vector3.up, originalTablePosition);
    }

    public static bool IsAnyOtherItemInspected(ItemPickupController self)
    {
        ItemPickupController[] all = FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None);
        foreach (ItemPickupController p in all)
        {
            if (p != null && p != self && (p.isPickedUp || p.isTransitioning))
                return true;
        }
        return false;
    }

    void Update()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode || isTransitioning)
            return;

        if (WorkbenchTutorialDevice.Instance != null)
        {
            if (WorkbenchTutorialDevice.Instance.LastActionFrame == Time.frameCount)
            {
                isDraggingOnTable = false;
                return;
            }

            if (WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning)
            {
                isDraggingOnTable = false;
                if (!isPickedUp && !IsAnyOtherItemInspected(this) && Input.GetMouseButtonDown(0))
                {
                    bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                    bool pickedToolThisFrame = WorkbenchToolController.Instance != null &&
                                               WorkbenchToolController.Instance.LastToolPickedUpFrame == Time.frameCount;
                    if (!overUI && !pickedToolThisFrame && hoverHandler != null && hoverHandler.IsHovered)
                    {
                        WorkbenchTutorialDevice.Instance.Close();
                        StartPickup();
                    }
                }
                return;
            }
        }

        if (isPickedUp && Input.GetKeyDown(putDownKey))
        {
            if (WorkbenchToolController.Instance != null &&
                (WorkbenchToolController.Instance.HasHeldTool || WorkbenchToolController.Instance.LastToolPutDownFrame == Time.frameCount))
            {
                return;
            }
            TryPutDownItem();
            return;
        }

        if (!isPickedUp && IsAnyOtherItemInspected(this))
        {
            isDraggingOnTable = false;
            return;
        }

        bool isPointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Input.GetMouseButtonDown(0))
        {
            if (isPointerOverUI || (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.LastToolPickedUpFrame == Time.frameCount))
            {
                clickedOnUIFlag = true;
                return;
            }
            if (isPickedUp && allowLeftClickTableToPutDown && TryPutDownFromEmptyTableClick())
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
                }
            }
            if (isDraggingOnTable)
            {
                HandleTableDragging();
            }
        }
        if (Input.GetMouseButtonUp(0))
        {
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
            }
            else if (holdDuration < dragHoldThreshold)
            {
                if (!isPickedUp && hoverHandler != null && hoverHandler.IsHovered)
                {
                    StartPickup();
                }
            }
        }
        bool allowRotateWithPhysicalTool = WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HasHeldTool;
        if (isPickedUp && (!isToolModeActive || allowRotateWithPhysicalTool))
        {
            HandleRotationInput();
        }

        if (isPickedUp && !isTransitioning)
        {
            HandleZoomInput(isPointerOverUI);
        }
    }

    private void HandleZoomInput(bool isPointerOverUI)
    {
        if (isPointerOverUI) return;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
        {
            targetZoomOffset += scroll * zoomSensitivity;
            targetZoomOffset = Mathf.Clamp(targetZoomOffset, -maxZoomOutDistance, maxZoomInDistance);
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
            ApplyZoomSmoothing();
        }
    }

    private void ApplyZoomSmoothing()
    {
        if (Mathf.Abs(currentZoomOffset - targetZoomOffset) > 0.0001f)
        {
            float prevOffset = currentZoomOffset;
            currentZoomOffset = Mathf.Lerp(currentZoomOffset, targetZoomOffset, Time.deltaTime * zoomSmoothSpeed);
            float deltaOffset = currentZoomOffset - prevOffset;

            Transform camTransform = Camera.main != null ? Camera.main.transform : (viewManager != null && viewManager.workbenchCamera != null ? viewManager.workbenchCamera.transform : null);
            if (camTransform != null)
            {
                Vector3 zoomDirection = -camTransform.forward;
                transform.position += zoomDirection * deltaOffset;
            }
        }
    }

    private bool TryPutDownFromEmptyTableClick()
    {
        if (!isPickedUp || isTransitioning || isToolModeActive) return false;

        if (WorkbenchToolController.Instance != null &&
            (WorkbenchToolController.Instance.HasHeldTool ||
             WorkbenchToolController.Instance.LastToolPickedUpFrame == Time.frameCount ||
             WorkbenchToolController.Instance.LastToolPutDownFrame == Time.frameCount))
        {
            return false;
        }

        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis != null && dis.IsHoldingBolt) return false;

        ReassemblyController reassembly = GetComponent<ReassemblyController>();
        if (reassembly != null && (reassembly.IsHoldingPart || reassembly.LastActionFrame == Time.frameCount))
            return false;

        Camera cam = (viewManager != null && viewManager.workbenchCamera != null && viewManager.workbenchCamera.isActiveAndEnabled)
            ? viewManager.workbenchCamera
            : Camera.main;
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (hits == null || hits.Length == 0) return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        DisassemblyController[] allDisassemblers = FindObjectsByType<DisassemblyController>(FindObjectsSortMode.None);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            Transform t = hit.collider.transform;

            if (t.GetComponentInParent<ItemPickupController>() != null) return false;
            if (t.GetComponentInParent<WorkbenchPhysicalTool>() != null) return false;
            if (t.GetComponentInParent<WorkbenchTutorialDevice>() != null) return false;
            if (t.GetComponentInParent<PhysicalReplacementPart>() != null) return false;
            if (t.GetComponentInParent<DiegeticInventoryDrawer>() != null) return false;
            if (t.CompareTag("Bolt") || t.CompareTag("BrokenPart") || t.CompareTag("GhostSocket")) return false;

            for (int i = 0; i < allDisassemblers.Length; i++)
            {
                DisassemblyController dc = allDisassemblers[i];
                if (dc != null && dc.accessCoverMesh != null &&
                    (t.gameObject == dc.accessCoverMesh || t.IsChildOf(dc.accessCoverMesh.transform)))
                {
                    return false;
                }
            }

            if (tableCollider != null && hit.collider == tableCollider)
            {
                TryPutDownItem();
                return true;
            }
        }

        return false;
    }

    public void TryPutDownItem()
    {
        if (!isPickedUp || isTransitioning) return;
        if (isToolModeActive)
        {
            Debug.Log("Cannot put item down while a Tool is active! Unequip the tool first.");
            return;
        }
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
            dragTargetPosition = new Vector3(clampedX, originalTablePosition.y, clampedZ);
        }
        transform.position = Vector3.Lerp(transform.position, dragTargetPosition, Time.deltaTime * dragSpeed);
    }

    private void HandleRotationInput()
    {
        if (Input.GetMouseButtonDown(1))
        {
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
            Transform camTransform = Camera.main != null ? Camera.main.transform : (viewManager != null && viewManager.workbenchCamera != null ? viewManager.workbenchCamera.transform : null);
            if (camTransform == null) return;
            Vector3 rotationCenter = transform.TransformPoint(inspectionCenterLocal);
            transform.RotateAround(rotationCenter, camTransform.right, currentAngularVelocity.x * Time.deltaTime * 100f);
            transform.RotateAround(rotationCenter, camTransform.up, currentAngularVelocity.y * Time.deltaTime * 100f);
        }
    }

    private Vector3 GetLocalBoundsCenter()
    {
        Bounds combinedBounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

            Bounds bounds = renderer.localBounds;
            Matrix4x4 toLocal = transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 signs = new Vector3((corner & 1) == 0 ? -1 : 1,
                    (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                Vector3 point = toLocal.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, signs));
                if (!hasBounds) { combinedBounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                else combinedBounds.Encapsulate(point);
            }
        }
        if (hasBounds) return combinedBounds.center;

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            if (!hasBounds) { combinedBounds = col.bounds; hasBounds = true; }
            else combinedBounds.Encapsulate(col.bounds);
        }
        return hasBounds ? transform.InverseTransformPoint(combinedBounds.center) : Vector3.zero;
    }

    private void StartPickup()
    {
        isPickedUp = true;
        isTransitioning = true;
        transitionTimer = 0f;
        targetZoomOffset = 0f;
        currentZoomOffset = 0f;
        if (viewManager != null) viewManager.isItemOnTable = false;
        if (hoverHandler != null)
        {
            hoverHandler.ForceClearHover();
            hoverHandler.enabled = false;
        }

        ItemStateManager stateMgr = GetComponent<ItemStateManager>();
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null)
        {
            if (tm.isToolModeActive && !tm.isUsingPhysical3DTool) tm.UnequipTool();
            tm.itemController = this;
            tm.stateManager = stateMgr;
            isToolModeActive = tm.isToolModeActive;
        }

        PartsBinUIController partsUI = FindFirstObjectByType<PartsBinUIController>();
        if (partsUI != null)
        {
            partsUI.stateManager = stateMgr;
            if (!isCustomerItem) partsUI.CloseAndReset();
        }

        startPos = transform.position;
        startRot = transform.rotation;
        targetRot = inspectionPoint.rotation;
        inspectionCenterLocal = GetLocalBoundsCenter();
        Vector3 scaledCenter = Quaternion.Inverse(startRot) * transform.TransformVector(inspectionCenterLocal);
        targetPos = inspectionPoint.position - targetRot * scaledCenter;
        Debug.Log("Starting Pick Up Transition...");
    }

    private void StartPutDown()
    {
        isPickedUp = false;
        isTransitioning = true;
        transitionTimer = 0f;
        targetZoomOffset = 0f;
        currentZoomOffset = 0f;
        if (viewManager != null) viewManager.isItemOnTable = true;
        if (hoverHandler != null) hoverHandler.enabled = true;
        startPos = transform.position;
        startRot = transform.rotation;
        targetPos = originalTablePosition;
        targetRot = originalTableRotation;
        Debug.Log("Starting Put Down Transition...");
    }
}
