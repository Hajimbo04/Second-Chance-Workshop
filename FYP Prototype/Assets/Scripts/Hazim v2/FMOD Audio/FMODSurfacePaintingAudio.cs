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

    private SurfacePainting surfacePainting;
    private EventInstance sprayInstance;
    private bool isInstanceValid = false;
    private bool isSpraying = false;
    private bool hasPlayedFinishChime = false;

    private void Awake()
    {
        surfacePainting = GetComponent<SurfacePainting>();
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
        // Subscribe directly to Hazim's static events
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
        if (!useFMOD || surfacePainting == null) return;

        // Keep 3D spatial position locked to the object/can
        if (isSpraying && isInstanceValid)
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
        if (!useFMOD || !isInstanceValid || isSpraying) return;

        sprayInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (state != PLAYBACK_STATE.PLAYING)
        {
            sprayInstance.start();
        }
        isSpraying = true;
    }

    private void HandleSprayStop()
    {
        if (!isSpraying || !isInstanceValid) return;

        sprayInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        isSpraying = false;
    }

    private void PlayFinishChime()
    {
        if (finishChimeEvent.IsNull) return;
        RuntimeManager.PlayOneShot(finishChimeEvent, transform.position);
    }

    private void StopSprayAudioImmediate()
    {
        if (isInstanceValid && isSpraying)
        {
            sprayInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            isSpraying = false;
        }
    }

    private void OnDestroy()
    {
        if (isInstanceValid)
        {
            sprayInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            sprayInstance.release();
        }
    }
}