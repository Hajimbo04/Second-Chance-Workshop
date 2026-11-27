using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Configurable outside pickup, view entry/exit, part installation and drop. No inventory UI required.</summary>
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
    [Header("Part Controls")]
    [Tooltip("Pick up loose parts outside repair view.")]
    public KeyCode interactKey = KeyCode.E;
    public KeyCode installKey = KeyCode.Mouse0;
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
    [Tooltip("In PC close-up, target a matching socket through overlapping internal part/ghost colliders. World walls still block the ray.")]
    public bool prioritizeMatchingPCSocket = true;
    [Tooltip("Small mouse targeting allowance for thin PC sockets such as RAM.")]
    [Range(0f, 50f)] public float pcSocketAssistPixels = 20f;
    private ElectricBoxCloseupView currentView;
    public ElectricBoxPartPickup HeldPart { get; private set; }
    [Tooltip("Matching components carried together, e.g. two RAM sticks. Other types must be installed or dropped first.")]
    [Range(2, 16)] public int maxMatchingHeldParts = 4;
    private readonly System.Collections.Generic.List<ElectricBoxPartPickup> additionalHeldParts =
        new System.Collections.Generic.List<ElectricBoxPartPickup>();
    public int HeldCount
    {
        get
        {
            int count = HeldPart != null ? 1 : 0;
            foreach (var part in additionalHeldParts) if (part != null) count++;
            return count;
        }
    }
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
        // Ignore the key that just changed view, regardless of component Update order.
        if (currentView != null && currentView.LastViewChangeFrame == Time.frameCount) { ClearHover(); return; }
        bool inCloseup = currentView != null && currentView.IsActive;
        if (inCloseup)
        {
            CurrentPrompt = $"Press [{currentView.exitKey}] to Exit View";
            // The view component owns this key. It must never also install a part.
            if (Input.GetKeyDown(currentView.exitKey)) { ClearHover(); return; }
        }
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
            RepairViewEntryCollider entry = hit.collider.GetComponent<RepairViewEntryCollider>();
            ElectricBoxCloseupView targetView = entry != null ? entry.TargetView :
                hit.collider.GetComponentInParent<ElectricBoxCloseupView>();
            if (targetView != null && targetView.isActiveAndEnabled)
            {
                CurrentPrompt = $"Press [{enterViewKey}] to Enter Repair View";
                if (Input.GetKeyDown(enterViewKey))
                {
                    if ((applianceCarry != null && applianceCarry.isCarrying) || (toolHand != null && !toolHand.IsEmpty))
                        Debug.Log("[Electric Box View] Put down other held tools/appliances first.", this);
                    else if (targetView.EnterView(interactionCamera, viewManager)) currentView = targetView;
                    ClearHover();
                    return;
                }
                ClearHover();
                return;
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
            if (matches)
            {
                string blocked = hoveredSocket.Assembly.GetInstallBlockReason(hoveredSocket, HeldPart.partId, HeldCount);
                CurrentPrompt = blocked ?? $"Press [{ControlLabel(installKey)}] to Install {HeldPart.displayName} ({HeldCount} held)";
            }
            else CurrentPrompt = $"Socket needs {hoveredSocket.PartId}";
        }
        else if (!inCloseup && pickup != null)
        {
            CurrentPrompt = $"Press [{ControlLabel(interactKey)}] to Pick Up {pickup.displayName}";
        }
        if (!inCloseup && Input.GetKeyDown(dropKey) && HeldPart != null) { DropHeldPart(); return; }
        if (inCloseup && !CurrentPrompt.Contains("Exit View"))
            CurrentPrompt += $"\nPress [{currentView.exitKey}] to Exit View";
        // In close-up only installation is available; E remains exclusively view exit.
        if (inCloseup && hoveredSocket == null) return;
        KeyCode actionKey = hoveredSocket != null ? installKey : interactKey;
        bool actionPressed = Input.GetKeyDown(actionKey);
        if (!actionPressed) return;
        if ((applianceCarry != null && applianceCarry.isCarrying) || (toolHand != null && !toolHand.IsEmpty))
        {
            if (pickup != null || hoveredSocket != null) Debug.Log("[Electric Box] Put down your other held tools/appliance first.", this);
            return;
        }
        if (hoveredSocket != null) InstallHeldPart();
        else if (!inCloseup && pickup != null) PickUp(pickup);
        else ReportBlockedPickup(hitSomething
            ? $"Ray hit '{hit.collider.name}', but no PCComponentPickup/ElectricBoxPartPickup exists on it or its parents. Check the spawned pickup prefab, collider and any blocking locker collider."
            : $"Ray missed. Aim at the part with the centre crosshair within {interactionDistance} metres. Check Collider (non-trigger) and Interaction Layers.");
    }
    private static string ControlLabel(KeyCode key)
    {
        switch (key)
        {
            case KeyCode.Mouse0: return "Left Click";
            case KeyCode.Mouse1: return "Right Click";
            case KeyCode.Mouse2: return "Middle Click";
            default: return key.ToString();
        }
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
            count = Physics.RaycastNonAlloc(ray, interactionHits, distance, interactionLayers, QueryTriggerInteraction.Collide);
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
            var entry = candidate.collider.GetComponent<RepairViewEntryCollider>();
            if (entry != null)
            {
                // The broad entry volume must never intercept installation rays.
                if (!enterCloseupWhenLookingAtBox || (currentView != null && currentView.IsActive) ||
                    !entry.isActiveAndEnabled || entry.TargetView == null || !entry.TargetView.isActiveAndEnabled) continue;
            }
            else if (candidate.collider.isTrigger) continue;
            Transform target = candidate.collider.transform;
            if (ignored != null && (target == ignored || target.IsChildOf(ignored))) continue;
            if (candidate.distance >= closest) continue;
            closest = candidate.distance;
            nearest = candidate;
        }
        PCAssemblyController pc = currentView != null && currentView.IsActive
            ? currentView.GetComponent<PCAssemblyController>() : null;
        if (prioritizeMatchingPCSocket && pc != null && HeldPart != null)
        {
            float worldBlocker = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = interactionHits[i];
                if (candidate.collider == null || candidate.collider.isTrigger) continue;
                Transform target = candidate.collider.transform;
                if (ignored != null && (target == ignored || target.IsChildOf(ignored))) continue;
                if (target == pc.transform || target.IsChildOf(pc.transform)) continue;
                worldBlocker = Mathf.Min(worldBlocker, candidate.distance);
            }
            float bestDistance = float.PositiveInfinity;
            bool foundSocket = false;
            for (int i = 0; i < count; i++)
            {
                var candidate = interactionHits[i];
                if (candidate.collider == null || candidate.collider.isTrigger || candidate.distance >= worldBlocker || candidate.distance >= bestDistance) continue;
                var socket = candidate.collider.GetComponentInParent<ElectricBoxSocket>();
                if (socket == null || socket.Assembly != pc || !pc.CanInstall(socket, HeldPart.partId)) continue;
                nearest = candidate;
                bestDistance = candidate.distance;
                foundSocket = true;
            }
            if (foundSocket) return true;
            // Thin meshes can be difficult to hit exactly. Assist only around a matching
            // socket in this PC, never across world geometry or into another assembly.
            float bestPixels = Mathf.Max(0f, pcSocketAssistPixels);
            foreach (var slot in pc.requiredParts)
            {
                if (!pc.CanInstall(slot.socket, HeldPart.partId) || !slot.socket.gameObject.activeInHierarchy) continue;
                Collider collider = slot.socket.GetComponent<Collider>();
                if (collider == null || !collider.enabled || collider.isTrigger) continue;
                Vector3 point = collider.bounds.center;
                float pointDistance = Vector3.Distance(ray.origin, point);
                if (pointDistance > distance || pointDistance >= worldBlocker) continue;
                Vector3 screen = currentView.closeupCamera.WorldToScreenPoint(point);
                if (screen.z <= 0) continue;
                float pixels = Vector2.Distance(new Vector2(screen.x, screen.y), Input.mousePosition);
                if (pixels >= bestPixels) continue;
                bestPixels = pixels;
                // RaycastHit's collider cannot be assigned. Aim a second ray directly at
                // the socket collider to obtain the real hit used by existing input code.
                Ray assisted = new Ray(ray.origin, (point - ray.origin).normalized);
                if (collider.Raycast(assisted, out RaycastHit socketHit, distance))
                { nearest = socketHit; foundSocket = true; }
            }
            if (foundSocket) return true;
        }        return !float.IsPositiveInfinity(closest);
    }
    private bool CanCarryPart(string id)
    {
        if (HeldPart != null && !string.Equals(HeldPart.partId, id, System.StringComparison.Ordinal))
        { Debug.Log("[Assembly Pickup] Install or drop the current component before collecting a different type.", this); return false; }
        if (HeldCount >= Mathf.Clamp(maxMatchingHeldParts, 2, 16))
        { Debug.Log("[Assembly Pickup] Matching-component carry capacity reached.", this); return false; }
        return true;
    }
    private void PickUp(ElectricBoxPartPickup part)
    {
        if (part == null || !CanCarryPart(part.partId)) return;
        bool extra = HeldPart != null;
        part.transform.SetParent(null, true);
        SetPartPhysicsAndColliders(part, false);
        if (extra) additionalHeldParts.Add(part);
        else HeldPart = part;
        part.gameObject.SetActive(!extra);
        ClearHeldPartGuidance();
        Debug.Log($"[Assembly Pickup] Picked up {part.displayName} ({part.partId}); {HeldCount} matching components held. Each component can be installed individually.", this);
    }
    private void PromoteNextHeldPart()
    {
        HeldPart = null;
        while (additionalHeldParts.Count > 0)
        {
            int index = additionalHeldParts.Count - 1;
            ElectricBoxPartPickup next = additionalHeldParts[index];
            additionalHeldParts.RemoveAt(index);
            if (next == null) continue;
            HeldPart = next;
            next.gameObject.SetActive(true);
            SetPartPhysicsAndColliders(next, false);
            break;
        }
        ClearHeldPartGuidance();
    }    private void InstallHeldPart()
    {
        if (HeldPart == null) { Debug.Log($"[Assembly] This socket needs {hoveredSocket.PartId}.", this); return; }
        if (hoveredSocket.Assembly == null) { Debug.LogWarning("[Assembly] Socket is not bound. Check Required Parts on the PC assembly.", this); return; }
        string blocked = hoveredSocket.Assembly.GetInstallBlockReason(hoveredSocket, HeldPart.partId, HeldCount);
        if (blocked != null)
        {
            CurrentPrompt = blocked;
            var bridge = HeldPart.GetComponent<PCComponentPickupAudioBridge>();
            if (bridge != null) bridge.PlayInstallBlocked();
            Debug.Log($"[Assembly] {blocked}", this);
            return;
        }
        ElectricBoxPartPickup consumed = HeldPart;
        if (hoveredSocket.Assembly.TryInstall(hoveredSocket, consumed.partId, HeldCount))
        {
            PromoteNextHeldPart();
            Destroy(consumed.gameObject);
        }
        ClearHover();
    }    public void DropHeldPart()
    {
        if (HeldPart == null || interactionCamera == null) return;
        var part = HeldPart;
        PromoteNextHeldPart();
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
        if (HeldPart != null) { SetPartPhysicsAndColliders(HeldPart, true); HeldPart.gameObject.SetActive(true); }
        foreach (var part in additionalHeldParts)
            if (part != null) { SetPartPhysicsAndColliders(part, true); part.gameObject.SetActive(true); }
    }
}