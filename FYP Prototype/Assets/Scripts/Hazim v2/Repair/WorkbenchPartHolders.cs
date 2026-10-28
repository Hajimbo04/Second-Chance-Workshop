using UnityEngine;

public class WorkbenchPartHolders : MonoBehaviour
{
    [Header("Holder Transforms")]
    [Tooltip("The transform where the Back Panel will rest when removed.")]
    public Transform backPanelHolderPos;
        
    [Tooltip("The center point of the tray/bowl where screws will randomly scatter.")]
    public Transform screwHolderPos;

    [Header("Donor Part Offset (F26)")]
    [Tooltip("Optional separate transform for Donor Back Panel. If unassigned, uses donorBackPanelOffset from backPanelHolderPos.")]
    public Transform donorBackPanelHolderPos;
    [Tooltip("World offset applied to Donor Back Panels so they don't clip into Customer Back Panels.")]
    public Vector3 donorBackPanelOffset = new Vector3(0.28f, 0f, 0f);

    [Header("Trash Bin Target (F29)")]
    [Tooltip("Transform spot in the scene (e.g. small trash/e-waste bin) where bad parts will fly to.")]
    public Transform trashBinSpot;
    [Tooltip("How far parts can scatter around the center of the trash bin.")]
    public float trashScatterRadius = 0.08f;

    [Header("Scatter Settings")]
    [Tooltip("How far screws can randomly scatter from the center of the Screw Holder.")]
    public float screwScatterRadius = 0.15f;

    [Tooltip("Minimum distance between screws on the tray so their visuals do not overlap.")]
    public float minScrewSpacing = 0.04f;
    [Tooltip("Random attempts per screw to find a free spot before using the least crowded one.")]
    public int placementAttempts = 30;

    public Vector3 GetBackPanelPosition(bool isCustomerItem = true)
    {
        if (!isCustomerItem)
        {
            if (donorBackPanelHolderPos != null) return donorBackPanelHolderPos.position;
            if (backPanelHolderPos != null) return backPanelHolderPos.position + donorBackPanelOffset;
            return transform.position + Vector3.up * 0.1f + donorBackPanelOffset;
        }
        if (backPanelHolderPos != null) return backPanelHolderPos.position;
        return transform.position + Vector3.up * 0.1f;
    }

    public Quaternion GetBackPanelRotation(bool isCustomerItem = true)
    {
        if (!isCustomerItem && donorBackPanelHolderPos != null) return donorBackPanelHolderPos.rotation;
        if (backPanelHolderPos != null) return backPanelHolderPos.rotation;
        return Quaternion.identity;
    }

    public Vector3 GetRandomScrewPosition()
    {
        return GetRandomScrewPosition(null, null);
    }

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
                    if (Mathf.Abs(op.y - candidate.y) > 0.1f) continue;
                    clearance = Mathf.Min(clearance, Mathf.Sqrt(dx * dx + dz * dz));
                }
            }

            if (clearance >= minScrewSpacing) return candidate;
            if (clearance > bestClearance) { bestClearance = clearance; best = candidate; }
        }
        return best;
    }

    public Vector3 GetTrashBinPosition()
    {
        if (trashBinSpot == null) return transform.position + Vector3.up * 0.1f;
        Vector2 r = UnityEngine.Random.insideUnitCircle * trashScatterRadius;
        return new Vector3(trashBinSpot.position.x + r.x, trashBinSpot.position.y, trashBinSpot.position.z + r.y);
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
        if (trashBinSpot != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(trashBinSpot.position, Mathf.Max(0.05f, trashScatterRadius));
        }
    }
}
