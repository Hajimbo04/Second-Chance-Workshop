using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 5f;
    public float gravity = -9.81f;

    [Header("Look Settings")]
    public Camera playerCamera;
    public float mouseSensitivity = 2f;
    public float maxLookAngle = 85f;

    [Header("State")]
    public bool canMove = true; 
    private CharacterController characterController;
    private Renderer[] playerRenderers;
    private System.Collections.Generic.Dictionary<Transform, int> originalLayers = new System.Collections.Generic.Dictionary<Transform, int>();
    private float verticalRotation = 0f;
    private Vector3 velocity;
    private Vector3 pushVelocity;
    private float pushTimeRemaining;
    private float pushTotalDuration;
    [Header("Traffic Pushback")]
    [Tooltip("How much walking control remains during a push. 0 = none, 1 = full control.")]
    [Range(0f, 1f)] public float movementControlWhilePushed = 0.2f;

    [Header("Dev Shortcuts (Editor / Development Build Only)")]
    public KeyCode devAddCashKey = KeyCode.Backspace;
    public int devAddCashAmount = 100;
    public KeyCode devReduceTimerKey = KeyCode.Backslash;
    public float devReduceTimerSeconds = 30f;

    public void ApplyPushback(Vector3 horizontalVelocity, float duration)
    {
        if (!isActiveAndEnabled || !canMove) return;
        pushVelocity = Vector3.ProjectOnPlane(horizontalVelocity, Vector3.up);
        pushTotalDuration = Mathf.Max(0.01f, duration);
        pushTimeRemaining = pushTotalDuration;
    }

    public void RespawnAt(Transform spawn)
    {
        if (spawn == null) return;
        if (characterController == null) characterController = GetComponent<CharacterController>();
        bool wasEnabled = characterController.enabled;
        characterController.enabled = false;
        transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        velocity = Vector3.zero;
        pushVelocity = Vector3.zero;
        pushTimeRemaining = 0f;
        characterController.enabled = wasEnabled;
    }

    void Start()
    {
        characterController = GetComponent<CharacterController>();
        playerRenderers = GetComponentsInChildren<Renderer>(true);
        LockCursor(true);
    }

    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (devAddCashKey != KeyCode.None && Input.GetKeyDown(devAddCashKey))
        {
            SaveManager save = FindFirstObjectByType<SaveManager>();
            if (save != null)
            {
                save.AddCash(devAddCashAmount);
                Debug.Log($"[Dev Shortcut] Added +${devAddCashAmount} cash. Total: ${save.currentData.playerCash}");
            }
        }
        if (devReduceTimerKey != KeyCode.None && Input.GetKeyDown(devReduceTimerKey))
        {
            ShiftTimerManager shiftTimer = FindFirstObjectByType<ShiftTimerManager>();
            if (shiftTimer != null)
            {
                shiftTimer.ApplyTimePenalty(devReduceTimerSeconds);
                Debug.Log($"[Dev Shortcut] Reduced shift timer by {devReduceTimerSeconds}s. Remaining: {shiftTimer.TimeRemaining:F1}s");
            }
        }
#endif

        if (!canMove)
        {
            pushVelocity = Vector3.zero;
            pushTimeRemaining = 0f;
            return;
        }
        HandleMovement();
        HandleMouseLook();
    }

    private void OnDisable()
    {
        pushVelocity = Vector3.zero;
        pushTimeRemaining = 0f;
    }

    private void HandleMovement()
    {
        // Read keyboard directly to prevent stuck smoothed Input.GetAxis values after closing UI modals or joystick drift
        float moveX = 0f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveX += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveX -= 1f;

        float moveZ = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) moveZ += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) moveZ -= 1f;
        Vector3 move = transform.right * moveX + transform.forward * moveZ;
        if (move.sqrMagnitude > 1f) move.Normalize();
        float pushFraction = pushTimeRemaining > 0f ? pushTimeRemaining / pushTotalDuration : 0f;
        float control = pushTimeRemaining > 0f ? movementControlWhilePushed : 1f;
        float speedMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetWalkSpeedMultiplier() : 1f;
        characterController.Move((move * (walkSpeed * speedMult) * control + pushVelocity * pushFraction) * Time.deltaTime);
        pushTimeRemaining = Mathf.Max(0f, pushTimeRemaining - Time.deltaTime);
        if (characterController.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }
        velocity.y += gravity * Time.deltaTime;
        characterController.Move(velocity * Time.deltaTime);
    }

    private void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        transform.Rotate(Vector3.up * mouseX);
        verticalRotation -= mouseY;
        verticalRotation = Mathf.Clamp(verticalRotation, -maxLookAngle, maxLookAngle);
        playerCamera.transform.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
    }

    public void LockCursor(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }

    public void SetPlayerMeshVisible(bool isVisible)
    {
        if (playerRenderers == null || playerRenderers.Length == 0)
        {
            playerRenderers = GetComponentsInChildren<Renderer>(true);
        }

        if (playerRenderers != null)
        {
            for (int i = 0; i < playerRenderers.Length; i++)
            {
                if (playerRenderers[i] != null)
                {
                    playerRenderers[i].enabled = isVisible;
                }
            }
        }

        // Move player colliders to Ignore Raycast (layer 2) while hidden in Workbench/Computer view
        // so the invisible player capsule standing beside the table never blocks mouse raycasts
        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (ignoreRaycastLayer >= 0)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (!isVisible)
                {
                    if (!originalLayers.ContainsKey(t)) originalLayers[t] = t.gameObject.layer;
                    t.gameObject.layer = ignoreRaycastLayer;
                }
                else if (originalLayers.TryGetValue(t, out int origLayer))
                {
                    t.gameObject.layer = origLayer;
                }
            }
            if (isVisible) originalLayers.Clear();
        }
    }
}