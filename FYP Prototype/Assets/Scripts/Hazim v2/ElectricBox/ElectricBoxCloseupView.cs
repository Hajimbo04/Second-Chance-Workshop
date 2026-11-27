using System.Collections.Generic;
using UnityEngine;

/// <summary>Attach to the electric-box root. Borrows a camera for repair, then restores its state.</summary>
[DisallowMultipleComponent]
public class ElectricBoxCloseupView : MonoBehaviour
{
    [Tooltip("Reuse the existing workbench or computer Camera, or assign a dedicated camera.")]
    public Camera closeupCamera;
    [Tooltip("Empty Transform positioned in front of the box, facing its sockets. Keep separate from the camera.")]
    public Transform viewPoint;
    public KeyCode exitKey = KeyCode.E;
    [Range(15f, 90f)] public float closeupFieldOfView = 45f;
    [Min(0f)] public float zoomDuration = 0.35f;
    [Tooltip("Optional additional gameplay scripts to suspend. Never add ElectricBoxInteractor or this component.")]
    public Behaviour[] additionalControls;
    [Tooltip("Audio bridge for view transition woosh sound.")]
    public ViewTransitionAudioBridge transitionAudio;
    [Header("Player Visibility")]
    [Tooltip("Player root containing the body meshes and colliders. Auto-found from FirstPersonController if empty.")]
    public Transform playerRoot;
    public bool hidePlayerMesh = true;
    private readonly Dictionary<Renderer, bool> playerRendererStates = new Dictionary<Renderer, bool>();
    public bool IsActive { get; private set; }
    public int LastViewChangeFrame { get; private set; } = -1;


    private bool isExiting;
    private Vector3 exitStartPosition;
    private Quaternion exitStartRotation;
    private float exitStartFov;
    public bool IsTransitioning => (IsActive && elapsed < Mathf.Max(0f, zoomDuration)) || isExiting;
    private Camera playerCamera;
    private bool playerEnabled, closeupEnabled, closeupActive;
    private Vector3 originalPosition, startPosition;
    private Quaternion originalRotation, startRotation;
    private float originalFov, startFov, elapsed;
    private CursorLockMode cursorLock;
    private bool cursorVisible;
    private readonly Dictionary<Behaviour, bool> controls = new Dictionary<Behaviour, bool>();

