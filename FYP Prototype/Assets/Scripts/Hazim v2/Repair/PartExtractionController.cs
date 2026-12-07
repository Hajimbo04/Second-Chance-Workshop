using UnityEngine;
using UnityEngine.EventSystems;
using System;
using System.Collections.Generic;

public class PartExtractionController : MonoBehaviour
{
    [System.Serializable]
    public class ExtractablePartEntry
    {
        [Tooltip("Optional label or part ID for identification (e.g. Battery_9v, Tuner_PCB, Speaker_Driver)")]
        public string partID;

        [Tooltip("The broken part GameObject in the item hierarchy (tagged BrokenPart with a collider)")]
        public GameObject brokenPartObject;

        [Tooltip("The ghost socket GameObject to activate when this specific part is extracted")]
        public GameObject ghostSocket;
    }

    [Header("References")] 
    public ItemStateManager stateManager; 
    public ItemPickupController pickupController;

    [Tooltip("Reference to the in-world physical drawer system.")]
    public DiegeticInventoryDrawer partsDrawer;

    [Header("Settings")]
    public string brokenPartTag = "BrokenPart";

    [Header("Single Part (Default / Fallback)")]
    [Tooltip("The transparent 'Ghost' placeholder to show after extraction.")]
    public GameObject ghostSocket;

    [Header("Trash Animation Settings (F29)")]
    [Tooltip("Optional override transform for trash spot. If null, automatically looks for WorkbenchPartHolders.trashBinSpot.")]
    public Transform trashBinSpot;
    [Tooltip("Duration in seconds for bad parts to fly into the trash bin.")]
    public float trashFlyDuration = 0.5f;
    [Tooltip("Peak arc height above the straight path during flight.")]
    public float trashArcHeight = 0.35f;

    [Header("Extra Parts Configuration")]
    [Tooltip("Drag and drop extra extractable parts and their corresponding ghost sockets here.")]
    public List<ExtractablePartEntry> extraParts = new List<ExtractablePartEntry>();

    public event Action<string, float, string> OnBrokenPartExtracted;
    public event Action<string, float, string, Vector3> OnPartExtractedAtPosition;

    void Start()
    {
        if (stateManager == null)
        {
            stateManager = GetComponent<ItemStateManager>();
        }
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }
        if (pickupController == null)
        {
            pickupController = GetComponent<ItemPickupController>();
        }
        
        if (partsDrawer == null)
        {
            partsDrawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
        }

