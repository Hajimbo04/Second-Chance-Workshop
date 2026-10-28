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

    [Header("UI Prompts")]
    [Tooltip("UI GameObject to toggle on/off when pressing the prompt toggle key (e.g., control prompts text).")]
    public GameObject controlsPromptUI;
    public KeyCode togglePromptKey = KeyCode.T;

    [Header("State")]
    public bool canMove = true; 
    private CharacterController characterController;
    private Renderer[] playerRenderers;
    private System.Collections.Generic.Dictionary<Transform, int> originalLayers = new System.Collections.Generic.Dictionary<Transform, int>();
    private float verticalRotation = 0f;
    private Vector3 velocity;

    void Start()
    {
        characterController = GetComponent<CharacterController>();
        playerRenderers = GetComponentsInChildren<Renderer>(true);
        LockCursor(true);
    }

    void Update()
    {
        HandlePromptToggle();

        if (!canMove) return;
        HandleMovement();
        HandleMouseLook();
    }

    private void HandlePromptToggle()
    {
        if (Input.GetKeyDown(togglePromptKey))
        {
            if (controlsPromptUI != null)
            {
                controlsPromptUI.SetActive(!controlsPromptUI.activeSelf);
            }
        }
    }

    private void HandleMovement()
    {
        float moveX = Input.GetAxis("Horizontal");
        float moveZ = Input.GetAxis("Vertical");
        Vector3 move = transform.right * moveX + transform.forward * moveZ;
        if (move.sqrMagnitude > 1f) move.Normalize();
        characterController.Move(move * walkSpeed * Time.deltaTime);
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