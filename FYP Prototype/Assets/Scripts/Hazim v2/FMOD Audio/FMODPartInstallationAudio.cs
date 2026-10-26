using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(PartInstallationController))]
public class PartInstallationAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("Played when a replacement part successfully seats and locks into the socket.")]
    [SerializeField] private EventReference installSuccessEvent;

    [Tooltip("Optional: Played when clicking the socket with the wrong part or empty hands.")]
    [SerializeField] private EventReference installRejectEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    private PartInstallationController installationController;
    private ItemStateManager stateManager;
    private bool wasInstalled = false;

    private void Awake()
    {
        installationController = GetComponent<PartInstallationController>();
        stateManager = GetComponent<ItemStateManager>();
    }

    private void OnEnable()
    {
        if (installationController != null)
        {
            installationController.OnPartInstalled += HandlePartInstalledEvent;
        }
    }

    private void OnDisable()
    {
        if (installationController != null)
        {
            installationController.OnPartInstalled -= HandlePartInstalledEvent;
        }
    }

    private void HandlePartInstalledEvent(string partID)
    {
        if (useFMOD)
        {
            PlayInstallSuccessAudio();
        }
    }

    private void Start()
    {
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }

        // Initialize state flag based on whether the clean object is already active
        if (installationController != null && installationController.cleanPartObject != null)
        {
            wasInstalled = installationController.cleanPartObject.activeSelf;
        }
    }

    private void Update()
    {
        if (!useFMOD || installationController == null) return;

        // Detection: Clean part object was just enabled by PartInstallationController
        if (installationController.cleanPartObject != null)
        {
            bool isCurrentlyInstalled = installationController.cleanPartObject.activeSelf;

            if (isCurrentlyInstalled && !wasInstalled)
            {
                PlayInstallSuccessAudio();
                wasInstalled = true;
            }
            else if (!isCurrentlyInstalled)
            {
                wasInstalled = false;
            }
        }

        // Optional Error Handling: Player clicks a GhostSocket with the wrong part
        DetectInvalidClick();
    }

    private void PlayInstallSuccessAudio()
    {
        if (installSuccessEvent.IsNull) return;

        // Play 3D one-shot at socket location
        Transform socketTransform = installationController.cleanPartObject != null
            ? installationController.cleanPartObject.transform
            : transform;

        RuntimeManager.PlayOneShot(installSuccessEvent, socketTransform.position);
        Debug.Log("[Audio Bridge] Part Installed! Triggered SFX_PartInstall_Success");
    }

    private void DetectInvalidClick()
    {
        if (installRejectEvent.IsNull) return;

        // Check for click during Reassembly phase on a ghost socket that fails validation
        if (Input.GetMouseButtonDown(0) && stateManager != null && stateManager.currentState == ItemState.Reassembly)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.CompareTag(installationController.ghostSocketTag))
                {
                    // Check if parts bin has wrong or missing part
                    if (installationController.partsBin == null ||
                        !installationController.partsBin.isPartSelected ||
                        installationController.partsBin.selectedPartName != installationController.requiredPartID)
                    {
                        RuntimeManager.PlayOneShot(installRejectEvent, hit.point);
                    }
                }
            }
        }
    }
}