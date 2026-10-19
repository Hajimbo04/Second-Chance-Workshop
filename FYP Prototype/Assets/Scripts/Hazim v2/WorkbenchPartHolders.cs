using UnityEngine;

/// <summary>
/// Phase 17.1: Central hub for the Workbench that calculates where disassembled parts should physically rest.
/// </summary>
public class WorkbenchPartHolders : MonoBehaviour
{
    [Header("Holder Transforms")]
    [Tooltip("The transform where the Back Panel will rest when removed.")]
    public Transform backPanelHolderPos;
        
    [Tooltip("The center point of the tray/bowl where screws will randomly scatter.")]
    public Transform screwHolderPos;

    [Header("Scatter Settings")]
    [Tooltip("How far screws can randomly scatter from the center of the Screw Holder.")]
    public float screwScatterRadius = 0.15f;

    // --- Public API for Disassembly (Phase 17.2) ---

    /// <summary>
    /// Returns the exact resting position for the back panel.
    /// </summary>
    public Vector3 GetBackPanelPosition()
    {
        if (backPanelHolderPos != null) return backPanelHolderPos.position;
        return transform.position + Vector3.up * 0.1f; // Fallback
    }

    /// <summary>
    /// Returns the resting rotation for the back panel.
    /// </summary>
    public Quaternion GetBackPanelRotation()
    {
        if (backPanelHolderPos != null) return backPanelHolderPos.rotation;
        return Quaternion.identity; // Fallback
    }

    /// <summary>
    /// Calculates a random scattered position around the screw holder.
    /// Keeps the Y-axis strictly fixed so screws don't float or sink into the wood.
    /// </summary>
    public Vector3 GetRandomScrewPosition()
    {
        if (screwHolderPos == null) return transform.position + Vector3.up * 0.1f;

        Vector2 randomPoint = UnityEngine.Random.insideUnitCircle * screwScatterRadius;
            
        // Apply the 2D scatter to the 3D X and Z axes, keeping the exact Y height of the holder
        return new Vector3(
            screwHolderPos.position.x + randomPoint.x,
            screwHolderPos.position.y, // Strictly maintain table height
            screwHolderPos.position.z + randomPoint.y
        );
    }

    /// <summary>
    /// Generates a random Y-rotation for the scattered screw so they look naturally dropped.
    /// </summary>
    public Quaternion GetRandomScrewRotation()
    {
        float randomYSpin = UnityEngine.Random.Range(0f, 360f);
            
        Quaternion baseRot = screwHolderPos != null ? screwHolderPos.rotation : Quaternion.identity;
        return baseRot * Quaternion.Euler(0, randomYSpin, 0);
    }
        
    private void OnDrawGizmosSelected()
    {
        if (screwHolderPos != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(screwHolderPos.position, screwScatterRadius);
        }
    }
}