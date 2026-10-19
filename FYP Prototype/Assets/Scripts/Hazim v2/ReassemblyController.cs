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

    // --- PHASE 18.3: STRICT SOCKET VERIFICATION ---
    private Dictionary<GameObject, GameObject> ghostToOriginalMap = new Dictionary<GameObject, GameObject>();

    [Header("Phase 18.2: 3D Tweezers")]
    public float followSpeed = 20f;
    public float rotationSpeed = 15f;
    public float hoverHeight = 0.05f;
    
    [Header("Phase 19.2: Proximity Snapping")]
    [Tooltip("How close the held part needs to be to the ghost socket to snap into place.")]
    public float magneticSnapRadius = 0.15f;

    private GameObject heldPart = null;
    private Collider heldPartCollider = null;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();

        Invoke("GenerateGhosts", 0.1f);
    }

    private void GenerateGhosts()
    {
        if (hasGeneratedGhosts) return;
        hasGeneratedGhosts = true;

        if (disassemblyController == null) return;

        if (disassemblyController.accessCoverMesh != null)
        {
            backPanelGhost = CreateGhost(disassemblyController.accessCoverMesh, "Ghost_BackPanel");
        }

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

        // Strip ALL microscopic colliders that came with the original 3D model
        Collider[] oldColliders = ghost.GetComponentsInChildren<Collider>();
        foreach (Collider oldCol in oldColliders) Destroy(oldCol);

        // Add one massive, generous SphereCollider so the player doesn't have to pixel-hunt!
        SphereCollider fatTrigger = ghost.AddComponent<SphereCollider>();
        fatTrigger.radius = 0.08f; 
        fatTrigger.isTrigger = true;
        
        ghost.gameObject.tag = "GhostSocket"; 
        
        ghostToOriginalMap[ghost] = original;

        MonoBehaviour[] scripts = ghost.GetComponentsInChildren<MonoBehaviour>();
        foreach(MonoBehaviour script in scripts) Destroy(script);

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
            if (backPanelGhost != null && !isBackPanelInstalled && !backPanelGhost.activeSelf)
            {
                backPanelGhost.SetActive(true);
            }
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
            ReturnPartToTray(); 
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

            if (clickedObj.transform.IsChildOf(this.transform)) return; 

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

    // --- PHASE 19.2: 3D PROXIMITY SNAPPING ---
    private void TryInstallPart()
    {
        GameObject targetGhost = null;

        // 1. Figure out which specific socket this held part belongs to
        foreach (var kvp in ghostToOriginalMap)
        {
            if (kvp.Value == heldPart)
            {
                targetGhost = kvp.Key;
                break;
            }
        }

        // 2. Is that socket currently visible and active?
        if (targetGhost != null && targetGhost.activeInHierarchy)
        {
            // 3. Measure the physical 3D distance between your tweezers and the socket!
            float distance = Vector3.Distance(heldPart.transform.position, targetGhost.transform.position);
            
            if (distance <= magneticSnapRadius)
            {
                InstallPart(targetGhost);
                return; // Success!
            }
            else
            {
                Debug.Log($"Too far away to install! Distance was {distance:F2} (Needs to be < {magneticSnapRadius})");
            }
        }
        else
        {
            Debug.LogWarning("That part cannot be installed right now. (Check ordering!)");
        }
        
        // If we missed or it's the wrong time, safely return it to the tray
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
        heldPart.transform.SetParent(ghostSocket.transform.parent);
        heldPart.transform.localPosition = ghostSocket.transform.localPosition;
        heldPart.transform.localRotation = ghostSocket.transform.localRotation;

        Debug.Log($"[Reassembly] Placed {heldPart.name} in position!");

        ghostSocket.SetActive(false);

        if (disassemblyController != null && heldPart == disassemblyController.accessCoverMesh)
        {
            isBackPanelInstalled = true;
            Debug.Log("[Reassembly] Back Panel secured! Bolt ghost sockets are now visible.");
            
            foreach (GameObject boltGhost in boltGhosts)
            {
                if (boltGhost != null) boltGhost.SetActive(true);
            }
        }
        else if (disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag))
        {
            // --- PHASE 19.3: MANUAL TIGHTENING HANDOFF ---
            // 1. Physically pull the bolt out slightly so it sticks up!
            heldPart.transform.Translate(Vector3.up * disassemblyController.movePerClick * disassemblyController.clicksToRemove, Space.Self);
            
            // 2. Tell DisassemblyController this bolt is ready to be clicked
            disassemblyController.PrepareBoltForReassembly(heldPart);
            
            // NOTE: We no longer trigger ItemState.Completed here! DisassemblyController handles it when fully tightened.
        }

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
        heldPart = null;
        heldPartCollider = null;
    }

    private void UpdateHeldPartTransform()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Vector3 targetPosition = hit.point + (hit.normal * hoverHeight);
            heldPart.transform.position = Vector3.Lerp(heldPart.transform.position, targetPosition, Time.deltaTime * followSpeed);
            
            Quaternion targetRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            heldPart.transform.rotation = Quaternion.Slerp(heldPart.transform.rotation, targetRotation, Time.deltaTime * rotationSpeed);
        }
    }
}