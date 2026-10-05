using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System;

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
        remainingParts = 0;

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.CompareTag(boltTag))
            {
                GameObject boltObj = child.gameObject;
                boltObjects.Add(boltObj);
                boltClickCounts[boltObj] = 0;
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
                bolt.SetActive(false);
                remainingParts = Mathf.Max(0, remainingParts - 1);
                Debug.Log($"Bolt removed. Remaining parts: {remainingParts}");

                // BROADCAST AUDIO EVENT: Bolt Removed
                OnBoltRemoved?.Invoke();

                if (remainingParts <= 0)
                {
                    if (accessCoverMesh != null)
                    {
                        accessCoverMesh.SetActive(false);
                    }

                    if (stateManager != null)
                    {
                        stateManager.ChangeState(ItemState.InternalRepair);
                        Debug.Log("All bolts removed! Phase updated to InternalRepair.");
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

    /// <summary>
    /// Phase 10.3 (Fixes Bug #8): Re-enables all bolts in their backed-out position
    /// so the player must click each bolt 3 times to screw it back in.
    /// Can also be called when closing up a Donor Device!
    /// </summary>
    public void BeginBoltReassembly()
    {
        isReassemblingBolts = true;
        remainingParts = 0;

        if (accessCoverMesh != null)
        {
            accessCoverMesh.SetActive(true);
        }

        foreach (GameObject bolt in boltObjects)
        {
            if (bolt != null)
            {
                bolt.SetActive(true);
                boltClickCounts[bolt] = clicksToRemove;
            }
        }

        Debug.Log($"[Disassembly] Bolts & Back Cover placed back in position! Click each of the {totalBolts} bolts {clicksToRemove} times to screw them in.");
    }
}