    private void OnEnable()
    {
        ShiftTimerManager.OnShiftLost += EndShift;
        ShiftTimerManager.OnShiftWon += EndShift;
    }
    private void EndShift(ShiftTimerManager.DayConfig config) { ExitView(); }
    public bool EnterView(Camera sourceCamera, WorkshopViewManager manager)
    {
        if (IsActive || !isActiveAndEnabled || sourceCamera == null) return false;
        if (closeupCamera == null || viewPoint == null || closeupCamera == sourceCamera || viewPoint == closeupCamera.transform)
        { Debug.LogWarning("[Electric Box View] Assign a separate close-up Camera and View Point.", this); return false; }
        if (closeupCamera.transform.parent != null && !closeupCamera.transform.parent.gameObject.activeInHierarchy)
        { Debug.LogWarning("[Electric Box View] The camera's parent must be active.", this); return false; }
        playerCamera = sourceCamera;
        playerEnabled = playerCamera.enabled;
        closeupEnabled = closeupCamera.enabled;
        closeupActive = closeupCamera.gameObject.activeSelf;
        originalPosition = closeupCamera.transform.position;
        originalRotation = closeupCamera.transform.rotation;
        originalFov = closeupCamera.fieldOfView;
        startPosition = playerCamera.transform.position;
        startRotation = playerCamera.transform.rotation;
        startFov = playerCamera.fieldOfView;
        cursorLock = Cursor.lockState;
        cursorVisible = Cursor.visible;
        controls.Clear();
        Suspend(FindFirstObjectByType<FirstPersonController>());
        Suspend(playerCamera.GetComponent<FPCRaycaster>());
        Suspend(playerCamera.GetComponent<ToolRaycastController>());
        Suspend(manager);
        if (additionalControls != null) foreach (Behaviour control in additionalControls) Suspend(control);
        if (playerRoot == null)
        {
            FirstPersonController controller = FindFirstObjectByType<FirstPersonController>();
            if (controller != null) playerRoot = controller.transform;
        }
        playerRendererStates.Clear();
        if (hidePlayerMesh && playerRoot != null)
        {
            foreach (Renderer renderer in playerRoot.GetComponentsInChildren<Renderer>(true))
            {
                playerRendererStates[renderer] = renderer.enabled;
                renderer.enabled = false;
            }
        }
        IsActive = true;
        LastViewChangeFrame = Time.frameCount;
        elapsed = 0f;
        playerCamera.enabled = false;
        closeupCamera.gameObject.SetActive(true);
        closeupCamera.enabled = true;
        closeupCamera.transform.SetPositionAndRotation(startPosition, startRotation);
        closeupCamera.fieldOfView = startFov;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        Debug.Log($"[Electric Box View] Entered. Use the configured part controls to install. Press [{exitKey}] to exit.", this);
        return true;
    }
    private void Suspend(Behaviour control)
    {
        if (control == null || control == this || control is ElectricBoxInteractor || controls.ContainsKey(control)) return;
        controls.Add(control, control.enabled);
        control.enabled = false;
    }
    private void Update()
    {
        if (IsActive && !isExiting && Time.frameCount > LastViewChangeFrame &&
            Time.timeScale > 0f && Input.GetKeyDown(exitKey)) ExitView();
    }
    private void LateUpdate()
    {
        if (!IsActive) return;
        if (isExiting)
        {
            if (closeupCamera == null || playerCamera == null) { FinishExitView(); return; }
            elapsed += Time.unscaledDeltaTime;
            float exitT = zoomDuration > 0f ? Mathf.Clamp01(elapsed / zoomDuration) : 1f;
            float smoothT = Mathf.SmoothStep(0f, 1f, exitT);
            closeupCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(exitStartPosition, playerCamera.transform.position, smoothT),
                Quaternion.Slerp(exitStartRotation, playerCamera.transform.rotation, smoothT));
            closeupCamera.fieldOfView = Mathf.Lerp(exitStartFov, startFov, smoothT);
            if (exitT >= 1f) FinishExitView();
            return;
        }
        if (closeupCamera == null || viewPoint == null) { FinishExitView(); return; }
        elapsed += Time.unscaledDeltaTime;
        float t = zoomDuration > 0f ? Mathf.Clamp01(elapsed / zoomDuration) : 1f;
        t = Mathf.SmoothStep(0f, 1f, t);
        closeupCamera.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, viewPoint.position, t),
            Quaternion.Slerp(startRotation, viewPoint.rotation, t));
        closeupCamera.fieldOfView = Mathf.Lerp(startFov, closeupFieldOfView, t);
    }
    public void ExitView()
    {
        if (!IsActive || isExiting) return;
        LastViewChangeFrame = Time.frameCount;
        if (transitionAudio != null) transitionAudio.PlayTransitionSound();
        if (zoomDuration > 0f && closeupCamera != null && playerCamera != null && gameObject.activeInHierarchy)
        {
            isExiting = true;
            elapsed = 0f;
            exitStartPosition = closeupCamera.transform.position;
            exitStartRotation = closeupCamera.transform.rotation;
            exitStartFov = closeupCamera.fieldOfView;
            return;
        }
        FinishExitView();
    }
    private void FinishExitView()
    {
        if (!IsActive && !isExiting) return;
        IsActive = false;
        isExiting = false;
        foreach (var pair in playerRendererStates)
            if (pair.Key != null) pair.Key.enabled = pair.Value;
        playerRendererStates.Clear();
        if (closeupCamera != null)
        {
            closeupCamera.transform.SetPositionAndRotation(originalPosition, originalRotation);
            closeupCamera.fieldOfView = originalFov;
            closeupCamera.enabled = closeupEnabled;
            closeupCamera.gameObject.SetActive(closeupActive);
        }
        if (playerCamera != null) playerCamera.enabled = playerEnabled;
        foreach (var pair in controls) if (pair.Key != null) pair.Key.enabled = pair.Value;
        controls.Clear();
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }
    private void OnDisable()
    {
        ShiftTimerManager.OnShiftLost -= EndShift;
        ShiftTimerManager.OnShiftWon -= EndShift;
        FinishExitView();
    }
}