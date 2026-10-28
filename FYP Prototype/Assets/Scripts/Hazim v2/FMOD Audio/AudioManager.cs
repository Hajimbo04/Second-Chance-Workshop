using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
#if FMOD_UNITY
using FMODUnity;
#endif

public enum AudioChannelType
{
    Master,
    Music,
    SFX
}

/// <summary>
/// Central manager for audio volume, persistence, and routing to both FMOD and Unity Audio.
/// Provides static events, lazy-loading singleton access, and automatic bank synchronization.
/// </summary>
public class AudioManager : MonoBehaviour
{
    private static AudioManager instance;
    public static AudioManager Instance
    {
        get
        {
            if (instance == null)
            {
#if UNITY_2023_1_OR_NEWER
                instance = FindAnyObjectByType<AudioManager>();
#else
                instance = FindFirstObjectByType<AudioManager>();
#endif
                if (instance == null)
                {
                    GameObject go = new GameObject("[AudioManager]");
                    instance = go.AddComponent<AudioManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public const string KEY_MASTER_VOLUME = "Audio_MasterVolume";
    public const string KEY_MUSIC_VOLUME = "Audio_MusicVolume";
    public const string KEY_SFX_VOLUME = "Audio_SFXVolume";

    public const float DEFAULT_MASTER = 1.0f;
    public const float DEFAULT_MUSIC = 0.8f;
    public const float DEFAULT_SFX = 1.0f;

    [Header("Default Volumes")]
    [Range(0f, 1f)] [SerializeField] private float defaultMasterVolume = DEFAULT_MASTER;
    [Range(0f, 1f)] [SerializeField] private float defaultMusicVolume = DEFAULT_MUSIC;
    [Range(0f, 1f)] [SerializeField] private float defaultSFXVolume = DEFAULT_SFX;

    [Header("FMOD Routing - Buses")]
    [Tooltip("Primary FMOD Studio bus path for master volume.")]
    [SerializeField] private string masterBusPath = "bus:/";
    [Tooltip("Primary FMOD Studio bus path for music volume.")]
    [SerializeField] private string musicBusPath = "bus:/Music";
    [Tooltip("Primary FMOD Studio bus path for SFX volume.")]
    [SerializeField] private string sfxBusPath = "bus:/SFX";

    [Header("FMOD Routing - VCAs (Optional / Fallback)")]
    [Tooltip("Optional FMOD VCA path for master volume.")]
    [SerializeField] private string masterVCAPath = "";
    [Tooltip("Optional FMOD VCA path for music volume.")]
    [SerializeField] private string musicVCAPath = "vca:/Music";
    [Tooltip("Optional FMOD VCA path for SFX volume.")]
    [SerializeField] private string sfxVCAPath = "vca:/SFX";

    [Header("Unity Audio Routing (Optional)")]
    [Tooltip("Optional Unity AudioMixer if standard Unity AudioSource routing is utilized.")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private string mixerMasterParam = "MasterVolume";
    [SerializeField] private string mixerMusicParam = "MusicVolume";
    [SerializeField] private string mixerSFXParam = "SFXVolume";

    public float MasterVolume { get; private set; } = DEFAULT_MASTER;
    public float MusicVolume { get; private set; } = DEFAULT_MUSIC;
    public float SFXVolume { get; private set; } = DEFAULT_SFX;
    public bool IsInitialized => isInitialized;

    /// <summary>
    /// Event invoked whenever any audio channel volume changes.
    /// (channel, newVolume)
    /// </summary>
    public static event Action<AudioChannelType, float> OnVolumeChanged;

    /// <summary>
    /// Event invoked once initial audio settings are loaded and applied.
    /// </summary>
    public static event Action OnAudioSettingsLoaded;

    private bool isInitialized = false;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        LoadSettings();
    }

    private void Start()
    {
        // Re-apply volumes once banks and scene dependencies settle
        StartCoroutine(SyncVolumesWhenBanksReady());
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(SyncVolumesWhenBanksReady());
    }

    /// <summary>
    /// Loads saved volume preferences from PlayerPrefs or falls back to defaults.
    /// </summary>
    public void LoadSettings()
    {
        MasterVolume = PlayerPrefs.GetFloat(KEY_MASTER_VOLUME, defaultMasterVolume);
        MusicVolume = PlayerPrefs.GetFloat(KEY_MUSIC_VOLUME, defaultMusicVolume);
        SFXVolume = PlayerPrefs.GetFloat(KEY_SFX_VOLUME, defaultSFXVolume);

        ApplyAllVolumes();
        isInitialized = true;
        OnAudioSettingsLoaded?.Invoke();
    }

    /// <summary>
    /// Resets all audio volumes to their default values and persists them.
    /// </summary>
    public void ResetToDefaults()
    {
        SetMasterVolume(defaultMasterVolume);
        SetMusicVolume(defaultMusicVolume);
        SetSFXVolume(defaultSFXVolume);
    }

    public float GetVolume(AudioChannelType channel)
    {
        switch (channel)
        {
            case AudioChannelType.Master: return MasterVolume;
            case AudioChannelType.Music:  return MusicVolume;
            case AudioChannelType.SFX:    return SFXVolume;
            default: return 1.0f;
        }
    }

    public void SetVolume(AudioChannelType channel, float volume)
    {
        volume = Mathf.Clamp01(volume);
        switch (channel)
        {
            case AudioChannelType.Master:
                SetMasterVolume(volume);
                break;
            case AudioChannelType.Music:
                SetMusicVolume(volume);
                break;
            case AudioChannelType.SFX:
                SetSFXVolume(volume);
                break;
        }
    }

    public void SetMasterVolume(float volume)
    {
        MasterVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_MASTER_VOLUME, MasterVolume);
        PlayerPrefs.Save();

        ApplyMasterVolume(MasterVolume);
        OnVolumeChanged?.Invoke(AudioChannelType.Master, MasterVolume);
    }

    public void SetMusicVolume(float volume)
    {
        MusicVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_MUSIC_VOLUME, MusicVolume);
        PlayerPrefs.Save();

        ApplyMusicVolume(MusicVolume);
        OnVolumeChanged?.Invoke(AudioChannelType.Music, MusicVolume);
    }

    public void SetSFXVolume(float volume)
    {
        SFXVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_SFX_VOLUME, SFXVolume);
        PlayerPrefs.Save();

        ApplySFXVolume(SFXVolume);
        OnVolumeChanged?.Invoke(AudioChannelType.SFX, SFXVolume);
    }

    /// <summary>
    /// Applies all current volumes across audio backends (Unity AudioListener, FMOD Buses/VCAs, Mixer).
    /// </summary>
    public void ApplyAllVolumes()
    {
        ApplyMasterVolume(MasterVolume);
        ApplyMusicVolume(MusicVolume);
        ApplySFXVolume(SFXVolume);
    }

    private void ApplyMasterVolume(float volume)
    {
        // 1. Unity AudioListener volume scaling
        AudioListener.volume = volume;

        // 2. FMOD Master Bus / VCA
        TrySetFMODBusVolume(masterBusPath, volume);
        TrySetFMODVCAVolume(masterVCAPath, volume);

        // 3. Unity AudioMixer if assigned
        SetMixerFloat(mixerMasterParam, volume);
    }

    private void ApplyMusicVolume(float volume)
    {
        // FMOD Music Bus and/or VCA
        bool busSet = TrySetFMODBusVolume(musicBusPath, volume);
        if (!busSet)
        {
            TrySetFMODVCAVolume(musicVCAPath, volume);
        }

        SetMixerFloat(mixerMusicParam, volume);
    }

    private void ApplySFXVolume(float volume)
    {
        // FMOD SFX Bus and/or VCA
        bool busSet = TrySetFMODBusVolume(sfxBusPath, volume);
        if (!busSet)
        {
            TrySetFMODVCAVolume(sfxVCAPath, volume);
        }

        SetMixerFloat(mixerSFXParam, volume);
    }

    private IEnumerator SyncVolumesWhenBanksReady()
    {
        float timer = 0f;
        const float timeout = 3.0f;

        while (timer < timeout)
        {
            if (FMODUnity.RuntimeManager.IsInitialized && FMODUnity.RuntimeManager.HaveMasterBanksLoaded)
            {
                break;
            }
            timer += Time.unscaledDeltaTime;
            yield return null;
        }

        ApplyAllVolumes();
    }

    private bool TrySetFMODBusVolume(string busPath, float volume)
    {
        if (string.IsNullOrEmpty(busPath)) return false;

        try
        {
            if (FMODUnity.RuntimeManager.IsInitialized)
            {
                FMOD.Studio.Bus bus = FMODUnity.RuntimeManager.GetBus(busPath);
                if (bus.isValid())
                {
                    bus.setVolume(volume);
                    return true;
                }
            }
        }
        catch (System.Exception)
        {
            // Bus path does not exist in FMOD project or banks not ready
        }

        return false;
    }

    private bool TrySetFMODVCAVolume(string vcaPath, float volume)
    {
        if (string.IsNullOrEmpty(vcaPath)) return false;

        try
        {
            if (FMODUnity.RuntimeManager.IsInitialized)
            {
                FMOD.Studio.VCA vca = FMODUnity.RuntimeManager.GetVCA(vcaPath);
                if (vca.isValid())
                {
                    vca.setVolume(volume);
                    return true;
                }
            }
        }
        catch (System.Exception)
        {
            // VCA path does not exist in FMOD project
        }

        return false;
    }

    private void SetMixerFloat(string paramName, float linearVolume)
    {
        if (audioMixer == null || string.IsNullOrEmpty(paramName)) return;

        // Convert linear 0..1 to decibels (-80dB to 0dB)
        float clamped = Mathf.Clamp(linearVolume, 0.0001f, 1f);
        float db = Mathf.Log10(clamped) * 20f;
        audioMixer.SetFloat(paramName, db);
    }
}
