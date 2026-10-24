using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(CharacterController))]
public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("FMOD Event Configuration")]
    [Tooltip("Select your FMOD footstep event here (e.g. event:/SFX_Footstep).")]
    public EventReference footstepEvent;

    [Header("Step Timing")]
    [Tooltip("Distance in world meters the player must walk before triggering a footstep.")]
    public float stepDistance = 2.0f;

    [Header("Ground Detection")]
    [Tooltip("Layer mask containing the floor colliders.")]
    public LayerMask groundLayers = ~0;
    [Tooltip("Distance below feet to probe for floor material.")]
    public float groundCheckDistance = 1.2f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Allows instant toggling between FMOD procedural/material audio and silent/baseline.")]
    public bool useFMOD = true;

    private CharacterController controller;
    private float distanceTraveled = 0f;
    private Vector3 previousPosition;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        previousPosition = transform.position;
    }

    void Update()
    {
        if (!useFMOD || controller == null) return;

        // Calculate horizontal distance traveled on the ground
        Vector3 horizontalMove = transform.position - previousPosition;
        horizontalMove.y = 0f; // Ignore vertical/jump motion

        if (controller.isGrounded && horizontalMove.magnitude > 0.001f)
        {
            distanceTraveled += horizontalMove.magnitude;

            if (distanceTraveled >= stepDistance)
            {
                PlayFootstep();
                distanceTraveled = 0f;
            }
        }
        else
        {
            // Reset distance accumulator when stopped
            if (!controller.isGrounded)
            {
                distanceTraveled = 0f;
            }
        }

        previousPosition = transform.position;
    }

    private void PlayFootstep()
    {
        if (footstepEvent.IsNull) return;

        int materialID = DetectFloorMaterial();

        // Create one-shot instance at player feet position
        FMOD.Studio.EventInstance stepInstance = RuntimeManager.CreateInstance(footstepEvent);
        stepInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));

        // Inject the Material_ID parameter (0 = Concrete/Metal, 1 = Wood, 2 = Tile/Glass)
        stepInstance.setParameterByName("Material_ID", materialID);

        stepInstance.start();
        stepInstance.release();
    }

    private int DetectFloorMaterial()
    {
        Ray ray = new Ray(transform.position + Vector3.up * 0.1f, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, groundCheckDistance, groundLayers))
        {
            // 1. Check if the floor has a CleanableSurface with a surfaceMaterial enum
            CleanableSurface surface = hit.collider.GetComponentInParent<CleanableSurface>();
            if (surface != null)
            {
                return surface.MaterialID;
            }

            // 2. Fallback check: Read tag (e.g., "Wood", "Metal", "Glass", "Concrete")
            string hitTag = hit.collider.tag.ToLower();
            if (hitTag.Contains("wood")) return 1;
            if (hitTag.Contains("glass") || hitTag.Contains("tile")) return 2;
            if (hitTag.Contains("metal")) return 0;
        }

        // Default: 0 (Metal / Concrete / Default workshop floor)
        return 0;
    }
}