using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for the Shift Countdown Timer and Level Win/Lose outcomes.
/// Attaches to ShiftTimerManager (or any listener object in the scene).
/// Does NOT require modifications to ShiftTimerManager.
/// 
/// Handles:
/// SEC A:
/// - Timer ticking normal (e.g. TIMER NORMAL.ogg)
/// - Timer ticking rushed (red) (e.g. TIMER RED.ogg)
/// - Timer run out (when zero) (e.g. TIMER END WARNING.ogg)
/// 
/// SEC C:
/// - Win level sfx (e.g. WIN SFX SAMPLE.ogg)
/// - Lose level sfx (e.g. LOSE SFX SAMPLE.ogg)
/// </summary>
public class FMODShiftTimerAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - SEC A (Timer)")]
    [Tooltip("One-shot played on every second tick when timer <= lowTimeThreshold (e.g. 30s to 10s).")]
    [SerializeField] private EventReference timerTickNormalEvent;

    [Tooltip("One-shot played on every second tick when timer <= rushedThresholdSeconds (e.g. <= 10s).")]
    [SerializeField] private EventReference timerTickRushedEvent;

    [Tooltip("One-shot played when the countdown timer expires (reaches 0).")]
    [SerializeField] private EventReference timerExpiredEvent;

    [Header("FMOD Event References - SEC C (Level Outcomes)")]
    [Tooltip("Fanfare / audio event played when the shift is won.")]
    [SerializeField] private EventReference winLevelEvent;

    [Tooltip("Buzzer / audio event played when the shift is failed / eviction occurs.")]
    [SerializeField] private EventReference loseLevelEvent;

    [Header("Ticking Settings")]
    [Tooltip("Remaining seconds threshold to switch from normal to rushed (red) ticking.")]
    [SerializeField] private int rushedThresholdSeconds = 10;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD HD audio. Disable for Unity Native Audio baseline.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for timer tick sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float timerTickVolume = 1f;
    [Tooltip("Volume multiplier for timer expired alarm (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float timerExpiredVolume = 1f;
    [Tooltip("Volume multiplier for win level fanfare (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float winVolume = 1f;
    [Tooltip("Volume multiplier for lose level buzzer (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float loseVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource component for Unity native audio playback. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Normal countdown tick clip (e.g. TIMER NORMAL.ogg).")]
    [SerializeField] private AudioClip timerTickNormalClip;

    [Tooltip("Rushed / red countdown tick clip (e.g. TIMER RED.ogg).")]
    [SerializeField] private AudioClip timerTickRushedClip;

    [Tooltip("Timer expired alarm clip (e.g. TIMER END WARNING.ogg).")]
    [SerializeField] private AudioClip timerExpiredClip;

    [Tooltip("Win level fanfare clip (e.g. WIN SFX SAMPLE.ogg).")]
    [SerializeField] private AudioClip winLevelClip;

    [Tooltip("Lose level buzzer clip (e.g. LOSE SFX SAMPLE.ogg).")]
    [SerializeField] private AudioClip loseLevelClip;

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

    private bool hasTriggeredZeroAlarm = false;

    private void Awake()
    {
        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 0f; // Global 2D UI / HUD audio
            }
        }
        unityAudioSource.spatialBlend = 0f;

        PreloadClip(timerTickNormalClip);
        PreloadClip(timerTickRushedClip);
        PreloadClip(timerExpiredClip);
        PreloadClip(winLevelClip);
        PreloadClip(loseLevelClip);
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
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
        ShiftTimerManager.OnTimeUpdated += HandleTimeUpdated;
        ShiftTimerManager.OnLowTimeTick += HandleLowTimeTick;
        ShiftTimerManager.OnShiftWon += HandleShiftWon;
        ShiftTimerManager.OnShiftLost += HandleShiftLost;
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
        ShiftTimerManager.OnTimeUpdated -= HandleTimeUpdated;
        ShiftTimerManager.OnLowTimeTick -= HandleLowTimeTick;
        ShiftTimerManager.OnShiftWon -= HandleShiftWon;
        ShiftTimerManager.OnShiftLost -= HandleShiftLost;
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        hasTriggeredZeroAlarm = false;
    }

    private void HandleTimeUpdated(float timeRemaining, float totalDuration)
    {
        // Detect reaching zero from ShiftTimerManager.OnTimeUpdated without changing ShiftTimerManager
        if (timeRemaining <= 0.001f && !hasTriggeredZeroAlarm)
        {
            hasTriggeredZeroAlarm = true;
            PlayTimerExpiredAudio();
        }
    }

    private void HandleLowTimeTick(int remainingSeconds)
    {
        bool isRushed = remainingSeconds <= rushedThresholdSeconds;

        if (IsFMODActive)
        {
            EventReference targetEvent = isRushed ? timerTickRushedEvent : timerTickNormalEvent;
            if (!targetEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(targetEvent);
                instance.setVolume(timerTickVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            AudioClip targetClip = isRushed ? timerTickRushedClip : timerTickNormalClip;
            PlayUnityClip(targetClip, timerTickVolume);
        }
    }

    private void PlayTimerExpiredAudio()
    {
        if (IsFMODActive)
        {
            if (!timerExpiredEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(timerExpiredEvent);
                instance.setVolume(timerExpiredVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(timerExpiredClip, timerExpiredVolume);
        }
    }

    private void HandleShiftWon(ShiftTimerManager.DayConfig config)
    {
        if (IsFMODActive)
        {
            if (!winLevelEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(winLevelEvent);
                instance.setVolume(winVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(winLevelClip, winVolume);
        }
    }

    private void HandleShiftLost(ShiftTimerManager.DayConfig config)
    {
        if (IsFMODActive)
        {
            if (!loseLevelEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(loseLevelEvent);
                instance.setVolume(loseVolume);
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

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
            Debug.Log($"[Audio Bridge] ShiftTimer Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier})");
        }
    }
}
