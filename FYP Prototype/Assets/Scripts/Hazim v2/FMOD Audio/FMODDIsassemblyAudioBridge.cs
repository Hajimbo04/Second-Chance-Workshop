using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(DisassemblyController))]
public class DisassemblyAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("Played on every click/turn of a screw.")]
    [SerializeField] private EventReference boltTurnEvent;

    [Tooltip("Played when a screw is completely extracted and pops out.")]
    [SerializeField] private EventReference boltRemovedEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    private DisassemblyController disassemblyController;

    private void Awake()
    {
        disassemblyController = GetComponent<DisassemblyController>();
    }

    private void OnEnable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltTurned += HandleBoltTurned;
            disassemblyController.OnBoltRemoved += HandleBoltRemoved;
        }
    }

    private void OnDisable()
    {
        if (disassemblyController != null)
        {
            disassemblyController.OnBoltTurned -= HandleBoltTurned;
            disassemblyController.OnBoltRemoved -= HandleBoltRemoved;
        }
    }

    private void HandleBoltTurned()
    {
        if (!useFMOD || boltTurnEvent.IsNull) return;

        // Play 3D one-shot at the object's transform position
        RuntimeManager.PlayOneShot(boltTurnEvent, transform.position);
    }

    private void HandleBoltRemoved()
    {
        if (!useFMOD || boltRemovedEvent.IsNull) return;

        // Play 3D one-shot at the object's transform position
        RuntimeManager.PlayOneShot(boltRemovedEvent, transform.position);
    }
}