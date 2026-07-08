using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ContextAudioManager : MonoBehaviour
{
    [Header("Volume Settings")]
    [Range(0f, 1f)]
    [Tooltip("Adjust the master volume for all interactions in this manager.")]
    public float sfxVolume = 1.0f;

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

    [Header("Mechanic References")]
    public SimpleSnapMechanic simpleSnap;

    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        // Ensure playOnAwake is off so it doesn't fire when the scene loads
        audioSource.playOnAwake = false;

        // Initialize the AudioSource volume based on your Inspector setting
        audioSource.volume = sfxVolume;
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
        // Unsubscribe to prevent memory leaks
        if (workbench != null)
        {
            workbench.OnFoleyEvent -= PlayRandomInteraction;
            workbench.OnSnapEvent -= PlaySuccessSnap;
            workbench.OnDetachEvent -= PlayDetachSound; // FIXED: Changed += to -=
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent -= PlaySuccessSnap;
        }
    }

    /// <summary>
    /// Call this from UI sliders or a Game Manager to adjust the volume dynamically.
    /// </summary>
    /// <param name="newVolume">A float between 0.0 and 1.0</param>
    public void SetVolume(float newVolume)
    {
        // Clamp it to make sure no other script accidentally sets it above 1 or below 0
        sfxVolume = Mathf.Clamp01(newVolume);

        if (audioSource != null)
        {
            audioSource.volume = sfxVolume;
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