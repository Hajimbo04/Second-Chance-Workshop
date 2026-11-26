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

public enum AudioBackend
{
    FMOD = 0,
    UnityNative = 1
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
    public const string KEY_AUDIO_BACKEND = "Audio_BackendType";

    public const float DEFAULT_MASTER = 1.0f;
    public const float DEFAULT_MUSIC = 0.8f;
    public const float DEFAULT_SFX = 1.0f;

    [Header("A/B Comparative Testing Engine")]
    [Tooltip("Default audio backend for comparative testing (FMOD HD Procedural vs Unity Native Audio).")]
    [SerializeField] private AudioBackend defaultBackend = AudioBackend.FMOD;
    [Tooltip("Global hotkey to toggle between FMOD and Unity Native Audio in real-time mid-game.")]
    [SerializeField] private KeyCode toggleBackendKey = KeyCode.P;
    [Tooltip("Display a visual indicator banner on screen when switching backends.")]
    [SerializeField] private bool showOnScreenNotification = true;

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

    [Header("Unity Music Source (Optional)")]
    [Tooltip("Assign the Unity AudioSource used for music playback in Unity Native mode.")]
    [SerializeField] private AudioSource musicSource;

#if FMOD_UNITY
    [Header("FMOD Music Event (Optional)")]
    [Tooltip("FMOD event reference for music playback in FMOD mode.")]
    [SerializeField] private EventReference musicEvent;

    private EventInstance musicInstance;
#endif
    private bool isMusicPlaying = false;

    public AudioBackend CurrentBackend { get; private set; } = AudioBackend.FMOD;
    public float MasterVolume { get; private set; } = DEFAULT_MASTER;
    public float MusicVolume { get; private set; } = DEFAULT_MUSIC;
    public float SFXVolume { get; private set; } = DEFAULT_SFX;
    public bool IsInitialized => isInitialized;

    /// <summary>
    /// Event invoked whenever the audio backend is switched (FMOD vs UnityNative).
    /// </summary>
    public static event Action<AudioBackend> OnAudioBackendChanged;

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
    private float notificationTimer = 0f;
    private string notificationText = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance == null)
        {
            _ = Instance;
        }
    }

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

    private void Update()
    {
        if (Input.GetKeyDown(toggleBackendKey))
        {
            ToggleAudioBackend();
        }
    }

    private void LateUpdate()
    {
        EnsureActiveAudioListener();
    }

    /// <summary>
    /// Automatically ensures that whichever camera is currently active in the scene (e.g. Workbench Camera, Player Camera)
    /// has an enabled AudioListener, preventing Unity Native Audio from dropping silent when switching views.
    /// </summary>
    public void EnsureActiveAudioListener()
    {
        AudioListener activeListener = null;
#if UNITY_2023_1_OR_NEWER
        activeListener = FindAnyObjectByType<AudioListener>();
#else
        activeListener = FindFirstObjectByType<AudioListener>();
#endif

        if (activeListener == null || !activeListener.isActiveAndEnabled)
        {
            Camera[] allCameras = Camera.allCameras;
            foreach (Camera cam in allCameras)
            {
                if (cam != null && cam.gameObject.activeInHierarchy)
                {
                    AudioListener al = cam.GetComponent<AudioListener>();
                    if (al != null)
                    {
                        al.enabled = true;
                        activeListener = al;
                        Debug.Log($"[AudioManager] Enabled AudioListener on active camera: {cam.name}");
                        break;
                    }
                    else
                    {
                        activeListener = cam.gameObject.AddComponent<AudioListener>();
                        Debug.Log($"[AudioManager] Added AudioListener to active camera: {cam.name}");
                        break;
                    }
                }
            }

            if (activeListener == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    activeListener = mainCam.GetComponent<AudioListener>();
                    if (activeListener == null) activeListener = mainCam.gameObject.AddComponent<AudioListener>();
                    activeListener.enabled = true;
                }
            }
        }

        if (AudioListener.volume <= 0.001f && MasterVolume > 0.001f)
        {
            AudioListener.volume = MasterVolume;
        }

        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }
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

    public void PrepareForSceneRetry()
    {
        AudioListener.pause = false;
        StopFmodMusic(); // Reset the persistent manager's music flag before restarting it.
        if (musicSource != null) musicSource.Stop();
#if FMOD_UNITY
        if (!FMODUnity.RuntimeManager.IsInitialized) return;
        try
        {
            var master = FMODUnity.RuntimeManager.GetBus("bus:/");
            master.setPaused(false);
            master.stopAllEvents(FMOD.Studio.STOP_MODE.IMMEDIATE);
            // Snapshots are not routed through mixer buses; stop them explicitly.
            FMODUnity.RuntimeManager.StudioSystem.getBankList(out FMOD.Studio.Bank[] banks);
            foreach (var bank in banks)
            {
                bank.getEventList(out FMOD.Studio.EventDescription[] events);
                foreach (var description in events)
                {
                    description.isSnapshot(out bool snapshot);
                    if (!snapshot) continue;
                    description.getInstanceList(out FMOD.Studio.EventInstance[] instances);
                    foreach (var instance in instances) instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                }
            }
            FMODUnity.RuntimeManager.StudioSystem.flushCommands();
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"[AudioManager] Retry audio cleanup: {exception.Message}", this);
        }
