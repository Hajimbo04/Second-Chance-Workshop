using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(DoorTeleportMarker))]
public class FMODDoorTeleportAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when the player teleports through the door marker.")]
    public EventReference teleportEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for teleport sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float teleportVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for teleport sound. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when player teleports.")]
    public AudioClip teleportClip;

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

    private DoorTeleportMarker doorMarker;
    private bool playerWasInRange = false;

    private void Awake()
    {
        doorMarker = GetComponent<DoorTeleportMarker>();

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

        if (teleportClip != null && teleportClip.loadState == AudioDataLoadState.Unloaded)
        {
            teleportClip.LoadAudioData();
        }
    }

    private void Update()
    {
        if (doorMarker == null) return;

        bool playerInRange = doorMarker.enabled && GetPlayerInRange();

        if (playerWasInRange && !playerInRange)
        {
            PlayTeleportSound();
        }

        playerWasInRange = playerInRange;
    }

    private bool GetPlayerInRange()
    {
        var field = typeof(DoorTeleportMarker).GetField("playerInRange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field != null)
        {
            return (bool)field.GetValue(doorMarker);
        }
        return false;
    }

    public void PlayTeleportSound()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!teleportEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(teleportEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(teleportVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(teleportClip, pos, teleportVolume);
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
}