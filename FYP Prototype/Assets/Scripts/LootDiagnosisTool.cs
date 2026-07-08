using UnityEngine;

public class LootDiagnosticTool : MonoBehaviour
{
    [Header("Target System Link")]
    [Tooltip("Drag your physical StorageLocker scene object here.")]
    [SerializeField] private StorageLocker targetLocker;

    /// <summary>
    /// Executes an instant automated verification check.
    /// </summary>
    [ContextMenu("Run Lifecycle Verification Diagnostic")]
    public void RunDiagnostic()
    {
        if (targetLocker == null)
        {
            Debug.LogError("[Diagnostic] Failed! Please assign your physical StorageLocker object to the slot in the Inspector.");
            return;
        }

        Debug.Log("================ STARTING LIFECYCLE DIAGNOSTIC ================");
        
        // 1. Force the locker to open programmatically
        Debug.Log("[Diagnostic Check 1] Instructing StorageLocker to run Weighted Spawn Loop...");
        targetLocker.OpenLocker();

        // 2. Discover objects spawned inside the locker transforms
        // We will scan the child objects under your internal spawn points
        int detectedDevices = 0;
        int intactComponents = 0;
        int damagedComponents = 0;

        // Find all DonorDevices nested inside the locker object
        DonorDevice[] spawnedDevices = targetLocker.GetComponentsInChildren<DonorDevice>(true);
        detectedDevices = spawnedDevices.Length;

        Debug.Log($"\n[Diagnostic Check 2] Verification Results: Spawning confirmation.");
        Debug.Log($"-> Detected Donor Devices on Shelves: {detectedDevices}");

        if (detectedDevices == 0)
        {
            Debug.LogWarning("-> WARNING: Zero items generated! Verify your LootData asset weights and ensure your internal shelf points are populated.");
            return;
        }

        // 3. Drill down into the child component states
        Debug.Log("\n[Diagnostic Check 3] Component State Audit Matrix:");
        foreach (DonorDevice device in spawnedDevices)
        {
            Debug.Log($"   • Device Frame discovered: '{device.deviceName}' [{device.rarityGroup} Pool]");
            
            if (device.internalComponents.Count == 0)
            {
                Debug.LogWarning($"     ↳ Alert: '{device.deviceName}' has no components linked inside its Inspector array list!");
                continue;
            }

            foreach (ReplaceableComponent component in device.internalComponents)
            {
                if (component == null) continue;

                string stateColor = component.currentState == ReplaceableComponent.ComponentState.Damaged ? "orange" : "green";
                Debug.Log($"     ↳ Sub-Component: <color={stateColor}><b>{component.componentName}</b></color> is currently set to: <b>{component.currentState}</b>");

                if (component.currentState == ReplaceableComponent.ComponentState.Damaged)
                {
                    damagedComponents++;
                }
                else if (component.currentState == ReplaceableComponent.ComponentState.Repaired)
                {
                    intactComponents++;
                }
            }
        }

        // 4. Final Verdict Summary
        Debug.Log("\n================ SYSTEM STATUS VERDICT ================");
        Debug.Log($"Total Devices Spawned: {detectedDevices}");
        Debug.Log($"Intact Components (Ready to Harvest/Swap): {intactComponents}");
        Debug.Log($"Damaged Components (Requires Workshop Repair): {damagedComponents}");
        Debug.Log("=======================================================");
    }
}