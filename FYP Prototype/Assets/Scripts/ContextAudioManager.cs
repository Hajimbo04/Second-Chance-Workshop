using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ContextAudioManager : MonoBehaviour
{
    [Header("Box Foley (Pickups, Drops, Clicks)")]
    [Tooltip("Drag your 4 box interaction audio clips here.")]
    public AudioClip[] interactionClips;

    [Header("Attachment Sounds")]
    [Tooltip("Drag any attachment sounds, including correct and incorrect, here.")]
    public AudioClip attachmentClips;

    [Header("Detachment Sounds")]
    [Tooltip("Any detachment sounds of objects go here.")]
    public AudioClip[] detachmentClips;

    [Header("Pitch Randomization")]
    [Range(0.5f, 1.5f)] public float minPitch = 0.85f;
    [Range(0.5f, 1.5f)] public float maxPitch = 1.15f;

    [Header("Workbench Reference")]
    [Tooltip("Drag the GameObject with the PrecisionWorkbenchManager here.")]
    public PrecisionWorkbenchManager workbench;

    [Header("Header Mechanic References.")]
    public SimpleSnapMechanic simpleSnap;

    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        // Ensure playOnAwake is off so it doesn't fire when the scene loads
        audioSource.playOnAwake = false;
    }

    private void OnEnable()
    {
        // Subscribe to the Workbench events
        if (workbench != null)
        {
            workbench.OnFoleyEvent += PlayRandomInteraction;
            workbench.OnSnapEvent += PlaySuccessSnap;
            workbench.OnDetachEvent += PlayDetachSound;
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent += PlaySuccessSnap;
        }
    }

    private void OnDisable()
    {
        if (workbench != null)
        {
            workbench.OnFoleyEvent -= PlayRandomInteraction;
            workbench.OnSnapEvent -= PlaySuccessSnap;
            workbench.OnDetachEvent += PlayDetachSound;
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent -= PlaySuccessSnap;
        }
    }

    private void PlayRandomInteraction()
    {
        if (interactionClips.Length == 0) return;

        int randomIndex = Random.Range(0, interactionClips.Length);
        AudioClip clipToPlay = interactionClips[randomIndex];

        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.PlayOneShot(clipToPlay);
    }

    private void PlaySuccessSnap()
    {
        audioSource.pitch = 1.0f;

        if (attachmentClips != null)
        {
            audioSource.PlayOneShot(attachmentClips);
        }
    }

    private void PlayDetachSound()
    {
        if (detachmentClips == null || detachmentClips.Length == 0) return;

        int randomIndex = Random.Range(0, detachmentClips.Length);
        AudioClip clipToPlay = detachmentClips[randomIndex];

        audioSource.pitch = Random.Range(0.8f, 0.95f);
        audioSource.PlayOneShot(clipToPlay);
    }
}