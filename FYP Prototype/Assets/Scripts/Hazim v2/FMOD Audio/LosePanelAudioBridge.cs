using UnityEngine;
using FMODUnity;
using FMOD.Studio;


public class LosePanelAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - Lose")]
    public EventReference loseLevelEvent;

    [Header("Unity Native Audio (Baseline Comparative)")]
    public AudioClip loseLevelClip;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float loseVolume = 1f;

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

    public void PlayLoseAudio()
    {
        if (IsFMODActive)
        {
            if (!loseLevelEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(loseLevelEvent);
                float volume = loseVolume;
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
            PlayUnityClip(loseLevelClip, loseVolume);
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
