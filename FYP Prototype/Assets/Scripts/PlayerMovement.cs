using UnityEngine;
using UnityEngine.InputSystem; // 1. Required for the new system

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float gravity = -9.81f;

    [Header("Input Setup")]
    // 2. This replaces the old InputManager axes
    public InputAction moveAction;

    private CharacterController controller;
    private Vector3 velocity;

    void Start()
    {
        controller = GetComponent<CharacterController>();
    }

    // 3. Actions in the new system must be explicitly enabled/disabled
    private void OnEnable()
    {
        moveAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
    }

    void Update()
    {
        // 4. Read the movement data as a 2D Vector
        Vector2 inputVal = moveAction.ReadValue<Vector2>();
        float moveX = inputVal.x;
        float moveZ = inputVal.y;

        // Calculate direction relative to where the player is currently facing
        Vector3 moveDirection = transform.right * moveX + transform.forward * moveZ;

        // Move the player via the controller component
        controller.Move(moveDirection * moveSpeed * Time.deltaTime);

        // Simple Grounded Gravity Simulation
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f; // Keep player snapped tightly to floor surfaces
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}