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

    [Header("Granular Synthesis (Version B - FMOD Backend)")]
    [SerializeField] private GranularSynthDSP granularDSP;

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

        var dspGO = new GameObject("GranularDSP_Spray");
        dspGO.transform.SetParent(transform, false);
        var dspSource = dspGO.AddComponent<AudioSource>();
        granularDSP = dspGO.AddComponent<GranularSynthDSP>();
        if (sprayLoopClip != null && granularDSP.SourceClip == null)
        {
            granularDSP.SourceClip = sprayLoopClip;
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

        if (surfacePainting.toolManager == null || surfacePainting.toolManager.itemController == null ||
            surfacePainting.toolManager.itemController.gameObject != gameObject)
        {
            if (isSpraying) HandleSprayStop();
            return;
        }

        if (isSpraying && IsFMODActive && isInstanceValid)
        {
            sprayInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));

            if (granularDSP != null)
            {
                granularDSP.IsActive = true;
                float sprayVel = surfacePainting.CurrentSprayVelocity;
                float normVel = Mathf.Clamp01(sprayVel / 1200f) * 10f;
                float paintProg = surfacePainting.paintProgress;
                float sfxVol = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;

                granularDSP.SetParams(
                    density: Mathf.Lerp(5f, 150f, normVel / 10f),
                    durMs: Mathf.Lerp(80f, 20f, paintProg),
                    rate: Mathf.Lerp(0.7f, 1.3f, normVel / 10f),
                    cutoff: Mathf.Lerp(6000f, 2000f, paintProg),
                    gain: Mathf.Clamp01(normVel / 6f) * sfxVol,
                    matID: 0
                );
            }
        }
        else if (granularDSP != null)
        {
            granularDSP.IsActive = false;
        }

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
        if (surfacePainting.toolManager == null || surfacePainting.toolManager.itemController == null ||
            surfacePainting.toolManager.itemController.gameObject != gameObject)
            return;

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
        if (granularDSP != null) granularDSP.IsActive = false;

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
            unityAudioSource.pitch = 1f;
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
        if (granularDSP != null) granularDSP.IsActive = false;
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
        if (granularDSP != null) granularDSP.IsActive = false;
    }
}