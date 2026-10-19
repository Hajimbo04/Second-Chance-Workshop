using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class ReassemblyController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    public DisassemblyController disassemblyController;

    [Header("Ghost Visuals")]
    [Tooltip("The translucent green material applied to the auto-generated ghost sockets.")]
    public Material ghostMaterial;

    [Header("Ghost Tracking (Auto-Populated)")]
    public GameObject backPanelGhost;
    public List<GameObject> boltGhosts = new List<GameObject>();

    [HideInInspector] public bool isBackPanelInstalled = false;
    private bool hasGeneratedGhosts = false;
    private int boltsInstalledCount = 0;

    // --- PHASE 18.3: STRICT SOCKET VERIFICATION ---
    // This dictionary maps the fake Ghost object to the real physical object it belongs to.
    private Dictionary<GameObject, GameObject> ghostToOriginalMap = new Dictionary<GameObject, GameObject>();

    [Header("Phase 18.2: 3D Tweezers")]
    public float followSpeed = 20f;
    public float rotationSpeed = 15f;
    [Tooltip("How high the part hovers above the surface it's dragged across.")]
    public float hoverHeight = 0.05f;

    private GameObject heldPart = null;
    private Collider heldPartCollider = null;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();

        // Delay generation by 0.1s to allow DisassemblyController to fully cache its original transforms
        Invoke("GenerateGhosts", 0.1f);
    }

    private void GenerateGhosts()
    {
        if (hasGeneratedGhosts) return;
        hasGeneratedGhosts = true;

        if (disassemblyController == null) return;

        // 1. Clone the Back Panel
        if (disassemblyController.accessCoverMesh != null)
        {
            backPanelGhost = CreateGhost(disassemblyController.accessCoverMesh, "Ghost_BackPanel");
        }

        // 2. Clone all Bolts found on the object
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.CompareTag(disassemblyController.boltTag) && !child.name.Contains("Ghost"))
            {
                GameObject boltGhost = CreateGhost(child.gameObject, "Ghost_" + child.name);
                boltGhosts.Add(boltGhost);
            }
        }

        Debug.Log($"[Reassembly] Auto-generated 1 Back Panel Ghost and {boltGhosts.Count} Bolt Ghosts.");
    }

    private GameObject CreateGhost(GameObject original, string ghostName)
    {
        GameObject ghost = Instantiate(original, original.transform.parent);
        ghost.name = ghostName;
        
        ghost.transform.localPosition = original.transform.localPosition;
        ghost.transform.localRotation = original.transform.localRotation;
        ghost.transform.localScale = original.transform.localScale;

        // --- PHASE 18.3: INTERACTIVE TRIGGERS ---
        // Instead of destroying the collider, we turn it into a trigger.
        // This allows physics raycasts to click the ghost without it blocking solid physical objects!
        Collider col = ghost.GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
            ghost.gameObject.tag = "GhostSocket"; // Re-use our tag from Phase 6
        }
        
        // Map the ghost so we can verify correct installation later
        ghostToOriginalMap[ghost] = original;

        // Strip out all gameplay scripts
        MonoBehaviour[] scripts = ghost.GetComponentsInChildren<MonoBehaviour>();
        foreach(MonoBehaviour script in scripts) Destroy(script);

        // Swap every material slot to the translucent green material
        if (ghostMaterial != null)
        {
            Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>();
            foreach(Renderer r in renderers)
            {
                Material[] newMats = new Material[r.materials.Length];
                for(int i = 0; i < newMats.Length; i++) newMats[i] = ghostMaterial;
                r.materials = newMats;
            }
        }

        ghost.SetActive(false);
        return ghost;
    }

    void Update()
    {
        if (stateManager == null) return;

        if (stateManager.currentState == ItemState.Reassembly)
        {
            // Phase 18.3: Enforce strict ordering (Show panel first, bolts later)
            if (backPanelGhost != null && !isBackPanelInstalled && !backPanelGhost.activeSelf)
            {
                backPanelGhost.SetActive(true);
            }
            // Fallback: If this specific 3D model doesn't have a back panel, just show the bolts immediately
            else if (backPanelGhost == null && !isBackPanelInstalled)
            {
                isBackPanelInstalled = true;
                foreach (GameObject boltGhost in boltGhosts)
                {
                    if (boltGhost != null) boltGhost.SetActive(true);
                }
            }

            HandleTweezerInput();
        }
    }

    private void HandleTweezerInput()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (Input.GetMouseButtonDown(0))
        {
            if (heldPart == null) TryPickUpPart();
            else TryInstallPart(); 
        }

        if (Input.GetMouseButtonDown(1) && heldPart != null)
        {
            ReturnPartToTray(); // Safely put it back in the bowl instead of dropping it in thin air!
        }

        if (heldPart != null)
        {
            UpdateHeldPartTransform();
        }
    }

    private void TryPickUpPart()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            GameObject clickedObj = hit.collider.gameObject;

            // BUG FIX #3: Prevent picking up parts that are already attached to the main item!
            if (clickedObj.transform.IsChildOf(this.transform))
            {
                return; 
            }

            if (disassemblyController != null && disassemblyController.accessCoverMesh == clickedObj)
            {
                PickUp(clickedObj);
            }
            else if (clickedObj.CompareTag(disassemblyController.boltTag))
            {
                PickUp(clickedObj);
            }
        }
    }

    private void TryInstallPart()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        
        // BUG FIX #1: Use RaycastAll! 
        // This shoots a laser completely THROUGH the item. If you click from the side, 
        // it won't get blocked by the solid outer casing anymore!
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        
        foreach (RaycastHit hit in hits)
        {
            GameObject clickedObj = hit.collider.gameObject;

            // Did the player click a valid Ghost Socket?
            if (ghostToOriginalMap.ContainsKey(clickedObj))
            {
                GameObject requiredPart = ghostToOriginalMap[clickedObj];

                // Does the part in the Tweezers perfectly match the socket they clicked?
                if (heldPart == requiredPart)
                {
                    InstallPart(clickedObj);
                    return; // Success!
                }
                else
                {
                    Debug.LogWarning("Wrong part! That piece doesn't fit in this specific socket.");
                }
            }
        }
        
        // BUG FIX #2: If we missed the socket or clicked the wrong one, safely return the part to the tray
        ReturnPartToTray();
    }

    private void ReturnPartToTray()
    {
        if (heldPart == null) return;
        
        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null)
        {
            if (disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag))
            {
                heldPart.transform.position = holders.GetRandomScrewPosition();
                heldPart.transform.rotation = holders.GetRandomScrewRotation();
            }
            else
            {
                heldPart.transform.position = holders.GetBackPanelPosition();
                heldPart.transform.rotation = holders.GetBackPanelRotation();
            }
        }
        
        DropPart();
    }

    private void InstallPart(GameObject ghostSocket)
    {
        // 1. Snap the physical part exactly to the ghost's location
        heldPart.transform.SetParent(ghostSocket.transform.parent);
        heldPart.transform.localPosition = ghostSocket.transform.localPosition;
        heldPart.transform.localRotation = ghostSocket.transform.localRotation;

        Debug.Log($"[Reassembly] Installed {heldPart.name}!");

        // 2. Hide the filled ghost socket
        ghostSocket.SetActive(false);

        // 3. Strict Ordering & Completion Triggers
        if (disassemblyController != null && heldPart == disassemblyController.accessCoverMesh)
        {
            isBackPanelInstalled = true;
            Debug.Log("[Reassembly] Back Panel secured! Bolt ghost sockets are now visible.");
            
            // Now that the panel is on, reveal the bolt sockets!
            foreach (GameObject boltGhost in boltGhosts)
            {
                if (boltGhost != null) boltGhost.SetActive(true);
            }
        }
        else if (disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag))
        {
            boltsInstalledCount++;
            Debug.Log($"[Reassembly] Bolts Secured: {boltsInstalledCount}/{boltGhosts.Count}");

            if (boltsInstalledCount >= boltGhosts.Count)
            {
                // The item is fully rebuilt!
                stateManager.ChangeState(ItemState.Completed);
                Debug.Log("[Reassembly] Item is fully reassembled! Put it on the table to deliver.");
            }
        }

        // 4. Free the player's hands
        if (heldPartCollider != null) heldPartCollider.enabled = true;
        heldPart = null;
        heldPartCollider = null;
    }

    private void PickUp(GameObject part)
    {
        heldPart = part;
        heldPartCollider = heldPart.GetComponent<Collider>();
        if (heldPartCollider != null) heldPartCollider.enabled = false;
        heldPart.transform.SetParent(null);
        Debug.Log($"[Tweezers] Picked up {heldPart.name}");
    }

    private void DropPart()
    {
        if (heldPartCollider != null) heldPartCollider.enabled = true;
        Debug.Log($"[Tweezers] Dropped {heldPart.name}");
        heldPart = null;
        heldPartCollider = null;
    }

    private void UpdateHeldPartTransform()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        
        // We use QueryTriggerInteraction.Ignore here so the held part glides across the solid table/radio, 
        // rather than accidentally floating on top of the invisible trigger bounding boxes!
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Vector3 targetPosition = hit.point + (hit.normal * hoverHeight);
            heldPart.transform.position = Vector3.Lerp(heldPart.transform.position, targetPosition, Time.deltaTime * followSpeed);
            
            Quaternion targetRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            heldPart.transform.rotation = Quaternion.Slerp(heldPart.transform.rotation, targetRotation, Time.deltaTime * rotationSpeed);
        }
    }
}