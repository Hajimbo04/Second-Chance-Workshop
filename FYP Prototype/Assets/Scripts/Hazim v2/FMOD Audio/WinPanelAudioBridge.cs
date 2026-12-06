using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native audio bridge for the Win Panel.
/// Attach to the Win Panel GameObject. Call PlayWinAudio() when the panel shows.
/// Does NOT require modifications to ShiftTimerManager.
/// </summary>
public class WinPanelAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - Win")]
    public EventReference winLevelEvent;

    [Header("Unity Native Audio (Baseline Comparative)")]
    public AudioClip winLevelClip;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float winVolume = 1f;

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

    /// <summary>
    /// Play the win fanfare. Call this when the Win Panel becomes visible.
    /// </summary>
    public void PlayWinAudio()
    {
        if (IsFMODActive)
        {
            if (!winLevelEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(winLevelEvent);
                float volume = winVolume;
                if (AudioManager.Instance != null)
                {
                    volume *= AudioManager.Instance.SFXVolume;
                }
                instance.setVolume(volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(winLevelClip, winVolume);
        }
    }

    private void PlayUnityClip(AudioClip clip, float volumeMultiplier = 1f)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        AudioSource source = GetComponent<AudioSource>();
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        source.spatialBlend = 0f;
        source.PlayOneShot(clip, volume * volumeMultiplier);
    }
}
