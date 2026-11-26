using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Bridges PlayerToolInventory store/equip actions to FMOD or Unity Native audio.
/// Plays store and equip screwdriver sounds as 2D camera-space one-shots.
/// Subscribes to PlayerToolInventory events; does not modify PlayerToolInventory.cs.
/// </summary>
[RequireComponent(typeof(PlayerToolInventory))]
public class PlayerToolInventoryAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot FMOD event played when a screwdriver is stored into inventory (I key).")]
    [SerializeField] private EventReference storeSoundEvent;

    [Tooltip("One-shot FMOD event played when a screwdriver is equipped (keys 3-6).")]
    [SerializeField] private EventReference equipSoundEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for store sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float storeVolume = 1f;
    [Tooltip("Volume multiplier for equip sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float equipVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("Unity clip played when a screwdriver is stored into inventory.")]
    [SerializeField] private AudioClip storeSoundClip;
    [Tooltip("Unity clip played when a screwdriver is equipped.")]
    [SerializeField] private AudioClip equipSoundClip;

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

    private PlayerToolInventory inventory;
    private AudioSource unityOneShotSource;

    private void Awake()
    {
        inventory = GetComponent<PlayerToolInventory>();
        if (inventory == null)
        {
            inventory = PlayerToolInventory.Instance;
        }

        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.volume = 1f;

        PreloadClip(storeSoundClip);
        PreloadClip(equipSoundClip);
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
        if (inventory != null)
        {
            inventory.OnInventoryChanged += HandleStoreHeldTool;
            inventory.OnEquippedChanged += HandleEquippedChanged;
        }
    }

    private void OnDisable()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= HandleStoreHeldTool;
            inventory.OnEquippedChanged -= HandleEquippedChanged;
        }
    }

    private void HandleStoreHeldTool()
    {
        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!storeSoundEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(storeSoundEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(storeVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(storeSoundClip, pos, storeVolume);
        }
    }

    private void HandleEquippedChanged(ScrewdriverType newType)
    {
        // Only play when equipping a different type, not when unequipping (None).
        if (newType == ScrewdriverType.None) return;

        Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;

        if (IsFMODActive)
        {
            if (!equipSoundEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(equipSoundEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(equipVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(equipSoundClip, pos, equipVolume);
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

        if (unityOneShotSource == null)
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
            unityOneShotSource.spatialBlend = 0f;
        }

        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 0f;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume * volumeMultiplier);
    }
}
