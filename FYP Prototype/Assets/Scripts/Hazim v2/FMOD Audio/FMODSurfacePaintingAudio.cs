using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(SurfacePainting))]
public class SurfacePaintingAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("Continuous pressurized aerosol hissing loop.")]
    [SerializeField] private EventReference sprayLoopEvent;

    [Tooltip("One-shot played when painting reaches 100% complete.")]
    [SerializeField] private EventReference finishChimeEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for continuous spray loop. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Looping spray/hiss clip for Unity Native Audio.")]
    [SerializeField] private AudioClip sprayLoopClip;
    [Tooltip("One-shot played when painting reaches 100%.")]
    [SerializeField] private AudioClip finishChimeClip;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private SurfacePainting surfacePainting;
    private EventInstance sprayInstance;
    private bool isInstanceValid = false;
    private bool isSpraying = false;
    private bool hasPlayedFinishChime = false;

    private void Awake()
    {
        surfacePainting = GetComponent<SurfacePainting>();

        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
            unityAudioSource.spatialBlend = 1f;
            unityAudioSource.minDistance = 0.5f;
            unityAudioSource.maxDistance = 15f;
        }
    }

    private void Start()
    {
        if (!sprayLoopEvent.IsNull)
        {
            sprayInstance = RuntimeManager.CreateInstance(sprayLoopEvent);
            isInstanceValid = true;
        }
    }

    private void OnEnable()
    {
        SurfacePainting.OnSprayStart += HandleSprayStart;
        SurfacePainting.OnSprayStop += HandleSprayStop;
    }

    private void OnDisable()
    {
        SurfacePainting.OnSprayStart -= HandleSprayStart;
        SurfacePainting.OnSprayStop -= HandleSprayStop;
        StopSprayAudioImmediate();
    }

    private void Update()
    {
        if (surfacePainting == null) return;

        // Keep 3D spatial position locked to the object/can
        if (isSpraying && IsFMODActive && isInstanceValid)
        {
            sprayInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));
        }

        // Check for 100% paint completion cue
        if (surfacePainting.isPainted && !hasPlayedFinishChime)
        {
            hasPlayedFinishChime = true;
            PlayFinishChime();
        }
        else if (!surfacePainting.isPainted)
        {
            hasPlayedFinishChime = false;
        }
    }

    private void HandleSprayStart()
    {
        if (isSpraying) return;

        if (IsFMODActive)
        {
            StopUnitySprayAudio();
            if (isInstanceValid)
            {
                sprayInstance.getPlaybackState(out PLAYBACK_STATE state);
                if (state != PLAYBACK_STATE.PLAYING)
                {
                    sprayInstance.start();
                }
            }
        }
        else
        {
            StopFMODSprayAudio();
            StartUnitySprayAudio();
        }

        isSpraying = true;
    }

    private void HandleSprayStop()
    {
        if (!isSpraying) return;

        StopFMODSprayAudio();
        StopUnitySprayAudio();

        isSpraying = false;
    }

    private void StartUnitySprayAudio()
    {
        if (sprayLoopClip == null || unityAudioSource == null) return;

        if (!unityAudioSource.isPlaying || unityAudioSource.clip != sprayLoopClip)
        {
            unityAudioSource.clip = sprayLoopClip;
            unityAudioSource.loop = true;
            float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
            unityAudioSource.volume = volume;
            unityAudioSource.Play();
        }
    }

    private void StopUnitySprayAudio()
    {
        if (unityAudioSource != null && unityAudioSource.isPlaying && unityAudioSource.clip == sprayLoopClip)
        {
            unityAudioSource.Stop();
            unityAudioSource.volume = 1f;
        }
    }

    private void StopFMODSprayAudio()
    {
        if (isInstanceValid)
        {
            sprayInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }
    }

    private void PlayFinishChime()
    {
        if (IsFMODActive)
        {
            if (!finishChimeEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(finishChimeEvent, transform.position);
            }
        }
        else
        {
            if (finishChimeClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                AudioSource.PlayClipAtPoint(finishChimeClip, transform.position, volume);
            }
        }
    }

    private void StopSprayAudioImmediate()
    {
        if (isInstanceValid && isSpraying)
        {
            sprayInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        }
        StopUnitySprayAudio();
        isSpraying = false;
    }

    private void OnDestroy()
    {
        if (isInstanceValid)
        {
            sprayInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            sprayInstance.release();
        }
        StopUnitySprayAudio();
    }
}
