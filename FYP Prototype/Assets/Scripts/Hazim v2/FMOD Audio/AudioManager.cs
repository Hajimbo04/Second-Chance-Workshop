using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
#if FMOD_UNITY
using FMODUnity;
using FMOD.Studio;
#endif

public enum AudioChannelType
{
    Master,
    Music,
    SFX,
    Ambience
}

public enum AudioBackend
{
    FMOD = 0,
    UnityNative = 1
}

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
    public const string KEY_AMBIENCE_VOLUME = "Audio_AmbienceVolume";
    public const string KEY_AUDIO_BACKEND = "Audio_BackendType";

    public const float DEFAULT_MASTER = 1.0f;
    public const float DEFAULT_MUSIC = 0.8f;
    public const float DEFAULT_SFX = 1.0f;
    public const float DEFAULT_AMBIENCE = 0.6f;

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
    [Range(0f, 1f)] [SerializeField] private float defaultAmbienceVolume = DEFAULT_AMBIENCE;

    [Header("FMOD Routing - Buses")]
    [Tooltip("Primary FMOD Studio bus path for master volume.")]
    [SerializeField] private string masterBusPath = "bus:/";
    [Tooltip("Primary FMOD Studio bus path for music volume.")]
    [SerializeField] private string musicBusPath = "bus:/Music";
    [Tooltip("Primary FMOD Studio bus path for SFX volume.")]
    [SerializeField] private string sfxBusPath = "bus:/SFX";
    [Tooltip("Optional FMOD Studio bus path for ambience volume.")]
    [SerializeField] private string ambienceBusPath = "";

    [Header("FMOD Routing - VCAs (Optional / Fallback)")]
    [Tooltip("Optional FMOD VCA path for master volume.")]
    [SerializeField] private string masterVCAPath = "";
    [Tooltip("Optional FMOD VCA path for music volume.")]
    [SerializeField] private string musicVCAPath = "vca:/Music";
    [Tooltip("Optional FMOD VCA path for SFX volume.")]
    [SerializeField] private string sfxVCAPath = "vca:/SFX";
    [Tooltip("Optional FMOD VCA path for ambience volume.")]
    [SerializeField] private string ambienceVCAPath = "";

    [Header("Unity Audio Routing (Optional)")]
    [Tooltip("Optional Unity AudioMixer if standard Unity AudioSource routing is utilized.")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private string mixerMasterParam = "MasterVolume";
    [SerializeField] private string mixerMusicParam = "MusicVolume";
    [SerializeField] private string mixerSFXParam = "SFXVolume";
    [SerializeField] private string mixerAmbienceParam = "AmbienceVolume";

    [Header("Unity Music Clip (Optional)")]
    [Tooltip("Audio clip slot for in-game music playback in Unity Native mode.")]
    [SerializeField] private AudioClip musicClip;
    [Range(0f, 2f)] [Tooltip("Base volume multiplier applied on top of the in-game music slider.")]
    [SerializeField] private float musicBaseVolume = 1f;

    [Header("Unity Menu Music Clip (Optional)")]
    [Tooltip("Audio clip slot for main menu music playback in Unity Native mode.")]
    [SerializeField] private AudioClip menuMusicClip;
    [Range(0f, 2f)] [Tooltip("Base volume multiplier applied on top of the in-game menu music slider.")]
    [SerializeField] private float menuMusicBaseVolume = 1f;

    [Header("Unity Ambience Clip (Optional)")]
    [Tooltip("Audio clip slot for ambience playback in Unity Native mode.")]
    [SerializeField] private AudioClip ambienceClip;
    [Range(0f, 2f)] [Tooltip("Base volume multiplier applied on top of the in-game ambience slider.")]
    [SerializeField] private float ambienceBaseVolume = 1f;

#if FMOD_UNITY
    [Header("FMOD Music Event - Game (Optional)")]
    [Tooltip("FMOD event reference for in-game music playback in FMOD mode.")]
    [SerializeField] private EventReference musicEvent;

    [Header("FMOD Music Event - Menu (Optional)")]
    [Tooltip("FMOD event reference for main menu music playback in FMOD mode.")]
    [SerializeField] private EventReference menuMusicEvent;

    [Header("FMOD Ambience Event (Optional)")]
    [Tooltip("FMOD event reference for ambience playback in FMOD mode.")]
    [SerializeField] private EventReference ambienceEvent;

    private EventInstance musicInstance;
    private EventInstance menuMusicInstance;
    private EventInstance ambienceInstance;
#endif
    private bool isMusicPlaying = false;
    private bool isMenuMusicPlaying = false;
    private bool isAmbiencePlaying = false;
    private bool isMenuScene = true;

    // Ephemeral Unity-native sources created on the DontDestroyOnLoad manager so they survive scene/day changes
    private AudioSource _musicSourceInstance;
    private AudioSource _menuMusicSourceInstance;
    private AudioSource _ambienceSourceInstance;

    public AudioSource AmbienceSource => _ambienceSourceInstance;
    public AudioBackend CurrentBackend { get; private set; } = AudioBackend.FMOD;
    private AudioBackend lastAppliedBackend = AudioBackend.FMOD;
    public float MasterVolume { get; private set; } = DEFAULT_MASTER;
    public float MusicVolume { get; private set; } = DEFAULT_MUSIC;
    public float SFXVolume { get; private set; } = DEFAULT_SFX;
    public float AmbienceVolume { get; private set; } = DEFAULT_AMBIENCE;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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
            // Transfer Inspector references from scene instance to auto-created empty instance
            if (IsAutoCreatedEmpty(instance) && HasInspectorAssignments(this))
            {
                TransferInspectorReferences(this, instance);
            }
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        isMenuScene = SceneManager.GetActiveScene().name == "Main_Menu";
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
        StopFmodMenuMusic(); // Reset the persistent manager's menu music flag before restarting it.
        StopFmodAmbience(); // Reset the persistent manager's ambience flag before restarting it.
        StopUnitySource(ref _musicSourceInstance);
        StopUnitySource(ref _menuMusicSourceInstance);
        StopUnitySource(ref _ambienceSourceInstance);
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
        isMenuScene = (scene.name == "Main_Menu");
        StartCoroutine(SyncVolumesWhenBanksReady());
        PlayMusic(isMenuScene);
    }

    /// <summary>
    /// Loads saved volume preferences and audio backend from PlayerPrefs or falls back to defaults.
    /// </summary>
    public void LoadSettings()
    {
        MasterVolume = PlayerPrefs.GetFloat(KEY_MASTER_VOLUME, defaultMasterVolume);
        MusicVolume = PlayerPrefs.GetFloat(KEY_MUSIC_VOLUME, defaultMusicVolume);
        SFXVolume = PlayerPrefs.GetFloat(KEY_SFX_VOLUME, defaultSFXVolume);
        AmbienceVolume = PlayerPrefs.GetFloat(KEY_AMBIENCE_VOLUME, defaultAmbienceVolume);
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
        GranularSynthDSP.NotifyBackendChanged(CurrentBackend);
        Debug.Log($"[AudioManager] Switched Audio Backend to: {CurrentBackend}");
    }

    /// <summary>
    /// Routes audio behavior based on active backend.
    /// In Unity Native mode, mutes FMOD Master Bus so FMOD events do not double-play.
    /// </summary>
    public void ApplyBackendRouting()
    {
        bool backendChanged = (lastAppliedBackend != CurrentBackend);
        lastAppliedBackend = CurrentBackend;

        bool muteFMOD = (CurrentBackend == AudioBackend.UnityNative);
        if (backendChanged)
        {
            TrySetFMODBusMute(masterBusPath, muteFMOD);
        }

        // Ensure only one engine plays music
        switch (CurrentBackend)
        {
            case AudioBackend.UnityNative:
                StopFmodMusic();
                StopFmodMenuMusic();
                PlayMusicUnity(isMenuScene);
                break;
            case AudioBackend.FMOD:
                StopUnitySource(ref _musicSourceInstance);
                StopUnitySource(ref _menuMusicSourceInstance);
                PlayMusicFmod(isMenuScene);
                break;
        }

        // Handle ambience with crossfade
        StartCoroutine(CrossfadeAmbience(1.5f));
    }

    private AudioSource EnsureUnitySource(ref AudioSource slot, AudioClip clip, bool loop, string slotName)
    {
        if (slot == null)
        {
            GameObject go = new GameObject($"[UnityAudioSlot] {slotName}");
            go.transform.SetParent(transform, false);
            slot = go.AddComponent<AudioSource>();
            slot.loop = loop;
            slot.playOnAwake = false;
        }
        if (slot.clip != clip) slot.clip = clip;
        return slot;
    }

    private void StopUnitySource(ref AudioSource slot)
    {
        if (slot != null)
        {
            slot.Stop();
            slot.clip = null;
        }
    }

    private void ReleaseUnitySource(ref AudioSource slot)
    {
        if (slot != null)
        {
            slot.Stop();
            slot.clip = null;
            GameObject.Destroy(slot.gameObject);
            slot = null;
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
        SetAmbienceVolume(defaultAmbienceVolume);
    }

    public float GetVolume(AudioChannelType channel)
    {
        switch (channel)
        {
            case AudioChannelType.Master: return MasterVolume;
            case AudioChannelType.Music:  return MusicVolume;
            case AudioChannelType.SFX:    return SFXVolume;
            case AudioChannelType.Ambience: return AmbienceVolume;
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
            case AudioChannelType.Ambience:
                SetAmbienceVolume(volume);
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

    public void SetAmbienceVolume(float volume)
    {
        AmbienceVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_AMBIENCE_VOLUME, AmbienceVolume);
        PlayerPrefs.Save();

        ApplyAmbienceVolume(AmbienceVolume);
        OnVolumeChanged?.Invoke(AudioChannelType.Ambience, AmbienceVolume);
    }

    /// <summary>
    /// Applies all current volumes across audio backends (Unity AudioListener, FMOD Buses/VCAs, Mixer).
    /// </summary>
    public void ApplyAllVolumes()
    {
        ApplyMasterVolume(MasterVolume);
        ApplyMusicVolume(MusicVolume);
        ApplySFXVolume(SFXVolume);
        ApplyAmbienceVolume(AmbienceVolume);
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
        // Unity Native: drive the ephemeral audio clip slot sources directly
        if (CurrentBackend == AudioBackend.UnityNative)
        {
            if (_musicSourceInstance != null) _musicSourceInstance.volume = volume * musicBaseVolume;
            if (_menuMusicSourceInstance != null) _menuMusicSourceInstance.volume = volume * menuMusicBaseVolume;
        }

#if FMOD_UNITY
        // FMOD: drive the music event instances directly
        if (CurrentBackend == AudioBackend.FMOD)
        {
            if (isMusicPlaying)
            {
                try { musicInstance.setVolume(volume); }
                catch { }
            }
            if (isMenuMusicPlaying)
            {
                try { menuMusicInstance.setVolume(volume); }
                catch { }
            }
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

    private void ApplyAmbienceVolume(float volume)
    {
        // Unity Native: drive the ephemeral ambience clip slot source directly
        if (CurrentBackend == AudioBackend.UnityNative && _ambienceSourceInstance != null)
        {
            _ambienceSourceInstance.volume = volume * ambienceBaseVolume;
        }

#if FMOD_UNITY
        // FMOD: drive the ambience event instance directly
        if (CurrentBackend == AudioBackend.FMOD && isAmbiencePlaying)
        {
            try
            {
                ambienceInstance.setVolume(volume);
            }
            catch { }
        }
#endif

        // FMOD Ambience Bus and/or VCA
        bool busSet = TrySetFMODBusVolume(ambienceBusPath, volume);
        if (!busSet)
        {
            TrySetFMODVCAVolume(ambienceVCAPath, volume);
        }

        SetMixerFloat(mixerAmbienceParam, volume);
    }

    /// <summary>
    /// Starts the FMOD music event instance (looping). Called when FMOD backend is active.
    /// </summary>
    private void PlayFmodMusic(EventReference musicEventRef)
    {
#if FMOD_UNITY
        if (musicEventRef.IsNull) return;
        if (isMusicPlaying) return;

        try
        {
            musicInstance = FMODUnity.RuntimeManager.CreateInstance(musicEventRef);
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

    private void PlayFmodMenuMusic()
    {
#if FMOD_UNITY
        if (menuMusicEvent.IsNull) return;
        if (isMenuMusicPlaying) return;

        try
        {
            menuMusicInstance = FMODUnity.RuntimeManager.CreateInstance(menuMusicEvent);
            menuMusicInstance.setVolume(MusicVolume);
            menuMusicInstance.start();
            isMenuMusicPlaying = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] Failed to start FMOD menu music event: {e.Message}");
        }
#endif
    }

    private void PlayMusicFmod(bool isMenu)
    {
#if FMOD_UNITY
        if (isMenu)
        {
            StopFmodMusic();
            PlayFmodMenuMusic();
        }
        else
        {
            StopFmodMenuMusic();
            PlayFmodMusic(musicEvent);
        }
#endif
    }

    private void PlayMusicUnity(bool isMenu)
    {
        // Always stop all Unity music sources first so no stale source survives
        // a menu<->game switch or a backend switch (prevents double audio).
        StopUnitySource(ref _musicSourceInstance);
        StopUnitySource(ref _menuMusicSourceInstance);

        if (isMenu)
        {
            if (menuMusicClip != null)
            {
                _menuMusicSourceInstance = EnsureUnitySource(ref _menuMusicSourceInstance, menuMusicClip, true, "MenuMusic");
                _menuMusicSourceInstance.volume = MusicVolume * menuMusicBaseVolume;
                if (!_menuMusicSourceInstance.isPlaying) _menuMusicSourceInstance.Play();
            }
        }
        else
        {
            if (musicClip != null)
            {
                _musicSourceInstance = EnsureUnitySource(ref _musicSourceInstance, musicClip, true, "Music");
                _musicSourceInstance.volume = MusicVolume * musicBaseVolume;
                if (!_musicSourceInstance.isPlaying) _musicSourceInstance.Play();
            }
        }
    }

    public void PlayMusic(bool isMenu)
    {
        isMenuScene = isMenu;
        if (CurrentBackend == AudioBackend.FMOD)
        {
            PlayMusicFmod(isMenu);
        }
        else
        {
            PlayMusicUnity(isMenu);
        }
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

    private void StopFmodMenuMusic()
    {
#if FMOD_UNITY
        if (!isMenuMusicPlaying) return;

        try
        {
            menuMusicInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            menuMusicInstance.release();
        }
        catch { }

        isMenuMusicPlaying = false;
#endif
    }

    /// <summary>
    /// Starts the FMOD ambience event instance (looping). Called when FMOD backend is active.
    /// </summary>
    private void PlayFmodAmbience()
    {
#if FMOD_UNITY
        if (ambienceEvent.IsNull) return;
        if (isAmbiencePlaying) return;

        try
        {
            ambienceInstance = FMODUnity.RuntimeManager.CreateInstance(ambienceEvent);
            ambienceInstance.setVolume(AmbienceVolume);
            ambienceInstance.start();
            isAmbiencePlaying = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] Failed to start FMOD ambience event: {e.Message}");
        }
#endif
    }

    /// <summary>
    /// Stops the FMOD ambience event instance. Called when switching away from FMOD backend.
    /// </summary>
    private void StopFmodAmbience()
    {
#if FMOD_UNITY
        if (!isAmbiencePlaying) return;

        try
        {
            ambienceInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            ambienceInstance.release();
        }
        catch { }

        isAmbiencePlaying = false;
#endif
    }

    /// <summary>
    /// Crossfades ambience between FMOD and Unity Native backends.
    /// </summary>
    private IEnumerator CrossfadeAmbience(float duration)
    {
        float elapsed = 0f;
        float startVolume = AmbienceVolume;

        // Ensure the Unity ambience slot source exists and carries the assigned clip
        if (ambienceClip != null)
        {
            _ambienceSourceInstance = EnsureUnitySource(ref _ambienceSourceInstance, ambienceClip, true, "Ambience");
        }

        // Ensure both sources are playing during crossfade
        bool wasFmodPlaying = isAmbiencePlaying;
        bool wasUnityPlaying = _ambienceSourceInstance != null && _ambienceSourceInstance.isPlaying;

        if (CurrentBackend == AudioBackend.FMOD)
        {
            // Switching TO FMOD: start FMOD at 0, fade in; fade out Unity
            if (!isAmbiencePlaying) PlayFmodAmbience();
            if (_ambienceSourceInstance != null && !_ambienceSourceInstance.isPlaying) _ambienceSourceInstance.Play();

#if FMOD_UNITY
            if (isAmbiencePlaying) ambienceInstance.setVolume(0f);
#endif
            if (_ambienceSourceInstance != null) _ambienceSourceInstance.volume = startVolume * ambienceBaseVolume;
        }
        else
        {
            // Switching TO Unity: start Unity at 0, fade in; fade out FMOD
            if (_ambienceSourceInstance != null && !_ambienceSourceInstance.isPlaying) _ambienceSourceInstance.Play();
            if (!isAmbiencePlaying) PlayFmodAmbience();

            if (_ambienceSourceInstance != null) _ambienceSourceInstance.volume = 0f;
#if FMOD_UNITY
            if (isAmbiencePlaying) ambienceInstance.setVolume(startVolume);
#endif
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = t * t * (3f - 2f * t); // Smoothstep

            if (CurrentBackend == AudioBackend.FMOD)
            {
                // Fade in FMOD, fade out Unity
#if FMOD_UNITY
                if (isAmbiencePlaying) ambienceInstance.setVolume(startVolume * easedT);
#endif
                if (_ambienceSourceInstance != null) _ambienceSourceInstance.volume = startVolume * (1f - easedT) * ambienceBaseVolume;
            }
            else
            {
                // Fade in Unity, fade out FMOD
                if (_ambienceSourceInstance != null) _ambienceSourceInstance.volume = startVolume * easedT * ambienceBaseVolume;
#if FMOD_UNITY
                if (isAmbiencePlaying) ambienceInstance.setVolume(startVolume * (1f - easedT));
#endif
            }

            yield return null;
        }

        // Ensure final state
        if (CurrentBackend == AudioBackend.FMOD)
        {
#if FMOD_UNITY
            if (isAmbiencePlaying) ambienceInstance.setVolume(startVolume);
#endif
            if (_ambienceSourceInstance != null) _ambienceSourceInstance.Stop();
        }
        else
        {
            if (_ambienceSourceInstance != null) _ambienceSourceInstance.volume = startVolume * ambienceBaseVolume;
#if FMOD_UNITY
            if (isAmbiencePlaying)
            {
                ambienceInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                ambienceInstance.release();
                isAmbiencePlaying = false;
            }
#endif
        }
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
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] FMOD bus '{busPath}' not found or not ready: {e.Message}");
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
                    if (volume > 1f) { Debug.LogWarning($"[AudioManager] Bus volume {volume} exceeds 1.0f ceiling, clamping."); volume = 1f; }
                    bus.setVolume(volume);
                    return true;
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] FMOD bus '{busPath}' not found or not ready: {e.Message}");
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
        catch (System.Exception e)
        {
            Debug.LogWarning($"[AudioManager] FMOD VCA '{vcaPath}' not found: {e.Message}");
        }

        return false;
    }

    public void SetAmbienceParameter(string paramName, float value)
    {
#if FMOD_UNITY
        if (CurrentBackend == AudioBackend.FMOD && isAmbiencePlaying && !string.IsNullOrEmpty(paramName))
        {
            ambienceInstance.setParameterByName(paramName, value);
        }
#endif
    }

    private void SetMixerFloat(string paramName, float linearVolume)
    {
        if (audioMixer == null)
        {
            Debug.LogWarning($"[AudioManager] AudioMixer not assigned - cannot set '{paramName}'. Assign the mixer to AudioManager in the Inspector.");
            return;
        }
        if (string.IsNullOrEmpty(paramName)) return;

        // Convert linear 0..1 to decibels (-80dB to 0dB)
        float clamped = Mathf.Clamp(linearVolume, 0.0001f, 1f);
        float db = Mathf.Log10(clamped) * 20f;
        audioMixer.SetFloat(paramName, db);
    }

    private static bool IsAutoCreatedEmpty(AudioManager am)
    {
        bool emptyAmbience = (am.ambienceClip == null && am.menuMusicClip == null && am.musicClip == null);
#if FMOD_UNITY
        emptyAmbience = emptyAmbience && am.ambienceEvent.IsNull;
#endif
        return emptyAmbience;
    }

    private static bool HasInspectorAssignments(AudioManager am)
    {
        bool has = (am.ambienceClip != null || am.musicClip != null || am.menuMusicClip != null);
#if FMOD_UNITY
        has = has || !am.ambienceEvent.IsNull || !am.musicEvent.IsNull || !am.menuMusicEvent.IsNull;
#endif
        return has;
    }

    private static void TransferInspectorReferences(AudioManager from, AudioManager to)
    {
#if FMOD_UNITY
        to.musicEvent = from.musicEvent;
        to.menuMusicEvent = from.menuMusicEvent;
        to.ambienceEvent = from.ambienceEvent;
#endif
        to.musicClip = from.musicClip;
        to.menuMusicClip = from.menuMusicClip;
        to.ambienceClip = from.ambienceClip;
        to.masterBusPath = from.masterBusPath;
        to.musicBusPath = from.musicBusPath;
        to.sfxBusPath = from.sfxBusPath;
        to.ambienceBusPath = from.ambienceBusPath;
        to.masterVCAPath = from.masterVCAPath;
        to.musicVCAPath = from.musicVCAPath;
        to.sfxVCAPath = from.sfxVCAPath;
        to.ambienceVCAPath = from.ambienceVCAPath;
        to.audioMixer = from.audioMixer;
        to.mixerMasterParam = from.mixerMasterParam;
        to.mixerMusicParam = from.mixerMusicParam;
        to.mixerSFXParam = from.mixerSFXParam;
        to.mixerAmbienceParam = from.mixerAmbienceParam;
    }
}
