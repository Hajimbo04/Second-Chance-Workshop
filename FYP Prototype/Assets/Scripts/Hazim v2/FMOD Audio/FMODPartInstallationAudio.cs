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
    [Tooltip("Uncheck to force Unity Native Audio on this object. Check to follow the global Audio Manager.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource component on this object. Auto-assigned or added if unassigned.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("One-shot played when a replacement part seats and locks in.")]
    [SerializeField] private AudioClip installSuccessClip;

    [Tooltip("One-shot played when clicking socket with wrong part.")]
    [SerializeField] private AudioClip installRejectClip;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
            {
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            }
            return useFMOD;
        }
    }

    private PartInstallationController installationController;
    private ItemStateManager stateManager;
    private bool wasInstalled = false;

    private void Awake()
    {
        installationController = GetComponent<PartInstallationController>();
        stateManager = GetComponent<ItemStateManager>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
            }
        }
        unityAudioSource.spatialBlend = 0f;
        unityAudioSource.volume = 1f;

        PreloadClip(installSuccessClip);
        PreloadClip(installRejectClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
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
        PlayInstallSuccessAudio();
    }

    private void Start()
    {
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }

        if (installationController != null && installationController.cleanPartObject != null)
        {
            wasInstalled = installationController.cleanPartObject.activeSelf;
        }
    }

    private void Update()
    {
        if (installationController == null) return;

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

        DetectInvalidClick();
    }

    private void PlayInstallSuccessAudio()
    {
        Transform socketTransform = installationController.cleanPartObject != null
            ? installationController.cleanPartObject.transform
            : transform;

        if (IsFMODActive)
        {
            if (!installSuccessEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(installSuccessEvent, socketTransform.position);
                Debug.Log("[Audio Bridge] Part Installed! Triggered FMOD installSuccessEvent");
            }
        }
        else
        {
            if (installSuccessClip != null)
            {
                if (unityAudioSource == null)
                {
                    unityAudioSource = GetComponent<AudioSource>();
                    if (unityAudioSource == null)
                    {
                        unityAudioSource = gameObject.AddComponent<AudioSource>();
                        unityAudioSource.playOnAwake = false;
                    }
                }

                unityAudioSource.spatialBlend = 0f;
                unityAudioSource.mute = false;
                unityAudioSource.volume = 1f;

                if (installSuccessClip.loadState == AudioDataLoadState.Unloaded)
                {
                    installSuccessClip.LoadAudioData();
                }

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.EnsureActiveAudioListener();
                }

                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f;

                unityAudioSource.PlayOneShot(installSuccessClip, volume);
                Debug.Log($"[Audio Bridge] Part Installed (Unity): Triggered '{installSuccessClip.name}'");
            }
        }
    }

    private void DetectInvalidClick()
    {
        if (Input.GetMouseButtonDown(0) && stateManager != null && stateManager.currentState == ItemState.Reassembly)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.CompareTag(installationController.ghostSocketTag))
                {
                    if (installationController.partsBin == null ||
                        !installationController.partsBin.isPartSelected ||
                        installationController.partsBin.selectedPartName != installationController.requiredPartID)
                    {
                        if (IsFMODActive)
                        {
                            if (!installRejectEvent.IsNull)
                            {
                                RuntimeManager.PlayOneShot(installRejectEvent, hit.point);
                            }
                        }
                        else
                        {
                            if (installRejectClip != null && unityAudioSource != null)
                            {
                                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                                unityAudioSource.PlayOneShot(installRejectClip, volume);
                            }
                        }
                    }
                }
            }
        }
    }
}
