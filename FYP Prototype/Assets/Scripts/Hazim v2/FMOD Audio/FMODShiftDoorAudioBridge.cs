using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for ShiftDoorTrigger / Industrial Door.
/// Implements SEC C:
/// - Industrial door open (Industrial Door Open.ogg)
/// - Industrial door close (Industrial Door Close.ogg)
/// Attaches to ShiftDoorTrigger without requiring modifications to ShiftDoorTrigger.cs.
/// Automatically hooks into ShiftDoorTrigger.onShiftTriggered.
/// </summary>
[RequireComponent(typeof(ShiftDoorTrigger))]
public class FMODShiftDoorAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - SEC C")]
    [Tooltip("One-shot played when the industrial entrance door triggers / opens.")]
    [SerializeField] private EventReference industrialDoorOpenEvent;

    [Tooltip("One-shot played when the industrial entrance door closes behind the player.")]
    [SerializeField] private EventReference industrialDoorCloseEvent;

    [Header("Door Close Settings")]
    [Tooltip("Delay in seconds after entering before playing the industrial door closing audio.")]
    [SerializeField] private float doorCloseDelay = 1.0f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for industrial door open/close sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float doorVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource component for door audio. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when industrial door opens (e.g. Industrial Door Open.ogg).")]
    [SerializeField] private AudioClip industrialDoorOpenClip;

    [Tooltip("Audio clip played when industrial door closes (e.g. Industrial Door Close.ogg).")]
    [SerializeField] private AudioClip industrialDoorCloseClip;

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

    private ShiftDoorTrigger doorTrigger;

    private void Awake()
    {
        doorTrigger = GetComponent<ShiftDoorTrigger>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 1f;
                unityAudioSource.maxDistance = 25f;
            }
        }

        PreloadClip(industrialDoorOpenClip);
        PreloadClip(industrialDoorCloseClip);

        // Auto-register listener into onShiftTriggered UnityEvent
        if (doorTrigger != null && doorTrigger.onShiftTriggered != null)
        {
            doorTrigger.onShiftTriggered.AddListener(HandleDoorTriggered);
        }
    }

    private void OnDestroy()
    {
        if (doorTrigger != null && doorTrigger.onShiftTriggered != null)
        {
            doorTrigger.onShiftTriggered.RemoveListener(HandleDoorTriggered);
        }
        CancelInvoke(nameof(PlayDoorCloseAudio));
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    public void HandleDoorTriggered()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!industrialDoorOpenEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(industrialDoorOpenEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(doorVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(industrialDoorOpenClip, pos);
        }

        Invoke(nameof(PlayDoorCloseAudio), Mathf.Max(0.1f, doorCloseDelay));
    }

    private void PlayDoorCloseAudio()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!industrialDoorCloseEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(industrialDoorCloseEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(doorVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(industrialDoorCloseClip, pos);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume * doorVolume);
            Debug.Log($"[Audio Bridge] ShiftDoor Clip (Unity): Playing '{clip.name}' (Vol={volume * doorVolume}) on {gameObject.name}");
        }
    }
}
