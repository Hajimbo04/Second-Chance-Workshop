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

    [Header("Cooldown Settings")]
    [Tooltip("Prevents rapid audio fluttering if the cursor jitters on the boundary.")]
    [SerializeField] private float hoverCooldown = 0.08f;

    private ItemHoverHandler hoverHandler;
    private bool wasHoveredLastFrame = false;
    private float lastHoverSoundTime = 0f;

    private void Awake()
    {
        hoverHandler = GetComponent<ItemHoverHandler>();
    }

    private void Update()
    {
        if (!useFMOD || hoverHandler == null) return;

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
        if (hoverEnterEvent.IsNull) return;

        // Play 2D or local one-shot for crisp UI-style responsiveness
        RuntimeManager.PlayOneShot(hoverEnterEvent, transform.position);
    }
}