using System.Collections;
using UnityEngine;

/// <summary>
/// Plays an audio clip repeatedly at a specified interval (e.g. like an alarm).
/// Attach this component to any GameObject with an AudioSource, or it will create one automatically.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AlarmAudioPlayer : MonoBehaviour
{
    [Header("Audio Settings")]
    [Tooltip("The audio clip to play for the alarm. Can be easily swapped via Inspector.")]
    [SerializeField] private AudioClip alarmClip;

    [Tooltip("Volume of the alarm sound (0.0 to 1.0).")]
    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;

    [Header("Timing")]
    [Tooltip("Time interval in seconds between each alarm sound trigger.")]
    [SerializeField] private float repeatInterval = 1f;

    [Tooltip("Initial delay before starting the alarm loop.")]
    [SerializeField] private float startDelay = 0f;

    [Header("Behavior")]
    [Tooltip("Start playing the alarm automatically on Awake/Start.")]
    [SerializeField] private bool playOnStart = true;

    private AudioSource audioSource;
    private Coroutine alarmCoroutine;
    private bool isRunning;

    public AudioClip AlarmClip
    {
        get => alarmClip;
        set => alarmClip = value;
    }

    public float RepeatInterval
    {
        get => repeatInterval;
        set => repeatInterval = Mathf.Max(0.01f, value);
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    private void Start()
    {
        if (playOnStart)
        {
            StartAlarm();
        }
    }

    private void OnDisable()
    {
        StopAlarm();
    }

    /// <summary>
    /// Starts repeating the alarm audio.
    /// </summary>
    public void StartAlarm()
    {
        if (isRunning) return;

        isRunning = true;
        alarmCoroutine = StartCoroutine(AlarmLoopRoutine());
    }

    /// <summary>
    /// Stops repeating the alarm audio.
    /// </summary>
    public void StopAlarm()
    {
        isRunning = false;
        if (alarmCoroutine != null)
        {
            StopCoroutine(alarmCoroutine);
            alarmCoroutine = null;
        }
    }

    /// <summary>
    /// Triggers one sound immediately.
    /// </summary>
    public void PlayOnce()
    {
        if (alarmClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(alarmClip, volume);
        }
    }

    private IEnumerator AlarmLoopRoutine()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        while (isRunning)
        {
            PlayOnce();
            yield return new WaitForSeconds(Mathf.Max(0.01f, repeatInterval));
        }
    }
}