#endif
        // HandleSceneLoaded reapplies saved volumes/routing and restarts music.
    }
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(SyncVolumesWhenBanksReady());
    }

    /// <summary>
    /// Loads saved volume preferences and audio backend from PlayerPrefs or falls back to defaults.
    /// </summary>
    public void LoadSettings()
    {
        MasterVolume = PlayerPrefs.GetFloat(KEY_MASTER_VOLUME, defaultMasterVolume);
        MusicVolume = PlayerPrefs.GetFloat(KEY_MUSIC_VOLUME, defaultMusicVolume);
        SFXVolume = PlayerPrefs.GetFloat(KEY_SFX_VOLUME, defaultSFXVolume);
        CurrentBackend = (AudioBackend)PlayerPrefs.GetInt(KEY_AUDIO_BACKEND, (int)defaultBackend);

        ApplyAllVolumes();
        ApplyBackendRouting();
        isInitialized = true;
        OnAudioSettingsLoaded?.Invoke();
    }

    /// <summary>
    /// Toggles between FMOD HD Procedural Audio and Unity Native AudioSource.
    /// </summary>
    public void ToggleAudioBackend()
    {
        AudioBackend newBackend = (CurrentBackend == AudioBackend.FMOD) ? AudioBackend.UnityNative : AudioBackend.FMOD;
        SetAudioBackend(newBackend);
    }

    /// <summary>
    /// Sets the active audio engine backend and saves preference.
    /// </summary>
    public void SetAudioBackend(AudioBackend backend)
    {
        CurrentBackend = backend;
        PlayerPrefs.SetInt(KEY_AUDIO_BACKEND, (int)CurrentBackend);
        PlayerPrefs.Save();

        ApplyBackendRouting();

        notificationText = (CurrentBackend == AudioBackend.FMOD)
            ? "[A/B Test] Audio Engine: FMOD HD Procedural"
            : "[A/B Test] Audio Engine: Unity Native AudioSource";
        notificationTimer = 3.0f;

        OnAudioBackendChanged?.Invoke(CurrentBackend);
        Debug.Log($"[AudioManager] Switched Audio Backend to: {CurrentBackend}");
    }

    /// <summary>
    /// Routes audio behavior based on active backend.
    /// In Unity Native mode, mutes FMOD Master Bus so FMOD events do not double-play.
    /// </summary>
    public void ApplyBackendRouting()
    {
        bool muteFMOD = (CurrentBackend == AudioBackend.UnityNative);
        TrySetFMODBusMute(masterBusPath, muteFMOD);

        // Ensure only one engine plays music
        switch (CurrentBackend)
        {
            case AudioBackend.UnityNative:
                StopFmodMusic();
                if (musicSource != null)
                {
                    if (!musicSource.isPlaying) musicSource.Play();
                    musicSource.volume = MusicVolume;
                }
                break;
            case AudioBackend.FMOD:
                if (musicSource != null && musicSource.isPlaying) musicSource.Stop();
                PlayFmodMusic();
                break;
        }
    }

    private void OnGUI()
    {
        if (!showOnScreenNotification || notificationTimer <= 0f) return;

        notificationTimer -= Time.unscaledDeltaTime;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.fontSize = 14;
        boxStyle.fontStyle = FontStyle.Bold;
        boxStyle.alignment = TextAnchor.MiddleCenter;
        boxStyle.normal.textColor = (CurrentBackend == AudioBackend.FMOD)
            ? new Color(0.2f, 0.95f, 1f)
            : new Color(1f, 0.88f, 0.25f);

        float width = 430f;
        float height = 40f;
        float x = (Screen.width - width) / 2f;
        float y = 20f;

        GUI.Box(new Rect(x, y, width, height), notificationText, boxStyle);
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
        // Unity Native: drive the assigned AudioSource directly
        if (CurrentBackend == AudioBackend.UnityNative && musicSource != null)
        {
            musicSource.volume = volume;
        }

#if FMOD_UNITY
        // FMOD: drive the music event instance directly
        if (CurrentBackend == AudioBackend.FMOD && isMusicPlaying)
        {
            try
            {
                musicInstance.setVolume(volume);
            }
            catch { }
        }
#endif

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

    /// <summary>
    /// Starts the FMOD music event instance (looping). Called when FMOD backend is active.
    /// </summary>
    private void PlayFmodMusic()
    {
#if FMOD_UNITY
        if (musicEvent.IsNull) return;
        if (isMusicPlaying) return;

        try
        {
            musicInstance = FMODUnity.RuntimeManager.CreateInstance(musicEvent);
            musicInstance.setVolume(MusicVolume);
            musicInstance.start();
            isMusicPlaying = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] Failed to start FMOD music event: {e.Message}");
        }
#endif
    }

    /// <summary>
    /// Stops the FMOD music event instance. Called when switching away from FMOD backend.
    /// </summary>
    private void StopFmodMusic()
    {
#if FMOD_UNITY
        if (!isMusicPlaying) return;

        try
        {
            musicInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            musicInstance.release();
        }
        catch { }

        isMusicPlaying = false;
#endif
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
        ApplyBackendRouting();
    }

    private bool TrySetFMODBusMute(string busPath, bool mute)
    {
        if (string.IsNullOrEmpty(busPath)) return false;

        try
        {
            if (FMODUnity.RuntimeManager.IsInitialized)
            {
                FMOD.Studio.Bus bus = FMODUnity.RuntimeManager.GetBus(busPath);
                if (bus.isValid())
                {
                    bus.setMute(mute);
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
