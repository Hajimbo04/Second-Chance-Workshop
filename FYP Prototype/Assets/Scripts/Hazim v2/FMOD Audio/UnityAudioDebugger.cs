using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Comprehensive On-Screen Audio Debugger for diagnosing Unity Native Audio vs FMOD.
/// Toggle visibility with F10, or leave visible in Play mode.
/// </summary>
public class UnityAudioDebugger : MonoBehaviour
{ 
    private static UnityAudioDebugger instance;
    public static UnityAudioDebugger Instance => instance;

    [Header("Display Settings")]
    [Tooltip("Hotkey to toggle the on-screen audio debugger HUD.")]
    [SerializeField] private KeyCode toggleHudKey = KeyCode.F10;
    [SerializeField] private bool showHUD = false;

    private static readonly List<string> recentAudioLogs = new List<string>();
    private const int MaxLogs = 5;

    private AudioClip proceduralTestBeep;
    private float beepCooldown = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (FindFirstObjectByType<UnityAudioDebugger>() == null)
        {
            GameObject go = new GameObject("[AudioDebugger]");
            go.AddComponent<UnityAudioDebugger>();
            DontDestroyOnLoad(go);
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
        CreateProceduralTestBeep();
    }

    private void OnEnable()
    {
        Application.logMessageReceived += HandleLogMessage;
    }

    private void OnDisable()
    {
        Application.logMessageReceived -= HandleLogMessage;
    }

    private void HandleLogMessage(string logString, string stackTrace, LogType type)
    {
        if (logString.StartsWith("[Audio Bridge]") || logString.StartsWith("[AudioManager]"))
        {
            if (recentAudioLogs.Count >= MaxLogs) recentAudioLogs.RemoveAt(0);
            recentAudioLogs.Add($"[{System.DateTime.Now:HH:mm:ss}] {logString}");
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleHudKey))
        {
            showHUD = !showHUD;
        }

        if (beepCooldown > 0f)
        {
            beepCooldown -= Time.unscaledDeltaTime;
        }
    }

    public void PlayTestBeep()
    {
        if (proceduralTestBeep == null)
        {
            CreateProceduralTestBeep();
        }

        EnsureActiveAudioListener();

        // Always find the currently ACTIVE rendering camera (e.g. Workbench Camera or Player Camera)
        Camera targetCam = null;
        foreach (Camera cam in Camera.allCameras)
        {
            if (cam != null && cam.gameObject.activeInHierarchy)
            {
                targetCam = cam;
                break;
            }
        }
        if (targetCam == null) targetCam = Camera.main != null && Camera.main.gameObject.activeInHierarchy ? Camera.main : FindFirstObjectByType<Camera>();

        if (targetCam != null && targetCam.gameObject.activeInHierarchy)
        {
            AudioSource src = targetCam.GetComponent<AudioSource>();
            if (src == null) src = targetCam.gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.mute = false;
            src.volume = 1f;
            src.PlayOneShot(proceduralTestBeep);
            Debug.Log($"[AudioDebugger] Playing 2D Diagnostic Sine Wave Beep on active camera: {targetCam.name}");
        }
        else
        {
            // Fallback to active AudioListener transform or PlayClipAtPoint
            AudioListener al = FindFirstObjectByType<AudioListener>();
            Vector3 pos = (al != null && al.gameObject.activeInHierarchy) ? al.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(proceduralTestBeep, pos, 1f);
            Debug.Log("[AudioDebugger] Playing Diagnostic Sine Wave Beep at: " + pos);
        }
    }

    private void CreateProceduralTestBeep()
    {
        int sampleRate = 44100;
        float duration = 0.25f;
        int sampleCount = (int)(sampleRate * duration);
        float[] samples = new float[sampleCount];
        float frequency = 440f; // A4 tone

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            // Generate sine wave with fade-out envelope to avoid clicks
            float envelope = 1f - (float)i / sampleCount;
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.7f;
        }

        proceduralTestBeep = AudioClip.Create("Diagnostic_TestBeep", sampleCount, 1, sampleRate, false);
        proceduralTestBeep.SetData(samples, 0);
    }

    public static void EnsureActiveAudioListener()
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
                        Debug.Log($"[AudioDebugger] Enabled AudioListener on camera: {cam.name}");
                        break;
                    }
                    else
                    {
                        activeListener = cam.gameObject.AddComponent<AudioListener>();
                        Debug.Log($"[AudioDebugger] Added AudioListener to camera: {cam.name}");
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

        if (AudioListener.volume <= 0.001f)
        {
            AudioListener.volume = 1.0f;
        }

        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }
    }
}

