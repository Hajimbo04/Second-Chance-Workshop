using UnityEngine;
using UnityEngine.Serialization;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(DisassemblyController))]
public class DisassemblyAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("LOOPING event played for exactly as long as Left-Click is held on a bolt (screwing or unscrewing). " +
             "The event must loop in FMOD Studio (loop region or Loop Playback on the instrument).")]
    [FormerlySerializedAs("boltTurnEvent")]
    [SerializeField] private EventReference boltHoldLoopEvent;

    [Tooltip("One-shot played when a screw is completely extracted and pops out.")]
    [SerializeField] private EventReference boltRemovedEvent;

    [Tooltip("One-shot played when an extracted screw lands in the parts tray.")]
    [SerializeField] private EventReference screwTrayEvent;

    [Tooltip("One-shot played when the access cover / back panel is detached and extracted.")]
    [SerializeField] private EventReference panelExtractedEvent;

    [Header("Stop Behaviour")]
    [Tooltip("ON = let FMOD's AHDSR release fade the loop out (recommended, avoids clicks). OFF = cut instantly.")]
    [SerializeField] private bool allowFadeOutOnRelease = true;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    private DisassemblyController disassemblyController;
    private EventInstance holdLoopInstance;
    private bool isLoopInstanceValid = false;
    private bool isLoopPlaying = false;

    private void Awake()
    {
        disassemblyController = GetComponent<DisassemblyController>();
    }

    private void Start()
    {
        if (!boltHoldLoopEvent.IsNull)
        {
            holdLoopInstance = RuntimeManager.CreateInstance(boltHoldLoopEvent);
            isLoopInstanceValid = true;
        }
    }

    private void OnEnable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltRemoved += HandleBoltRemoved;
            disassemblyController.OnBoltLandedInTray += HandleBoltLandedInTray;
            disassemblyController.OnPanelExtracted += HandlePanelExtracted;
        }
    }

    private void OnDisable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltRemoved -= HandleBoltRemoved;
            disassemblyController.OnBoltLandedInTray -= HandleBoltLandedInTray;
            disassemblyController.OnPanelExtracted -= HandlePanelExtracted;
        }
        StopHoldLoop(immediate: true);
    }

    private void Update()
    {
        if (!isLoopInstanceValid || disassemblyController == null) return;

        // The controller owns the hold state, so the loop follows it exactly:
        // starts on press, keeps looping while held, stops on release / cursor leaving
        // the bolt / bolt finished / item put down.
        bool shouldPlay = useFMOD && disassemblyController.IsHoldingBolt;

        if (shouldPlay)
        {
            StartHoldLoop();
            holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
        }
        else
        {
            StopHoldLoop(immediate: false);
        }
    }

    private void StartHoldLoop()
    {
        if (isLoopPlaying) return;

        holdLoopInstance.set3DAttributes(RuntimeUtils.To3DAttributes(disassemblyController.ActiveBoltPosition));
        holdLoopInstance.start();
        isLoopPlaying = true;
    }

    private void StopHoldLoop(bool immediate)
    {
        if (!isLoopPlaying || !isLoopInstanceValid) return;

        bool fade = allowFadeOutOnRelease && !immediate;
        holdLoopInstance.stop(fade ? FMOD.Studio.STOP_MODE.ALLOWFADEOUT : FMOD.Studio.STOP_MODE.IMMEDIATE);
        isLoopPlaying = false;
    }

    private void HandleBoltRemoved()
    {
        if (!useFMOD || boltRemovedEvent.IsNull) return;

        // Play 3D one-shot at the bolt's location
        Vector3 pos = disassemblyController != null ? disassemblyController.ActiveBoltPosition : transform.position;
        RuntimeManager.PlayOneShot(boltRemovedEvent, pos);
    }

    private void HandleBoltLandedInTray(Vector3 trayPosition)
    {
        if (!useFMOD || screwTrayEvent.IsNull) return;

        // Play 3D one-shot at the tray drop point
        RuntimeManager.PlayOneShot(screwTrayEvent, trayPosition);
    }

    private void HandlePanelExtracted(Vector3 panelPosition)
    {
        if (!useFMOD || panelExtractedEvent.IsNull) return;

        // Play 3D one-shot at the panel's location
        RuntimeManager.PlayOneShot(panelExtractedEvent, panelPosition);
    }

    private void OnDestroy()
    {
        if (isLoopInstanceValid)
        {
            holdLoopInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            holdLoopInstance.release();
        }
    }
}
