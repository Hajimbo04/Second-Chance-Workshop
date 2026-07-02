using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ContextAudioManager : MonoBehaviour
{
    [Header("Box Foley (Pickups, Drops, Clicks)")]
    [Tooltip("Drag your 4 box interaction audio clips here.")]
    public AudioClip[] interactionClips;

    [Header("Pitch Randomization")]
    [Range(0.5f, 1.5f)] public float minPitch = 0.85f;
    [Range(0.5f, 1.5f)] public float maxPitch = 1.15f;

    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        // Ensure playOnAwake is off so it doesn't fire when the scene loads
        audioSource.playOnAwake = false;
    }

    public void PlayRandomInteraction()
    {
        if (interactionClips.Length == 0) return;

        // 1. Pick a random clip from the array
        int randomIndex = Random.Range(0, interactionClips.Length);
        AudioClip clipToPlay = interactionClips[randomIndex];

        // 2. Randomize the pitch for organic variation
        audioSource.pitch = Random.Range(minPitch, maxPitch);

        // 3. PlayOneShot allows overlapping impacts without choking the audio channel
        audioSource.PlayOneShot(clipToPlay);
    }

    // Retaining your original method structure in case you have dedicated Snap/Error sounds
    public void HandleInteraction(bool isInteract, bool isSuccess)
    {
        // Force the pitch back to true neutral (1.0) so success/fail UI chimes don't sound warped
        audioSource.pitch = 1.0f;

        // You can drop your specific success/fail clip logic here later!
    }
}