        // Ensure ghost sockets start hidden
        if (ghostSocket != null) ghostSocket.SetActive(false);
        if (extraParts != null)
        {
            foreach (var extra in extraParts)
            {
                if (extra != null && extra.ghostSocket != null)
                {
                    extra.ghostSocket.SetActive(false);
                }
            }
        }
    }

    void Update()
    {
        if (pickupController == null || !pickupController.isPickedUp) return;
        // F36: Allow part extraction whenever the access cover is off (or if the item has no cover)
        if (stateManager != null && stateManager.IsCoverAttached()) return;
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive) return;

        // Prevent click bleed-through from back-panel removal (same frame and while panel is flying to the table)
        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis != null && (dis.isPanelFlying || dis.lastPanelExtractFrame == Time.frameCount))
            return;

        // Bug a44: Do not extract internal parts if tweezers are currently holding a part or just placed/dropped one this frame
        ReassemblyController reassembly = GetComponent<ReassemblyController>();
        if (reassembly != null && (reassembly.IsHoldingPart || reassembly.LastActionFrame == Time.frameCount))
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;
        PartsBinUIController pBin = FindFirstObjectByType<PartsBinUIController>();
        if (pBin != null && pBin.isPartSelected) 
            return;
        if (Input.GetMouseButtonDown(0))
        {
            HandleExtractionRaycast();
        }
    }

    private void HandleExtractionRaycast()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            // Bug a44: If the player clicked on a loose part on the workbench (cover, screw, or replacement part), do not extract internal parts behind it
            if (hit.collider.GetComponent<PhysicalReplacementPart>() != null)
                return;
            DisassemblyController dis = GetComponent<DisassemblyController>();
            if (dis != null)
            {
                if (dis.accessCoverMesh != null &&
                    (hit.collider.gameObject == dis.accessCoverMesh || hit.collider.transform.IsChildOf(dis.accessCoverMesh.transform)))
                    return;

                if (!string.IsNullOrEmpty(dis.boltTag) && IsColliderPartOfBolt(hit.collider.transform, dis.boltTag))
                    return;
            }

            if (hit.collider.CompareTag(brokenPartTag))
            {
                ExtractPart(hit.collider.gameObject);
                return;
            }
            if (hit.collider.transform.IsChildOf(this.transform)) continue;
            return;
        }
    }

    private bool IsColliderPartOfBolt(Transform t, string boltTag)
    {
        Transform curr = t;
        while (curr != null)
        {
            if (curr.CompareTag(boltTag)) return true;
            curr = curr.parent;
        }
        return false;
    }

    private void ExtractPart(GameObject part)
    {
        bool isCustomer = (pickupController != null && pickupController.isCustomerItem);
        ReplaceableComponent pcgComponent = part.GetComponent<ReplaceableComponent>();
        BrokenPartData data = part.GetComponent<BrokenPartData>();
        string pName = data != null ? data.partName : (pcgComponent != null ? pcgComponent.componentName : part.name);
        float pWeight = data != null ? data.weightKg : (pcgComponent != null ? pcgComponent.eWasteWeightKg : 0.15f);
        string pMat = data != null ? data.materialType : "Circuitry";
        Vector3 extractPos = part.transform.position;

        // Fire audio and waste telemetry for both customer items and scavenged donor items
        OnBrokenPartExtracted?.Invoke(pName, pWeight, pMat);
        OnPartExtractedAtPosition?.Invoke(pName, pWeight, pMat, extractPos);

        if (!isCustomer)
        {
            if (pcgComponent != null && pcgComponent.currentState == ReplaceableComponent.ComponentState.Repaired)
            {
                string partID = pcgComponent.componentName;
                StartCoroutine(AnimatePartToDrawer(part, partID));
            }
            else
            {
                Debug.Log($"[Scavenging] Trashed part '{part.name}' (componentName='{(pcgComponent != null ? pcgComponent.componentName : "NO ReplaceableComponent")}', state={(pcgComponent != null ? pcgComponent.currentState.ToString() : "n/a")}). Flying to trash bin.");
                StartCoroutine(AnimatePartToTrash(part));
            }
            return;
        }

        Debug.Log($"Extracted: {pName}. Sent {pWeight}kg of {pMat} to Waste Tracker.");
        StartCoroutine(AnimatePartToTrash(part));

        // Find matching ghost socket for this extracted part
        GameObject socketToActivate = FindGhostSocketForPart(part, pcgComponent);
        if (socketToActivate != null)
        {
            socketToActivate.SetActive(true);
        }

        if (stateManager != null)
        {
            stateManager.EvaluateOverallItemState();
            Debug.Log("Broken part removed! Take a replacement part from the drawer and click the green GhostSocket.");
        }
    }

    private GameObject FindGhostSocketForPart(GameObject part, ReplaceableComponent pcgComponent)
    {
        if (extraParts != null && extraParts.Count > 0)
        {
            // 1. Direct GameObject reference match
            foreach (var entry in extraParts)
            {
                if (entry != null && entry.brokenPartObject == part && entry.ghostSocket != null)
                {
                    return entry.ghostSocket;
                }
            }

            // 2. Component Name match
            if (pcgComponent != null && !string.IsNullOrEmpty(pcgComponent.componentName))
            {
                foreach (var entry in extraParts)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.partID) &&
                        string.Equals(entry.partID.Trim(), pcgComponent.componentName.Trim(), StringComparison.OrdinalIgnoreCase) &&
                        entry.ghostSocket != null)
                    {
                        return entry.ghostSocket;
                    }
                }
            }

            // 3. Name substring match
            foreach (var entry in extraParts)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.partID) &&
                    part.name.IndexOf(entry.partID.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 &&
                    entry.ghostSocket != null)
                {
                    return entry.ghostSocket;
                }
            }
        }

        // Fall back to the default single ghostSocket
        return ghostSocket;
    }

    private Vector3 ResolveTrashBinTarget()
    {
        if (trashBinSpot != null)
        {
            return trashBinSpot.position;
        }

        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null && holders.trashBinSpot != null)
        {
            return holders.GetTrashBinPosition();
        }

        GameObject taggedTrash = GameObject.FindGameObjectWithTag("TrashBin");
        if (taggedTrash != null)
        {
            return taggedTrash.transform.position;
        }

        return Vector3.zero;
    }

    private System.Collections.IEnumerator AnimatePartToTrash(GameObject part)
    {
        Vector3 targetPos = ResolveTrashBinTarget();

        // If no trash bin position exists anywhere in the scene, simply deactivate immediately
        if (targetPos == Vector3.zero && trashBinSpot == null)
        {
            part.SetActive(false);
            yield break;
        }

        Collider col = part.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        part.transform.SetParent(null);

        Vector3 startPos = part.transform.position;
        Quaternion startRot = part.transform.rotation;
        Quaternion targetRot = startRot * UnityEngine.Random.rotation;
        Vector3 startScale = part.transform.localScale;
        Vector3 endScale = startScale * 0.2f;

        float duration = Mathf.Max(0.1f, trashFlyDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * trashArcHeight;

            part.transform.position = currentPos;
            part.transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
            part.transform.localScale = Vector3.Lerp(startScale, endScale, smoothT);

            yield return null;
        }

        part.SetActive(false);
    }

    private System.Collections.IEnumerator AnimatePartToDrawer(GameObject part, string partID)
    {
        Collider col = part.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        part.transform.SetParent(null);
        if (partsDrawer != null)
        {
            partsDrawer.OpenDrawer();
        }
        Vector3 startPos = part.transform.position;
        Vector3 startScale = part.transform.localScale;
        Vector3 targetPos = (partsDrawer != null && partsDrawer.dropPoint != null) ? partsDrawer.dropPoint.position : startPos + (Vector3.down * 0.5f);
        float duration = 0.5f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            
            part.transform.position = Vector3.Lerp(startPos, targetPos, smoothT);
            part.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, smoothT);
            
            yield return null;
        }
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin != null) partsBin.AddSalvagedPart(partID);
        Debug.Log($"[Scavenging] Harvested working {partID}! Added to Parts Bin inventory (salvaged).");
        part.SetActive(false);
    }
}
