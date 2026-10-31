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
        audioSource.playOnAwake = false;
        audioSource.volume = sfxVolume;
    }

    private void OnEnable()
    {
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
            workbench.OnDetachEvent -= PlayDetachSound;
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent -= PlaySuccessSnap;
        }
    }

    public void SetVolume(float newVolume)
    {
        sfxVolume = Mathf.Clamp01(newVolume);

        if (audioSource != null)
        {
            audioSource.volume = sfxVolume;
        }
    }

    private bool ShouldSkipForFMOD()
    {
        return AudioManager.Instance != null && AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
    }

    private void PlayRandomInteraction()
    {
        if (ShouldSkipForFMOD()) return;
        if (interactionClips == null || interactionClips.Length == 0) return;

        int randomIndex = Random.Range(0, interactionClips.Length);
        AudioClip clipToPlay = interactionClips[randomIndex];

        if (clipToPlay != null)
        {
            audioSource.pitch = Random.Range(minPitch, maxPitch);
            audioSource.volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : sfxVolume;
            audioSource.PlayOneShot(clipToPlay);
        }
    }

    private void PlaySuccessSnap()
    {
        if (ShouldSkipForFMOD()) return;

        audioSource.pitch = 1.0f;

        if (attachmentClips != null)
        {
            audioSource.volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : sfxVolume;
            audioSource.PlayOneShot(attachmentClips);
        }
    }

    private void PlayDetachSound()
    {
        if (ShouldSkipForFMOD()) return;
        if (detachmentClips == null || detachmentClips.Length == 0) return;

        int randomIndex = Random.Range(0, detachmentClips.Length);
        AudioClip clipToPlay = detachmentClips[randomIndex];

        if (clipToPlay != null)
        {
            audioSource.pitch = Random.Range(0.8f, 0.95f);
            audioSource.volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : sfxVolume;
            audioSource.PlayOneShot(clipToPlay);
        }
    }
}
