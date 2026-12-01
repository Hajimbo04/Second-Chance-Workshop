using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Self-contained audio bridge for player contact with traffic actors.
/// Listens on the same trigger collider as TrafficPlayerContact without modifying it.
/// </summary>
[RequireComponent(typeof(TrafficPlayerContact))]
public class TrafficContactAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot played when the player makes contact with a vehicle/pedestrian.")]
    [SerializeField] private EventReference contactEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for contact one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float contactVolume = 1f;

    [Header("Cooldown")]
    [Tooltip("Minimum seconds between contact sounds for the same player.")]
    [Min(0f)] public float hitCooldown = 1.5f;

    [Header("3D Attributes")]
    [Tooltip("Minimum distance for 3D attenuation.")]
    [Min(0f)] public float minDistance = 1f;
    [Tooltip("Maximum distance for 3D attenuation.")]
    [Min(0f)] public float maxDistance = 25f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("One-shot clip played when the player makes contact.")]
    [SerializeField] private AudioClip contactClip;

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

    private FirstPersonController lastPlayer;
    private float nextAllowedHit;

    // Dedicated one-shot source so contact audio is never cut by other sources.
    private AudioSource unityOneShotSource;

    private void Awake()
    {
        unityOneShotSource = gameObject.AddComponent<AudioSource>();
        unityOneShotSource.playOnAwake = false;
        unityOneShotSource.spatialBlend = 1f;
        unityOneShotSource.minDistance = minDistance;
        unityOneShotSource.maxDistance = maxDistance;
        unityOneShotSource.volume = 1f;

        PreloadClip(contactClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void OnTriggerEnter(Collider other) { TryContact(other); }
    private void OnTriggerStay(Collider other) { TryContact(other); }

    private void TryContact(Collider other)
    {
        if (other == null || !isActiveAndEnabled || Time.timeScale <= 0f) return;

        var player = other.GetComponentInParent<FirstPersonController>();
        if (player == null || !player.isActiveAndEnabled || !player.canMove) return;

        var timer = ShiftTimerManager.Instance;
        if (timer != null && timer.CurrentState != ShiftTimerManager.ShiftState.Active &&
            timer.CurrentState != ShiftTimerManager.ShiftState.NotStarted) return;

        if (player == lastPlayer && Time.time < nextAllowedHit) return;

        lastPlayer = player;
        nextAllowedHit = Time.time + Mathf.Max(0.1f, hitCooldown);

        PlayContact();
    }

    private void PlayContact()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (contactEvent.IsNull) return;
            var instance = RuntimeManager.CreateInstance(contactEvent);
            instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
            instance.setVolume(contactVolume);
            instance.start();
            instance.release();
        }
        else
        {
            PlayUnityClip(contactClip, pos, contactVolume);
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
        }

        unityOneShotSource.transform.position = position;
        unityOneShotSource.volume = 1f;
        unityOneShotSource.spatialBlend = 1f;
        unityOneShotSource.minDistance = minDistance;
        unityOneShotSource.maxDistance = maxDistance;
        unityOneShotSource.mute = false;
        unityOneShotSource.PlayOneShot(clip, volume * volumeMultiplier);
        Debug.Log($"[Audio Bridge] Traffic Contact Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {unityOneShotSource.gameObject.name}");
    }

    private void OnDisable()
    {
        lastPlayer = null;
    }
}