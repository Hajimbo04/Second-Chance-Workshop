using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(ItemHoverHandler))]
public class ItemHoverAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("Subtle blip/tick played when the cursor enters this object's collider.")]
    [SerializeField] private EventReference hoverEnterEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("One-shot played when cursor enters this object.")]
    [SerializeField] private AudioClip hoverClip;

    [Header("Cooldown Settings")]
    [Tooltip("Prevents rapid audio fluttering if the cursor jitters on the boundary.")]
    [SerializeField] private float hoverCooldown = 0.08f;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private ItemHoverHandler hoverHandler;
    private bool wasHoveredLastFrame = false;
    private float lastHoverSoundTime = 0f;

    private void Awake()
    {
        hoverHandler = GetComponent<ItemHoverHandler>();
    }

    private void Update()
    {
        if (hoverHandler == null) return;

        bool currentlyHovered = hoverHandler.IsHovered;

        // Transition: Cursor just entered the object boundary
        if (currentlyHovered && !wasHoveredLastFrame)
        {
            if (Time.time - lastHoverSoundTime >= hoverCooldown)
            {
                PlayHoverAudio();
                lastHoverSoundTime = Time.time;
            }
        }

        wasHoveredLastFrame = currentlyHovered;
    }

    private void PlayHoverAudio()
    {
        if (IsFMODActive)
        {
            if (!hoverEnterEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(hoverEnterEvent, transform.position);
            }
        }
        else
        {
            if (hoverClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                AudioSource.PlayClipAtPoint(hoverClip, transform.position, volume);
            }
        }
    }
}
