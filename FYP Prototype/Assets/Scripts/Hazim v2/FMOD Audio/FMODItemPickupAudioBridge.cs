using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(ItemPickupController))]
public class ItemPickupAudioBridge : MonoBehaviour
{
    [Header("FMOD One-Shot References")]
    [Tooltip("Triggered when lifting the item off the table for inspection.")]
    [SerializeField] private EventReference itemPickupEvent;

    [Tooltip("Triggered when the item impacts and rests back down on the workbench.")]
    [SerializeField] private EventReference itemPutDownEvent;

    [Header("Simple Carry Audio")]
    [Tooltip("Triggered when lifting via simple carry (shelf/tray → workbench/shelves), distinct from inspection pickup.")]
    [SerializeField] private EventReference carryPickupEvent;

    [Tooltip("Triggered when placing down via simple carry.")]
    [SerializeField] private EventReference carryPutDownEvent;

    [Header("FMOD Continuous Drag Loop")]
    [Tooltip("Continuous looping friction event while dragging the item across the desk.")]
    [SerializeField] private EventReference tableSlideEvent;

    [Header("Friction Telemetry Settings")]
    [SerializeField] private float maxSlideSpeed = 5.0f; // Maps to 1.0 in FMOD parameter
    [SerializeField] private float slideFadeThreshold = 0.05f;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for item pickup/put down one-shots (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float pickupVolume = 1f;
    [Tooltip("Volume multiplier for table slide continuous loop (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float slideVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for continuous table slide loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("One-shot played when lifting item.")]
    [SerializeField] private AudioClip itemPickupClip;
    [Tooltip("One-shot played when item impacts and rests back down.")]
    [SerializeField] private AudioClip itemPutDownClip;

    [Tooltip("One-shot played when lifting item via simple carry system.")]
    [SerializeField] private AudioClip carryPickupClip;

    [Tooltip("One-shot played when putting item down via simple carry system.")]
    [SerializeField] private AudioClip carryPutDownClip;

    [Tooltip("Continuous looping clip while dragging item across desk.")]
    [SerializeField] private AudioClip tableSlideClip;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private ItemPickupController pickupController;
    private EventInstance slideInstance;
    private bool isSlideInstanceValid = false;
    private bool isSliding = false;

    private bool wasPickedUpLastFrame = false;
    private Vector3 previousPosition;

    private void Awake()
    {
        pickupController = GetComponent<ItemPickupController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
            unityAudioSource.spatialBlend = 1f;
            unityAudioSource.minDistance = 0.5f;
            unityAudioSource.maxDistance = 15f;
        }
    }

    private void Start()
    {
        previousPosition = transform.position;

        if (!tableSlideEvent.IsNull)
        {
            slideInstance = RuntimeManager.CreateInstance(tableSlideEvent);
            isSlideInstanceValid = true;
        }
    }

    private void Update()
    {
        if (pickupController == null) return;

        HandlePickupPutDownAudio();
        HandleTableSlideAudio();

        previousPosition = transform.position;
    }

    private void HandlePickupPutDownAudio()
    {
        bool currentlyPickedUp = pickupController.isPickedUp;

        // Transition 1: Lift from desk
        if (currentlyPickedUp && !wasPickedUpLastFrame)
        {
            if (IsFMODActive)
            {
                if (!itemPickupEvent.IsNull)
                {
                    var instance = RuntimeManager.CreateInstance(itemPickupEvent);
                    instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                    instance.setVolume(pickupVolume);
                    instance.start();
                    instance.release();
                }
            }
            else
            {
                PlayUnityClip(itemPickupClip, transform.position, pickupVolume);
            }
            StopSlideLoop();
            StopUnitySlideLoop();
        }
        // Transition 2: Dropped back onto desk
        else if (!currentlyPickedUp && wasPickedUpLastFrame)
        {
            if (IsFMODActive)
            {
                if (!itemPutDownEvent.IsNull)
                {
                    var instance = RuntimeManager.CreateInstance(itemPutDownEvent);
                    instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                    instance.setVolume(pickupVolume);
                    instance.start();
                    instance.release();
                }
            }
            else
            {
                PlayUnityClip(itemPutDownClip, transform.position, pickupVolume);
            }
        }

        wasPickedUpLastFrame = currentlyPickedUp;
    }

    public void PlayCarryPickupSound()
    {
        if (IsFMODActive)
        {
            if (!carryPickupEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(carryPickupEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                instance.setVolume(pickupVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(carryPickupClip, transform.position, pickupVolume);
        }
    }

    public void PlayCarryPutDownSound()
    {
        if (IsFMODActive)
        {
            if (!carryPutDownEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(carryPutDownEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                instance.setVolume(pickupVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(carryPutDownClip, transform.position, pickupVolume);
        }
    }

    private void HandleTableSlideAudio()
    {
        bool isDragging = pickupController.isDraggingOnTable && !pickupController.isPickedUp;

        if (isDragging)
        {
            float speed = (transform.position - previousPosition).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            float normalizedSpeed = Mathf.Clamp01(speed / maxSlideSpeed);

            if (normalizedSpeed > slideFadeThreshold)
            {
                if (IsFMODActive)
                {
                    StopUnitySlideLoop();
                    if (isSlideInstanceValid)
                    {
                        StartSlideLoop();
                        slideInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                        slideInstance.setParameterByName("Slide_Speed", normalizedSpeed);
                        // Apply volume multiplier to slide loop
                        slideInstance.setVolume(slideVolume);
                    }
                }
                else
                {
                    StopSlideLoop();
                    StartUnitySlideLoop(normalizedSpeed);
                }
            }
            else
            {
                StopSlideLoop();
                StopUnitySlideLoop();
            }
        }
        else
        {
            StopSlideLoop();
            StopUnitySlideLoop();
        }
    }

    private void StartSlideLoop()
    {
        if (isSliding) return;

        slideInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (state != PLAYBACK_STATE.PLAYING)
        {
            slideInstance.start();
        }
        isSliding = true;
    }

    private void StopSlideLoop()
    {
        if (!isSliding || !isSlideInstanceValid) return;

        slideInstance.setParameterByName("Slide_Speed", 0f);
        slideInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        isSliding = false;
    }

    private void StartUnitySlideLoop(float normalizedSpeed)
    {
        if (tableSlideClip == null || unityAudioSource == null) return;

        if (!unityAudioSource.isPlaying || unityAudioSource.clip != tableSlideClip)
        {
            unityAudioSource.clip = tableSlideClip;
            unityAudioSource.loop = true;
            unityAudioSource.Play();
        }

        float sfxVol = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        unityAudioSource.volume = Mathf.Clamp01(normalizedSpeed) * sfxVol * slideVolume;
        unityAudioSource.pitch = Mathf.Lerp(0.85f, 1.15f, normalizedSpeed);
    }

    private void StopUnitySlideLoop()
    {
        if (unityAudioSource != null && unityAudioSource.isPlaying && unityAudioSource.clip == tableSlideClip)
        {
            unityAudioSource.Stop();
            unityAudioSource.volume = 1f;
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position, float volumeMultiplier = 1f)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        AudioSource.PlayClipAtPoint(clip, position, volume * volumeMultiplier);
    }

    private void OnDestroy()
    {
        if (isSlideInstanceValid)
        {
            slideInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            slideInstance.release();
        }
        StopUnitySlideLoop();
    }
}
