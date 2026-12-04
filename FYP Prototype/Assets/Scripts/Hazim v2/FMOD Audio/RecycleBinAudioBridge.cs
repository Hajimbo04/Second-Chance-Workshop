using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for the Recycle Bin trash zone.
/// Plays a discard one-shot when a carried item is thrown away.
///
/// Self-contained: attaches to the WorkshopDropZone (isTrashBin) and detects the
/// trash discard without modifying PlayerCarryController or WorkshopDropZone.
/// Detection relies on the trash branch being the only place that disables an
/// active ItemPickupController component (ItemPickupController.enabled = false).
/// </summary>
[RequireComponent(typeof(WorkshopDropZone))]
public class RecycleBinAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot FMOD event played when an item is discarded into the recycle bin.")]
    [SerializeField] private EventReference trashEvent;

    [Header("Detection Settings")]
    [Tooltip("Maximum distance from this bin for a disabled ItemPickupController to count as a trash discard.")]
    [SerializeField] private float detectionRadius = 3f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for the trash discard sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float trashVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for trash discard audio. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when an item is discarded into the recycle bin (Unity baseline).")]
    [SerializeField] private AudioClip trashClip;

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

    private WorkshopDropZone dropZone;
    private ItemPickupController lastTrashedItem;

    private void Awake()
    {
        dropZone = GetComponent<WorkshopDropZone>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 1f;
                unityAudioSource.maxDistance = 20f;
            }
        }

        PreloadClip(trashClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void Update()
    {
        DetectTrashDiscard();
    }

    private void DetectTrashDiscard()
    {
        if (dropZone != null && !dropZone.isTrashBin) return;

        ItemPickupController[] all = FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None);
        float radiusSqr = detectionRadius * detectionRadius;
        Vector3 binPos = transform.position;

        for (int i = 0; i < all.Length; i++)
        {
            ItemPickupController ic = all[i];
            if (ic == null || ic.enabled) continue;
            if (!ic.gameObject.activeInHierarchy) continue;
            if (ic == lastTrashedItem) continue;
            if ((ic.transform.position - binPos).sqrMagnitude > radiusSqr) continue;

            lastTrashedItem = ic;
            PlayTrashSound(binPos);
            return;
        }
    }

    public void PlayTrashSound(Vector3 worldPos)
    {
        if (IsFMODActive)
        {
            if (!trashEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(trashEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(worldPos));
                instance.setVolume(trashVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(trashClip, worldPos, trashVolume);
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

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
            Debug.Log($"[Audio Bridge] RecycleBin Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
    }
}