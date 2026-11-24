using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>One held electric part, E pickup/install and Q drop. No inventory UI required.</summary>
[DisallowMultipleComponent]
public class ElectricBoxInteractor : MonoBehaviour
{
    public Camera interactionCamera;
    [Tooltip("Player hierarchy to ignore during pickup/socket raycasts. Auto-found from FirstPersonController.")]
    public Transform playerRoot;
    private RaycastHit[] interactionHits = new RaycastHit[16];
    public WorkshopViewManager viewManager;
    public PlayerCarryController applianceCarry;
    public ToolHandStack toolHand;
    public KeyCode interactKey = KeyCode.E;
    public bool logBlockedPickupAttempts = true;
    public KeyCode dropKey = KeyCode.Q;
    [Min(0.1f)] public float interactionDistance = 3f;
    public LayerMask interactionLayers = Physics.DefaultRaycastLayers;
    public bool highlightEmptySockets = false;
    [Tooltip("Keep the matching socket outlined while holding its part, even when not aiming at it.")]
    public bool highlightHeldPartLocation = true;
    private string guidanceId;
    private readonly System.Collections.Generic.List<ElectricBoxSocket> guidedSockets =
        new System.Collections.Generic.List<ElectricBoxSocket>();
    [Header("Electric Box Close-up")]
    public bool enterCloseupWhenLookingAtBox = true;
    public KeyCode enterViewKey = KeyCode.E;
    [Min(0.1f)] public float closeupInteractionDistance = 5f;
    private ElectricBoxCloseupView currentView;
    public ElectricBoxPartPickup HeldPart { get; private set; }
    public string CurrentPrompt { get; private set; } = "";
    private ElectricBoxSocket hoveredSocket;

