using UnityEngine;
using UnityEngine.SceneManagement;

public class AutoFixOutsideProtoScene : MonoBehaviour
{
    [Header("Scene Check")]
    [Tooltip("Scene name where the electric box and PC should NOT be auto-fixed.")]
    [SerializeField] private string tutorialSceneName = "Proto_v4";

    [Header("Optional Targets (Auto-finds all if empty)")]
    [SerializeField] private ElectricBoxAssemblyController[] assemblies;

    private void Start()
    {
        if (SceneManager.GetActiveScene().name == tutorialSceneName) return;

        foreach (ElectricBoxPowerAudioBridge powerAudio in FindObjectsByType<ElectricBoxPowerAudioBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (powerAudio != null) powerAudio.enabled = false;
        }

        ElectricBoxAssemblyController[] targets = (assemblies != null && assemblies.Length > 0)
            ? assemblies
            : FindObjectsByType<ElectricBoxAssemblyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        ElectricBoxPartSpawner[] spawners = FindObjectsByType<ElectricBoxPartSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (ElectricBoxAssemblyController assembly in targets)
        {
            if (assembly == null) continue;

            assembly.InitializeAssembly();
            if (!assembly.IsReady || !assembly.isActiveAndEnabled) continue;

            foreach (ElectricBoxPartSpawner spawner in spawners)
            {
                if (spawner != null && spawner.assembly == assembly)
                {
                    spawner.StopSpawningForDebugCompletion();
                }
            }

            foreach (var slot in assembly.requiredParts)
            {
                if (!slot.installed)
                {
                    assembly.TryInstall(slot.socket, slot.partId);
                }
            }
        }

        foreach (ElectricBoxCloseupView closeupView in FindObjectsByType<ElectricBoxCloseupView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (closeupView != null) closeupView.enabled = false;
        }

        foreach (RepairViewEntryCollider entryCollider in FindObjectsByType<RepairViewEntryCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (entryCollider != null) entryCollider.enabled = false;
        }
    }
}
