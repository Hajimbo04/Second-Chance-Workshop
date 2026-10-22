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

    [Tooltip("A28: Minimum distance between screws on the tray so their visuals do not overlap.")]
    public float minScrewSpacing = 0.04f;
    [Tooltip("A28: Random attempts per screw to find a free spot before using the least crowded one.")]
    public int placementAttempts = 30;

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
        return GetRandomScrewPosition(null, null);
    }

    // A28: Picks a tray spot that keeps minScrewSpacing from other screws (found by tag) already resting there.
    public Vector3 GetRandomScrewPosition(string screwTag, GameObject ignore)
    {
        if (screwHolderPos == null) return transform.position + Vector3.up * 0.1f;

        GameObject[] others = null;
        if (!string.IsNullOrEmpty(screwTag))
        {
            try { others = GameObject.FindGameObjectsWithTag(screwTag); } catch (UnityException) { others = null; }
        }

        Vector3 best = screwHolderPos.position;
        float bestClearance = -1f;
        int attempts = Mathf.Max(1, placementAttempts);
        for (int i = 0; i < attempts; i++)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * screwScatterRadius;
            Vector3 candidate = new Vector3(screwHolderPos.position.x + r.x, screwHolderPos.position.y, screwHolderPos.position.z + r.y);

            float clearance = float.MaxValue;
            if (others != null)
            {
                foreach (GameObject o in others)
                {
                    if (o == null || o == ignore) continue;
                    Vector3 op = o.transform.position;
                    float dx = op.x - candidate.x;
                    float dz = op.z - candidate.z;
                    // Only screws actually on the tray count
                    if (Mathf.Abs(op.y - candidate.y) > 0.1f) continue;
                    clearance = Mathf.Min(clearance, Mathf.Sqrt(dx * dx + dz * dz));
                }
            }

            if (clearance >= minScrewSpacing) return candidate;
            if (clearance > bestClearance) { bestClearance = clearance; best = candidate; }
        }
        return best;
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