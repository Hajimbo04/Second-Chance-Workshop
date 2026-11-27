using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for the electric box power-up.
/// Attaches to the same GameObject as ElectricBoxAssemblyController.
/// Does NOT require modifications to ElectricBoxAssemblyController.
///
/// Plays the "ElectricPanelPowerUp" sound once all required parts are installed
/// (when the assembly transitions to repaired). Replays if the box is repaired
/// again after a part is removed, since onPowerRestored fires on each
/// false -&gt; true transition.
/// </summary>
[DisallowMultipleComponent]
public class ElectricBoxPowerAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot event played when the electric box is fully repaired (power restored).")]
    [SerializeField] private EventReference powerRestoredEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD HD audio. Disable for Unity Native Audio baseline.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for the power-up one-shot (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float powerRestoredVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource component for Unity native audio playback. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Power-up clip played when the electric box is fully repaired.")]
    [SerializeField] private AudioClip powerRestoredClip;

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

    private ElectricBoxAssemblyController assembly;

    private void Awake()
    {
        if (assembly == null) assembly = GetComponent<ElectricBoxAssemblyController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
            }
        }
        unityAudioSource.spatialBlend = 1f; // 3D positional at the box
        unityAudioSource.volume = 1f;

        PreloadClip(powerRestoredClip);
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
        if (assembly == null) assembly = GetComponent<ElectricBoxAssemblyController>();
        if (assembly != null)
        {
            assembly.onPowerRestored.AddListener(HandlePowerRestored);
        }
    }

    private void OnDisable()
    {
        if (assembly != null)
        {
            assembly.onPowerRestored.RemoveListener(HandlePowerRestored);
        }
    }

    private void HandlePowerRestored()
    {
        if (IsFMODActive)
        {
            if (!powerRestoredEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(powerRestoredEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
                instance.setVolume(powerRestoredVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(powerRestoredClip, transform.position, powerRestoredVolume);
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

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
        }

        unityAudioSource.transform.position = position;
        unityAudioSource.volume = 1f;
        unityAudioSource.spatialBlend = 1f;
        unityAudioSource.mute = false;
        unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
        Debug.Log($"[Audio Bridge] ElectricBox Power (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
    }
}