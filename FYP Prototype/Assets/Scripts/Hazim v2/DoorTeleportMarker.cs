using UnityEngine;

public class DoorTeleportMarker : MonoBehaviour
{
    [Header("Teleport Settings")]
    [Tooltip("Destination transform (position & rotation) where the player will be teleported.")]
    [SerializeField] private Transform teleportDestination;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private string playerTag = "Player";

    [Header("Prompt UI")]
    [Tooltip("Text shown via FPCRaycaster's interactionPromptText while inside the marker.")]
    [SerializeField] private string promptMessage = "Press E to Exit";
    [Tooltip("Optional reference to FPCRaycaster. Auto-located if unassigned.")]
    [SerializeField] private FPCRaycaster fpcRaycaster;

    [Header("GTA SA Breathing Animation")]
    [SerializeField] private bool enableBreathingAnimation = true;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private float scalePulseAmount = 0.05f;

    private bool playerInRange;
    private Transform playerTransform;
    private CharacterController playerCharacterController;
    private Vector3 initialLocalPosition;
    private Vector3 initialLocalScale;

    private void Awake()
    {
        initialLocalPosition = transform.localPosition;
        initialLocalScale = transform.localScale;

        if (fpcRaycaster == null)
        {
            fpcRaycaster = FindFirstObjectByType<FPCRaycaster>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        playerInRange = true;
        playerTransform = other.transform;
        playerCharacterController = other.GetComponent<CharacterController>();

        if (fpcRaycaster == null) fpcRaycaster = FindFirstObjectByType<FPCRaycaster>();
        fpcRaycaster?.SetExternalPrompt(promptMessage);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        if (playerTransform != null && other.transform != playerTransform) return;

        ClearPlayerState();
    }

    private void OnDisable()
    {
        if (playerInRange)
        {
            ClearPlayerState();
        }
    }

    private void Update()
    {
        if (enableBreathingAnimation)
        {
            float wave = Mathf.Sin(Time.time * bobSpeed);
            Vector3 pos = initialLocalPosition;
            pos.y += wave * bobAmplitude;
            transform.localPosition = pos;

            float scaleOffset = 1f + (wave * scalePulseAmount);
            transform.localScale = new Vector3(
                initialLocalScale.x * scaleOffset,
                initialLocalScale.y,
                initialLocalScale.z * scaleOffset
            );
        }

        if (!playerInRange || playerTransform == null || teleportDestination == null) return;

        if (Input.GetKeyDown(interactKey))
        {
            TeleportPlayer();
        }
    }

    private void TeleportPlayer()
    {
        if (playerCharacterController != null)
        {
            playerCharacterController.enabled = false;
            playerTransform.position = teleportDestination.position;
            playerCharacterController.enabled = true;
        }
        else
        {
            playerTransform.position = teleportDestination.position;
        }

        ClearPlayerState();
    }

    private void ClearPlayerState()
    {
        playerInRange = false;
        playerTransform = null;
        playerCharacterController = null;
        fpcRaycaster?.ClearExternalPrompt();
    }
}
