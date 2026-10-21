using UnityEngine;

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

    public Vector3 GetBackPanelPosition()
    {
        if (backPanelHolderPos != null) return backPanelHolderPos.position;
        return transform.position + Vector3.up * 0.1f; // Fallback
    }

    public Quaternion GetBackPanelRotation()
    {
        if (backPanelHolderPos != null) return backPanelHolderPos.rotation;
        return Quaternion.identity;
    }

    public Vector3 GetRandomScrewPosition()
    {
        if (screwHolderPos == null) return transform.position + Vector3.up * 0.1f;
        Vector2 randomPoint = UnityEngine.Random.insideUnitCircle * screwScatterRadius;
        return new Vector3(
            screwHolderPos.position.x + randomPoint.x,
            screwHolderPos.position.y,
            screwHolderPos.position.z + randomPoint.y
        );
    }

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