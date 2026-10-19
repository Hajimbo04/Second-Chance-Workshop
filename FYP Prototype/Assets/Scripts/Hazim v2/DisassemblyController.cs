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

    [Header("State Tracking (Phase 10.3 - Bug #8 Fix)")]
    public int totalBolts = 0;
    public int remainingParts = 0;
    public bool isReassemblingBolts = false;

    // --- Audio Events Broadcasters ---
    public event Action OnBoltTurned;
    public event Action OnBoltRemoved;

    private List<GameObject> boltObjects = new List<GameObject>();
    private Dictionary<GameObject, int> boltClickCounts = new Dictionary<GameObject, int>();

    // --- PHASE 17.2 & 17.3: ORIGINAL TRANSFORM MEMORY ---
    private class BoltData
    {
        public Transform parent;
        public Vector3 localPos;
        public Quaternion localRot;
    }
    private Dictionary<GameObject, BoltData> boltOriginals = new Dictionary<GameObject, BoltData>();

    // Memory for the Back Panel
    private Transform originalPanelParent;
    private Vector3 originalPanelLocalPos;
    private Quaternion originalPanelLocalRot;
    private bool isBackPanelReadyToRemove = false;

    void Start()
    {
        if (itemController == null)
        {
            itemController = GetComponent<ItemPickupController>();
        }
        if (stateManager == null)
        {
            stateManager = GetComponent<ItemStateManager>();
        }
        if (stateManager == null)
        {
            stateManager = FindFirstObjectByType<ItemStateManager>();
        }

        InitializeBolts();
    }

    private void InitializeBolts()
    {
        boltObjects.Clear();
        boltClickCounts.Clear();
        boltOriginals.Clear();
        remainingParts = 0;
        isBackPanelReadyToRemove = false;

        // Store original back panel transform for Reassembly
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
                
                // Store original transforms so they can snap back for Reassembly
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

        // Ignore 3D bolt clicks if the cursor is clicking on a 2D UI element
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
            // --- PHASE 17.3: CLICKING THE BACK PANEL ---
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

        // --- MODE A: UNBOLTING (Disassembly Phase) ---
        if (!isReassemblingBolts)
        {
            if (stateManager != null && stateManager.currentState != ItemState.Disassembly && stateManager.currentState != ItemState.Inspection)
                return;

            boltClickCounts[bolt]++;
            bolt.transform.Translate(Vector3.up * movePerClick, Space.Self);

            // BROADCAST AUDIO EVENT: Bolt Turned
            OnBoltTurned?.Invoke();

            if (boltClickCounts[bolt] >= clicksToRemove)
            {
                remainingParts = Mathf.Max(0, remainingParts - 1);
                Debug.Log($"Bolt removed. Remaining parts: {remainingParts}");

                // BROADCAST AUDIO EVENT: Bolt Removed
                OnBoltRemoved?.Invoke();

                // --- PHASE 17.2: PHYSICAL BOLT FLIGHT ---
                WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
                if (holders != null)
                {
                    bolt.transform.SetParent(null);
                    StartCoroutine(FlyBoltToTray(bolt, holders));
                }
                else
                {
                    bolt.SetActive(false); // Fallback if no table is found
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
                        // Fallback if item has no back panel
                        if (stateManager != null)
                        {
                            stateManager.ChangeState(ItemState.InternalRepair);
                            Debug.Log("All bolts removed! Phase updated to InternalRepair.");
                        }
                    }
                }
            }
        }
        // --- MODE B: REVERSE-BOLTING (Reassembly Phase - Fixes Bug #8) ---
        else
        {
            // Ignore clicking a bolt that is already fully tightened (0 clicks remaining)
            if (boltClickCounts[bolt] <= 0)
            {
                Debug.Log("This bolt is already fully tightened!");
                return;
            }

            boltClickCounts[bolt]--;
            bolt.transform.Translate(-Vector3.up * movePerClick, Space.Self);

            // BROADCAST AUDIO EVENT: Bolt Turned
            OnBoltTurned?.Invoke();

            if (boltClickCounts[bolt] <= 0)
            {
                remainingParts++;
                int boltsLeftToTighten = Mathf.Max(0, totalBolts - remainingParts);
                Debug.Log($"Bolt tightened! ({remainingParts}/{totalBolts} bolts secured, {boltsLeftToTighten} remaining).");

                if (remainingParts >= totalBolts)
                {
                    isReassemblingBolts = false;

                    // Check if the item is actually repaired & cleaned/painted, or if the player just closed an unfixed item early!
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
                            // If the player screwed the bolts back in WITHOUT replacing the broken part (e.g. closing up a Donor Device or changing their mind),
                            // return to ItemState.Disassembly so they can still unscrew the bolts again anytime!
                            stateManager.ChangeState(ItemState.Disassembly);
                            Debug.Log("Bolts screwed back in before internal repair was finished. State reset to Disassembly so you can unscrew them again anytime!");
                        }
                    }
                }
            }
        }
    }

    // --- PHASE 17.3: PANEL EXTRACTION ---
    private void ExtractBackPanel()
    {
        isBackPanelReadyToRemove = false; // Prevent double-clicking
        
        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null && accessCoverMesh != null)
        {
            accessCoverMesh.transform.SetParent(null);
            StartCoroutine(FlyPanelToTable(accessCoverMesh, holders));
        }
        else if (accessCoverMesh != null)
        {
            accessCoverMesh.SetActive(false); // Fallback
            if (stateManager != null) stateManager.ChangeState(ItemState.InternalRepair);
        }
    }

    private IEnumerator FlyPanelToTable(GameObject panel, WorkbenchPartHolders holders)
    {
        Vector3 startPos = panel.transform.position;
        Quaternion startRot = panel.transform.rotation;
        
        Vector3 targetPos = holders.GetBackPanelPosition();
        Quaternion targetRot = holders.GetBackPanelRotation();

        Collider col = panel.GetComponent<Collider>();
        if (col != null) col.enabled = false;

        float duration = 0.5f; // Slightly slower than bolts because it's heavier
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.2f; // Slight arc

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

    // --- PHASE 17.2: PHYSICAL FLIGHT COROUTINE ---
    private IEnumerator FlyBoltToTray(GameObject bolt, WorkbenchPartHolders holders)
    {
        Vector3 startPos = bolt.transform.position;
        Quaternion startRot = bolt.transform.rotation;
        
        Vector3 targetPos = holders.GetRandomScrewPosition();
        Quaternion targetRot = holders.GetRandomScrewRotation();

        // Disable collider so it doesn't block raycasts while sitting in the tray
        Collider col = bolt.GetComponent<Collider>();
        if (col != null) col.enabled = false;

        float duration = 0.4f; // Takes 0.4 seconds to fly to the table
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0, 1, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            
            // Add a small physical arc to the toss so it looks like it's thrown!
            currentPos.y += Mathf.Sin(smoothT * Mathf.PI) * 0.15f;

            bolt.transform.position = currentPos;
            bolt.transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);

            yield return null;
        }

        bolt.transform.position = targetPos;
        bolt.transform.rotation = targetRot;
        
        // Re-enable collider for Phase 18 (Tweezers) later
        if (col != null) col.enabled = true;
    }

    /// <summary>
    /// Phase 10.3 (Fixes Bug #8): Re-enables all bolts in their backed-out position
    /// so the player must click each bolt 3 times to screw it back in.
    /// Phase 17.2 Update: Snaps them back from the table to their original backed-out positions!
    /// </summary>
    public void BeginBoltReassembly()
    {
        // isReassemblingBolts = true;
        // remainingParts = 0;

        // if (accessCoverMesh != null)
        // {
        //     accessCoverMesh.SetActive(true);
        //     accessCoverMesh.transform.SetParent(originalPanelParent);
        //     accessCoverMesh.transform.localPosition = originalPanelLocalPos;
        //     accessCoverMesh.transform.localRotation = originalPanelLocalRot;
        // }

        // foreach (GameObject bolt in boltObjects)
        // {
        //     if (bolt != null)
        //     {
        //         bolt.SetActive(true);
        //         boltClickCounts[bolt] = clicksToRemove;
                
        //         // --- PHASE 17.2: SNAP BACK FROM TRAY FOR REASSEMBLY ---
        //         if (boltOriginals.TryGetValue(bolt, out BoltData orig))
        //         {
        //             bolt.transform.SetParent(orig.parent);
        //             // Position it perfectly at the "backed-out" distance
        //             bolt.transform.localPosition = orig.localPos + (Vector3.up * movePerClick * clicksToRemove);
        //             bolt.transform.localRotation = orig.localRot;
        //         }
        //     }
        // }

        // Debug.Log($"[Disassembly] Bolts & Back Cover placed back in position! Click each of the {totalBolts} bolts {clicksToRemove} times to screw them in.");
    }
}