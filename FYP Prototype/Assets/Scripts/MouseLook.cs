using UnityEngine;
using UnityEngine.InputSystem; // 1. Required for the new system

public class MouseLook : MonoBehaviour
{
    [Header("Sensitivity Settings")]
    public float mouseSensitivity = 20f;

    [Header("Player Body Reference")]
    [Tooltip("Drag your parent 'Player_Rig' object here.")]
    [SerializeField] private Transform playerBody;

    [Header("Input Setup")]
    // 2. This replaces the old InputManager axes
    public InputAction lookAction;

    private float xRotation = 0f;

    void Start()
    {
        // Lock the cursor to the center of the screen and hide it
        Cursor.lockState = CursorLockMode.Locked;
    }

    // 3. Actions must be explicitly enabled/disabled
    private void OnEnable()
    {
        lookAction.Enable();
    }

    private void OnDisable()
    {
        lookAction.Disable();
    }

    void Update()
    {
        // 4. Read the look data as a 2D Vector (Mouse Delta)
        Vector2 lookVal = lookAction.ReadValue<Vector2>();

        float mouseX = lookVal.x * mouseSensitivity * Time.deltaTime;
        float mouseY = lookVal.y * mouseSensitivity * Time.deltaTime;

        // Calculate up/down rotation and clamp it so you can't flip upside down
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        // Apply rotation to the camera (Look Up/Down)
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // Apply rotation to the parent body (Look Left/Right)
        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }
}