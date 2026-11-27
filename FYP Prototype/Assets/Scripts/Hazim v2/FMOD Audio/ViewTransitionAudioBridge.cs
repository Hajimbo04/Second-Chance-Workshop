using UnityEngine;
using FMODUnity;

public class ViewTransitionAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when any view transition occurs (enter or exit).")]
    [SerializeField] private EventReference transitionEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for transition sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float transitionVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for Unity native audio. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played for view transitions.")]
    [SerializeField] private AudioClip transitionClip;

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

    private AudioSource unityOneShotSource;

    private void Awake()
    {
        if (unityAudioSource != null)
        {
            unityOneShotSource = unityAudioSource;
        }
        else
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
            unityOneShotSource.spatialBlend = 0f;
            unityOneShotSource.volume = 1f;
        }

        PreloadClip(transitionClip);
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    public void PlayTransitionSound()
    {
        if (IsFMODActive)
        {
            if (!transitionEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(transitionEvent);
                instance.setVolume(GetEffectiveVolume());
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(transitionClip, transitionVolume);
        }
    }

    private float GetEffectiveVolume()
    {
        float globalSFX = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (globalSFX <= 0.001f) globalSFX = 1.0f;
        return globalSFX * transitionVolume;
    }

    private void PlayUnityClip(AudioClip clip, float volumeMultiplier)
    {
        if (clip == null) return;

        float volume = GetEffectiveVolume();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        if (unityOneShotSource != null)
        {
            unityOneShotSource.volume = 1f;
            unityOneShotSource.spatialBlend = 0f;
            unityOneShotSource.mute = false;
            unityOneShotSource.PlayOneShot(clip, volume);
        }
    }
}