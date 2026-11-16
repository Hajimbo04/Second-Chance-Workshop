using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for SalvageSpawnerButton.
/// Implements SEC C (click spawner button sound).
/// Attaches directly to the GameObject with SalvageSpawnerButton.
/// Hooks into SalvageSpawnerButton without requiring modifications to the main script.
/// </summary>
[RequireComponent(typeof(SalvageSpawnerButton))]
public class FMODSpawnerButtonAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when the spawner button is clicked / activated.")]
    [SerializeField] private EventReference buttonClickEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for button click sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float buttonClickVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for button click sound. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("One-shot clip played when the button is pressed (e.g. SPAWN LOCKER BUTTON.ogg).")]
    [SerializeField] private AudioClip buttonClickClip;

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

    private SalvageSpawnerButton spawnerButton;

    private void Awake()
    {
        spawnerButton = GetComponent<SalvageSpawnerButton>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 0.5f;
                unityAudioSource.maxDistance = 15f;
            }
        }

        if (buttonClickClip != null && buttonClickClip.loadState == AudioDataLoadState.Unloaded)
        {
            buttonClickClip.LoadAudioData();
        }

        // Auto-register listener into onButtonPressed UnityEvent
        if (spawnerButton != null && spawnerButton.onButtonPressed != null)
        {
            spawnerButton.onButtonPressed.AddListener(HandleButtonPressed);
        }
    }

    private void OnDestroy()
    {
        if (spawnerButton != null && spawnerButton.onButtonPressed != null)
        {
            spawnerButton.onButtonPressed.RemoveListener(HandleButtonPressed);
        }
    }

    public void HandleButtonPressed()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!buttonClickEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(buttonClickEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(buttonClickVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(buttonClickClip, pos);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position)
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
            unityAudioSource.PlayOneShot(clip, volume * buttonClickVolume);
            Debug.Log($"[Audio Bridge] SpawnerButton Clip (Unity): Playing '{clip.name}' (Vol={volume * buttonClickVolume}) on {gameObject.name}");
        }
    }
}