    private void Start()
    {
        if (interactionCamera == null) interactionCamera = Camera.main;
        if (playerRoot == null)
        {
            FirstPersonController controller = FindFirstObjectByType<FirstPersonController>();
            if (controller != null) playerRoot = controller.transform;
        }
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (applianceCarry == null) applianceCarry = FindFirstObjectByType<PlayerCarryController>();
        if (toolHand == null) toolHand = ToolHandStack.Instance;
    }
    private void Update()
    {
        CurrentPrompt = "";
        RefreshHeldPartGuidance();
        UpdateHeldPartPosition();
        var timer = ShiftTimerManager.Instance;
        if (Time.timeScale <= 0f)
        { ClearHover(); ReportBlockedPickup("Game is paused (Time Scale is zero)."); return; }
        if (timer != null && timer.CurrentState != ShiftTimerManager.ShiftState.Active && timer.CurrentState != ShiftTimerManager.ShiftState.NotStarted)
        { ClearHover(); ReportBlockedPickup($"Shift state is {timer.CurrentState}. Retry/start the shift before picking up parts."); return; }
        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
        { ClearHover(); ReportBlockedPickup("Exit the normal workbench/computer mode before collecting loose parts."); return; }
        bool inCloseup = currentView != null && currentView.IsActive;
        Camera activeCamera = inCloseup ? currentView.closeupCamera : interactionCamera;
        if (activeCamera == null || !activeCamera.isActiveAndEnabled) { ClearHover(); ReportBlockedPickup("Interaction Camera is missing or inactive. Assign the normal player Camera."); return; }
        if (inCloseup && currentView.IsTransitioning) { ClearHover(); return; }
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected.GetComponent<TMPro.TMP_InputField>() != null || selected.GetComponent<UnityEngine.UI.InputField>() != null) { ClearHover(); return; }
        }
        if (inCloseup && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) { ClearHover(); return; }
        Ray ray = inCloseup ? activeCamera.ScreenPointToRay(Input.mousePosition)
            : activeCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        bool hitSomething = RaycastIgnoringPlayer(ray, inCloseup ? closeupInteractionDistance : interactionDistance, out RaycastHit hit);
        if (!inCloseup && enterCloseupWhenLookingAtBox && hitSomething)
        {
            ElectricBoxCloseupView targetView = hit.collider.GetComponentInParent<ElectricBoxCloseupView>();
            if (targetView != null)
            {
                CurrentPrompt = $"Press [{enterViewKey}] to Inspect";
                if (Input.GetKeyDown(enterViewKey))
                {
                    if ((applianceCarry != null && applianceCarry.isCarrying) || (toolHand != null && !toolHand.IsEmpty))
                        Debug.Log("[Electric Box View] Put down other held tools/appliances first.", this);
                    else if (targetView.EnterView(interactionCamera, viewManager)) currentView = targetView;
                    ClearHover();
                    return;
                }
            }
        }
        ElectricBoxPartPickup pickup = hitSomething ? hit.collider.GetComponentInParent<ElectricBoxPartPickup>() : null;
        ElectricBoxSocket nextSocket = hitSomething ? hit.collider.GetComponentInParent<ElectricBoxSocket>() : null;
        if (nextSocket != hoveredSocket)
        {
            ClearHover();
            hoveredSocket = nextSocket;
        }
        if (hoveredSocket != null)
        {
            bool matches = HeldPart != null && hoveredSocket.Assembly != null && hoveredSocket.Assembly.CanInstall(hoveredSocket, HeldPart.partId);
            hoveredSocket.SetHighlight(matches || (highlightEmptySockets && HeldPart == null));
            if (matches) CurrentPrompt = $"Press [{interactKey}] to Install {HeldPart.displayName}";
        }
        else if (pickup != null && HeldPart == null)
        {
            CurrentPrompt = $"Press [{interactKey}] to Pick Up {pickup.displayName}";
        }
        if (!inCloseup && Input.GetKeyDown(dropKey) && HeldPart != null) { DropHeldPart(); return; }
        if (!Input.GetKeyDown(interactKey)) return;
        if ((applianceCarry != null && applianceCarry.isCarrying) || (toolHand != null && !toolHand.IsEmpty))
        {
            if (pickup != null || hoveredSocket != null) Debug.Log("[Electric Box] Put down your other held tools/appliance first.", this);
            return;
        }
        if (hoveredSocket != null) InstallHeldPart();
        else if (pickup != null) PickUp(pickup);
        else ReportBlockedPickup(hitSomething
            ? $"Ray hit '{hit.collider.name}', but no PCComponentPickup/ElectricBoxPartPickup exists on it or its parents. Check the spawned pickup prefab, collider and any blocking locker collider."
            : $"Ray missed. Aim at the part with the centre crosshair within {interactionDistance} metres. Check Collider (non-trigger) and Interaction Layers.");
    }
    private void ReportBlockedPickup(string reason)
    {
        if (logBlockedPickupAttempts && Input.GetKeyDown(interactKey))
            Debug.LogWarning($"[Assembly Pickup] {reason}", this);
    }
    private bool RaycastIgnoringPlayer(Ray ray, float distance, out RaycastHit nearest)
    {
        int count;
        // Grow only when saturated so a player collider cannot hide a valid hit beyond a full buffer.
        while (true)
        {
            count = Physics.RaycastNonAlloc(ray, interactionHits, distance, interactionLayers, QueryTriggerInteraction.Ignore);
            if (count < interactionHits.Length) break;
            System.Array.Resize(ref interactionHits, interactionHits.Length * 2);
        }
        nearest = default;
        float closest = float.PositiveInfinity;
        Transform ignored = currentView != null && currentView.IsActive && currentView.playerRoot != null
            ? currentView.playerRoot : playerRoot;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = interactionHits[i];
            if (candidate.collider == null) continue;
            Transform target = candidate.collider.transform;
            if (ignored != null && (target == ignored || target.IsChildOf(ignored))) continue;
            if (candidate.distance >= closest) continue;
            closest = candidate.distance;
            nearest = candidate;
        }
        return !float.IsPositiveInfinity(closest);
    }
    private void PickUp(ElectricBoxPartPickup part)
    {
        if (HeldPart != null) { Debug.Log("[Electric Box] Already holding a part. Install it or press the drop key.", this); return; }
        HeldPart = part;
        // A locker reroll must not delete a component already picked up.
        part.transform.SetParent(null, true);
        SetPartPhysicsAndColliders(part, false);
        part.gameObject.SetActive(true);
        Debug.Log($"[Electric Box] Picked up {part.displayName} ({part.partId}). Look at its socket and press {interactKey} to install. Press {dropKey} to drop.", this);
    }
    private void InstallHeldPart()
    {
        if (HeldPart == null) { Debug.Log($"[Electric Box] This socket needs {hoveredSocket.PartId}.", this); return; }
        if (hoveredSocket.Assembly == null || !hoveredSocket.Assembly.CanInstall(hoveredSocket, HeldPart.partId))
        { Debug.Log($"[Electric Box] Wrong part: holding {HeldPart.partId}, socket needs {hoveredSocket.PartId}.", this); return; }
        ElectricBoxPartPickup consumed = HeldPart;
        HeldPart = null;
        if (hoveredSocket.Assembly.TryInstall(hoveredSocket, consumed.partId)) Destroy(consumed.gameObject);
        else HeldPart = consumed;
        ClearHover();
    }
    public void DropHeldPart()
    {
        if (HeldPart == null || interactionCamera == null) return;
        var part = HeldPart;
        HeldPart = null;
        Vector3 target = interactionCamera.transform.position + interactionCamera.transform.forward * 0.7f;
        // Avoid placing the pivot through a nearby wall.
        if (Physics.Linecast(interactionCamera.transform.position, target, out RaycastHit obstacle, interactionLayers, QueryTriggerInteraction.Ignore))
            target = obstacle.point - interactionCamera.transform.forward * 0.1f;
        part.transform.position = target;
        SetPartPhysicsAndColliders(part, true);
        part.gameObject.SetActive(true);
        Debug.Log($"[Electric Box] Dropped {part.partId}.", this);
    }
    private void UpdateHeldPartPosition()
    {
        if (HeldPart == null || toolHand == null || toolHand.handAnchor == null) return;
        float t = Time.deltaTime * toolHand.carrySmoothSpeed;
        HeldPart.transform.position = Vector3.Lerp(HeldPart.transform.position, toolHand.handAnchor.position, t);
        HeldPart.transform.rotation = Quaternion.Slerp(HeldPart.transform.rotation, toolHand.handAnchor.rotation, t);
    }
    private static void SetPartPhysicsAndColliders(ElectricBoxPartPickup part, bool enabled)
    {
        foreach (Collider col in part.GetComponentsInChildren<Collider>(true))
            col.enabled = enabled;
        foreach (Rigidbody rb in part.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = !enabled;
            rb.detectCollisions = enabled;
        }
    }
    private void RefreshHeldPartGuidance()
    {
        string id = highlightHeldPartLocation && HeldPart != null ? HeldPart.partId : null;
        if (string.Equals(id, guidanceId, System.StringComparison.Ordinal)) return;
        ClearHeldPartGuidance();
        guidanceId = id;
        if (string.IsNullOrEmpty(id)) return;
        // Resolve targets only when the held identity changes, not every frame.
        foreach (ElectricBoxSocket socket in FindObjectsByType<ElectricBoxSocket>(FindObjectsSortMode.None))
        {
            if (socket.Assembly == null || !socket.Assembly.CanInstall(socket, id)) continue;
            socket.SetHeldPartGuidance(true);
            guidedSockets.Add(socket);
        }
    }
    private void ClearHeldPartGuidance()
    {
        foreach (ElectricBoxSocket socket in guidedSockets)
            if (socket != null) socket.SetHeldPartGuidance(false);
        guidedSockets.Clear();
        guidanceId = null;
    }
    private void ClearHover()
    {
        if (hoveredSocket != null) hoveredSocket.SetHighlight(false);
        hoveredSocket = null;
    }
    private void OnDisable() { ClearHeldPartGuidance(); ClearHover(); if (currentView != null) currentView.ExitView(); }
    private void OnDestroy()
    {
        // Avoid leaving a permanently hidden collectible when this interactor is removed.
        if (HeldPart != null) HeldPart.gameObject.SetActive(true);
    }
}