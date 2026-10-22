using UnityEngine; 
using UnityEngine.EventSystems; 
using System.Collections.Generic; 
using System; 
using System.Collections;

public class DisassemblyController : MonoBehaviour 
{ 
    [Header("References")] 
    public ItemPickupController itemController; 
    public ItemStateManager stateManager;

    [Header("Optional Removable Cover (Radio/Walkman/Toaster)")]
    [Tooltip("Optional: Drag BackPanel_Mesh / CassetteShell_Mesh here so it auto-hides when unbolted and reappears during Reassembly.")]
    public GameObject accessCoverMesh;

    [Header("Disassembly & Reassembly Settings")]
    public string boltTag = "Bolt";
    public int clicksToRemove = 3;
    [Tooltip("How far the bolt moves out/in per click (along its local Y axis).")]
    public float movePerClick = 0.05f;
    [Tooltip("Direction the bolt travels when unscrewing, in the BOLT's local space (e.g. 0,1,0 = local Y; 0,0,-1 = local -Z). Screwing back in uses the opposite direction.")]
    public Vector3 unscrewDirection = Vector3.up;

    [Header("Rotation Offsets (fix model pivot/axis differences)")]
    [Tooltip("Euler offset applied to the cover/back panel when it rests on the tray or is held by the tweezers.")]
    public Vector3 coverRotationOffset = Vector3.zero;
    [Tooltip("Euler offset applied to bolts when they rest on the tray or are held by the tweezers.")]
    public Vector3 boltRotationOffset = Vector3.zero;

    /// <summary>Normalized unscrew direction (local space). Falls back to local Y if zero.</summary>
    public Vector3 GetUnscrewDirection()
    {
        return unscrewDirection.sqrMagnitude > 0.0001f ? unscrewDirection.normalized : Vector3.up;
    }

    [Header("State Tracking")]
    public int totalBolts = 0;
    public int remainingParts = 0;
    public bool isReassemblingBolts = false;
    public event Action OnBoltTurned;
    public event Action OnBoltRemoved;
    private List<GameObject> boltObjects = new List<GameObject>();
    private Dictionary<GameObject, int> boltClickCounts = new Dictionary<GameObject, int>();
    
    private class BoltData
    {
        public Transform parent;
        public Vector3 localPos;
        public Quaternion localRot;
    }
    
    private Dictionary<GameObject, BoltData> boltOriginals = new Dictionary<GameObject, BoltData>();
    private Transform originalPanelParent;
    private Vector3 originalPanelLocalPos;
    private Quaternion originalPanelLocalRot;
    private bool isBackPanelReadyToRemove = false;

    void Start()
    {
        if (itemController == null) itemController = GetComponent<ItemPickupController>();
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        InitializeBolts();
    }

