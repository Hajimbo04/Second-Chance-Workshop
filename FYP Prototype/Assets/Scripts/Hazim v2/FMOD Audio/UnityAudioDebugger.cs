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
    [SerializeField] private bool showHUD = true;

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

    private void OnGUI()
    {
        if (!showHUD)
        {
            if (GUI.Button(new Rect(10, 10, 140, 26), "Audio Debug (F10)"))
            {
                showHUD = true;
            }
            return;
        }

        // Draw main diagnostic panel
        float panelWidth = 460f;
        float panelHeight = 440f;
        Rect panelRect = new Rect(10, 10, panelWidth, panelHeight);

        GUI.Box(panelRect, "");
        GUILayout.BeginArea(panelRect);
        GUILayout.Space(6);

        // Header
        GUILayout.BeginHorizontal();
        GUILayout.Label("<b><size=15>=== AUDIO ENGINE DIAGNOSTICS ===</size></b>");
        if (GUILayout.Button("Close (F10)", GUILayout.Width(90), GUILayout.Height(22)))
        {
            showHUD = false;
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(4);

        // 1. Project Audio Driver Status
        int sampleRate = AudioSettings.outputSampleRate;
        AudioConfiguration config = AudioSettings.GetConfiguration();
        bool isEngineRunning = sampleRate > 0;

        GUILayout.BeginVertical("box");
        GUILayout.Label("<b>[Unity Audio Hardware Engine]</b>");
        if (isEngineRunning)
        {
            GUILayout.Label($"<color=#44FF44>● Engine Running</color> | Rate: {sampleRate}Hz | DSP Buffer: {config.dspBufferSize}");
            GUILayout.Label($"Speaker Mode: {config.speakerMode} | DSP Time: {AudioSettings.dspTime:F1}s");
        }
        else
        {
            GUILayout.Label("<color=#FF4444><b>CRITICAL ERROR: Unity Native Audio Engine is DISABLED!</b>\n(Check Project Settings -> Audio -> Disable Unity Audio)</color>");
        }
        GUILayout.EndVertical();

        // 2. Active Audio Engine Backend
        GUILayout.BeginVertical("box");
        GUILayout.Label("<b>[Active Backend (Toggle: P)]</b>");
        string backendName = AudioManager.Instance != null ? AudioManager.Instance.CurrentBackend.ToString() : "No AudioManager";
        bool isFmod = AudioManager.Instance != null && AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
        string backendColor = isFmod ? "#00D4FF" : "#FFD700";
        GUILayout.Label($"Current Backend: <color={backendColor}><b>{backendName}</b></color>");
        GUILayout.EndVertical();

        // 3. AudioListener Diagnosis
        AudioListener[] allListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<AudioListener> activeListeners = new List<AudioListener>();
        foreach (var l in allListeners)
        {
            if (l != null && l.isActiveAndEnabled) activeListeners.Add(l);
        }

        GUILayout.BeginVertical("box");
        GUILayout.Label("<b>[AudioListener Status]</b>");
        if (activeListeners.Count == 0)
        {
            GUILayout.Label("<color=#FF4444><b>● ZERO Active AudioListeners in Scene! (Audio is MUTED)</b></color>");
        }
        else if (activeListeners.Count == 1)
        {
            AudioListener al = activeListeners[0];
            GUILayout.Label($"<color=#44FF44>● Active Listener:</color> <b>{al.gameObject.name}</b>");
        }
        else
        {
            GUILayout.Label($"<color=#FFFF00>● Warning: {activeListeners.Count} Active Listeners (Multiple cameras)</color>");
        }

        GUILayout.Label($"Global Listener Vol: <b>{AudioListener.volume:F2}</b> | Paused: <b>{AudioListener.pause}</b>");
        GUILayout.EndVertical();

        // 4. Test Buttons
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Play 2D Beep (Native)", GUILayout.Height(30)))
        {
            PlayTestBeep();
        }

        if (GUILayout.Button("Toggle Backend (P)", GUILayout.Height(30)))
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ToggleAudioBackend();
            }
        }

        if (GUILayout.Button("Fix Listener", GUILayout.Height(30)))
        {
            EnsureActiveAudioListener();
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(4);

        // 5. Recent Audio Event Logs
        GUILayout.BeginVertical("box");
        GUILayout.Label("<b>[Recent Audio Bridge Events]</b>");
        if (recentAudioLogs.Count == 0)
        {
            GUILayout.Label("<color=#888888><i>No audio events triggered yet. Extract or turn a part...</i></color>");
        }
        else
        {
            for (int i = recentAudioLogs.Count - 1; i >= 0; i--)
            {
                GUILayout.Label($"<size=11>{recentAudioLogs[i]}</size>");
            }
        }
        GUILayout.EndVertical();

        GUILayout.EndArea();
    }

    /// <summary>
    /// Generates a pure 440Hz sine wave AudioSource beep directly in memory and plays it on 2D space.
    /// If you hear this beep, Unity Native Audio is 100% working and reaching your speakers!
    /// </summary>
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

