using System.Collections.Generic;
using UnityEngine;

/// <summary>Temporary electric-box completion shortcut. Remove for release builds.</summary>
[DisallowMultipleComponent]
public class ElectricBoxDebugComplete : MonoBehaviour
{
    public ElectricBoxAssemblyController assembly;
    public bool enableDebugShortcut = true;
    public KeyCode completeKey = KeyCode.F8;
    public bool removeLooseParts = true;
    private bool completing;

    private void Reset()
    {
        assembly = GetComponent<ElectricBoxAssemblyController>();
    }

    private void Update()
    {
        if (enableDebugShortcut && Input.GetKeyDown(completeKey)) CompleteElectricBox();
    }

    [ContextMenu("Debug Complete Electric Box (Play Mode)")]
    public void CompleteElectricBox()
    {
        if (!Application.isPlaying || !enableDebugShortcut || completing) return;
        if (assembly == null) assembly = GetComponent<ElectricBoxAssemblyController>();
        if (assembly == null || assembly is PCAssemblyController)
        {
            Debug.LogWarning("[Electric Box Debug] Assign the electric-box assembly, not the PC.", this);
            return;
        }
        assembly.InitializeAssembly();
        if (!assembly.IsReady || !assembly.isActiveAndEnabled) return;

        completing = true;
        try
        {
            foreach (var spawner in FindObjectsByType<ElectricBoxPartSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (spawner.assembly == assembly) spawner.StopSpawningForDebugCompletion();

            // Use the real install path so sockets, counters, power and locker events agree.
            foreach (var slot in assembly.requiredParts)
                if (!slot.installed && !assembly.TryInstall(slot.socket, slot.partId)) return;

            int removed = 0;
            if (removeLooseParts)
            {
                var ids = new HashSet<string>(System.StringComparer.Ordinal);
                foreach (var slot in assembly.requiredParts) ids.Add(slot.partId);
                foreach (var pickup in FindObjectsByType<ElectricBoxPartPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (pickup is PCComponentPickup || !ids.Contains(pickup.partId)) continue;
                    if (pickup.GetComponentInParent<InstalledAssemblyPart>(true) != null ||
                        pickup.GetComponentInParent<ElectricBoxSocket>(true) != null) continue;
                    // Also removes collected copies, which are detached from the spawner.
                    pickup.gameObject.SetActive(false);
                    Destroy(pickup.gameObject);
                    removed++;
                }
            }
            Debug.Log($"[Electric Box Debug] Power restored. Removed {removed} matching loose parts.", this);
        }
        finally { completing = false; }
    }
}