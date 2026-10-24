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
    private float verticalRotation = 0f;
    private Vector3 velocity;

    void Start()
    {
        characterController = GetComponent<CharacterController>();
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
        // A29: normalize so diagonal movement isn't faster (keeps analog partial input intact)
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
}