    private void InitializeBolts()
    {
        boltObjects.Clear();
        boltClickCounts.Clear();
        boltOriginals.Clear();
        remainingParts = 0;
        isBackPanelReadyToRemove = false;
        if (accessCoverMesh != null)
        {
            originalPanelParent = accessCoverMesh.transform.parent;
            originalPanelLocalPos = accessCoverMesh.transform.localPosition;
            originalPanelLocalRot = accessCoverMesh.transform.localRotation;
        }
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.CompareTag(boltTag))
            {
                GameObject boltObj = child.gameObject;
                boltObjects.Add(boltObj);
                boltClickCounts[boltObj] = 0;
                boltOriginals[boltObj] = new BoltData
                {
                    parent = boltObj.transform.parent,
                    localPos = boltObj.transform.localPosition,
                    localRot = boltObj.transform.localRotation
                };
                remainingParts++;
            }
        }
        totalBolts = remainingParts;
        if (totalBolts > 0)
        {
            Debug.Log($"Initialization: Found {totalBolts} bolts attached to the item.");
        }
    }

    void Update()
    {
        if (itemController == null || !itemController.isPickedUp)
            return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;
        if (Input.GetMouseButtonDown(0))
        {
            HandleClickRaycast();
        }
    }

    private void HandleClickRaycast()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.CompareTag(boltTag))
            {
                ProcessBoltClick(hit.collider.gameObject);
            }
            else if (accessCoverMesh != null && hit.collider.gameObject == accessCoverMesh && isBackPanelReadyToRemove)
            {
                ExtractBackPanel();
            }
        }
    }

    private void ProcessBoltClick(GameObject bolt)
    {
        if (!boltClickCounts.ContainsKey(bolt))
        {
            boltClickCounts[bolt] = isReassemblingBolts ? clicksToRemove : 0;
        }
        if (!isReassemblingBolts)
        {
            if (stateManager != null && stateManager.currentState != ItemState.Disassembly && stateManager.currentState != ItemState.Inspection)
                return;
            boltClickCounts[bolt]++;
            bolt.transform.Translate(GetUnscrewDirection() * movePerClick, Space.Self);
            OnBoltTurned?.Invoke();
            if (boltClickCounts[bolt] >= clicksToRemove)
            {
                remainingParts = Mathf.Max(0, remainingParts - 1);
                Debug.Log($"Bolt removed. Remaining parts: {remainingParts}");
                OnBoltRemoved?.Invoke();
                WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
                if (holders != null)
                {
                    bolt.transform.SetParent(null);
                    StartCoroutine(FlyBoltToTray(bolt, holders));
                }
                else
                {
                    bolt.SetActive(false); 
                }
                if (remainingParts <= 0)
                {
                    if (accessCoverMesh != null)
                    {
                        isBackPanelReadyToRemove = true;
                        Debug.Log("All bolts removed! Click the Back Panel to remove it.");
                    }
                    else
                    {
                        if (stateManager != null)
                        {
                            stateManager.ChangeState(ItemState.InternalRepair);
                            Debug.Log("All bolts removed! Phase updated to InternalRepair.");
                        }
                    }
                }
            }
        }
        else
        {
            if (boltClickCounts[bolt] <= 0)
            {
                Debug.Log("This bolt is already fully tightened!");
                return;
            }
            boltClickCounts[bolt]--;
            bolt.transform.Translate(-GetUnscrewDirection() * movePerClick, Space.Self);
            OnBoltTurned?.Invoke();
            if (boltClickCounts[bolt] <= 0)
            {
                remainingParts++;
                int boltsLeftToTighten = Mathf.Max(0, totalBolts - remainingParts);
                Debug.Log($"Bolt tightened! ({remainingParts}/{totalBolts} bolts secured, {boltsLeftToTighten} remaining).");
                if (remainingParts >= totalBolts)
                {
                    isReassemblingBolts = false;
                    PartInstallationController installCtrl = GetComponent<PartInstallationController>();
                    SurfaceCleaning cleanCtrl = GetComponent<SurfaceCleaning>();
                    SurfacePainting paintCtrl = GetComponent<SurfacePainting>();
                    SaveManager saveMgr = FindFirstObjectByType<SaveManager>();
                    bool isPartInstalled = (installCtrl == null || installCtrl.cleanPartObject == null || installCtrl.cleanPartObject.activeSelf);
                    bool isSurfaceCleaned = (cleanCtrl == null || cleanCtrl.isClean);
                    bool isSprayUnlocked = (saveMgr != null) && saveMgr.IsToolUnlocked(2);
                    bool isSurfacePainted = !isSprayUnlocked || (paintCtrl == null || paintCtrl.isPainted);
                    if (stateManager != null)
                    {
                        if (isPartInstalled && isSurfaceCleaned && isSurfacePainted)
                        {
                            stateManager.ChangeState(ItemState.Completed);
                            Debug.Log("All bolts screwed back in! Item restoration is 100% Completed! Put the item on the table and deliver the job.");
                        }
                        else if (isPartInstalled && !isSurfaceCleaned)
                        {
                            stateManager.ChangeState(ItemState.SurfacePrep);
                            Debug.Log("All bolts screwed back in! Now press [1] to scrub and clean the outer casing.");
                        }
                        else if (isPartInstalled && isSurfaceCleaned && !isSurfacePainted)
                        {
                            stateManager.ChangeState(ItemState.Finishing);
                            Debug.Log("All bolts screwed back in! Now press [2] to spray paint the outer casing.");
                        }
                        else
                        {
                            stateManager.ChangeState(ItemState.Disassembly);
                            Debug.Log("Bolts screwed back in before internal repair was finished. State reset to Disassembly so you can unscrew them again anytime!");
                        }
                    }
                }
            }
        }
    }

    private void ExtractBackPanel()
    {
        isBackPanelReadyToRemove = false; 
        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null && accessCoverMesh != null)
        {
            accessCoverMesh.transform.SetParent(null);
            StartCoroutine(FlyPanelToTable(accessCoverMesh, holders));
        }
        else if (accessCoverMesh != null)
        {
            accessCoverMesh.SetActive(false); 
            if (stateManager != null) stateManager.ChangeState(ItemState.InternalRepair);
        }
    }

    private IEnumerator FlyPanelToTable(GameObject panel, WorkbenchPartHolders holders)
    {
        Vector3 startPos = panel.transform.position;
        Quaternion startRot = panel.transform.rotation;
        Vector3 targetPos = holders.GetBackPanelPosition();
        Quaternion targetRot = holders.GetBackPanelRotation() * Quaternion.Euler(coverRotationOffset);
        Collider col = panel.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        float duration = 0.5f; 
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.2f; 
            panel.transform.position = currentPos;
            panel.transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
            yield return null;
        }
        panel.transform.position = targetPos;
        panel.transform.rotation = targetRot;
        if (col != null) col.enabled = true;
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.InternalRepair);
            Debug.Log("Back Panel removed! Phase updated to InternalRepair.");
        }
    }

    private IEnumerator FlyBoltToTray(GameObject bolt, WorkbenchPartHolders holders)
    {
        Vector3 startPos = bolt.transform.position;
        Quaternion startRot = bolt.transform.rotation;
        Vector3 targetPos = holders.GetRandomScrewPosition(boltTag, bolt);
        Quaternion targetRot = holders.GetRandomScrewRotation() * Quaternion.Euler(boltRotationOffset);
        Collider col = bolt.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        float duration = 0.4f; 
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.15f;
            bolt.transform.position = currentPos;
            bolt.transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
            yield return null;
        }
        bolt.transform.position = targetPos;
        bolt.transform.rotation = targetRot;
        if (col != null) col.enabled = true;
    }

    public void PrepareBoltForReassembly(GameObject bolt)
    {
        isReassemblingBolts = true;
        boltClickCounts[bolt] = clicksToRemove;
        Debug.Log($"[Disassembly] {bolt.name} loosely placed! Left-Click it {clicksToRemove} times to tighten it down.");
    }

    public void BeginBoltReassembly() { }

    public void SweepDetachedParts()
    {
        if (boltObjects != null)
        {
            foreach (GameObject bolt in boltObjects)
            {
                if (bolt != null && !bolt.transform.IsChildOf(this.transform))
                {
                    Destroy(bolt);
                }
            }
        }
        if (accessCoverMesh != null && !accessCoverMesh.transform.IsChildOf(this.transform))
        {
            Destroy(accessCoverMesh);
        }
        Debug.Log("[Auto-Sweep] Swept loose Donor screws and back panel off the table!");
    }
}