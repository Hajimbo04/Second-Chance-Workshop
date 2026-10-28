using UnityEngine; 
using UnityEngine.EventSystems; 
using System.Collections.Generic;
using System;

public class ReassemblyController : MonoBehaviour 
{ 
    [Header("References")] 
    public ItemStateManager stateManager; 
    public DisassemblyController disassemblyController;
    private ItemPickupController pickupController;

    [Header("Ghost Visuals")]
    [Tooltip("The translucent green material applied to the auto-generated ghost sockets.")]
    public Material ghostMaterial;

    [Header("Ghost Tracking (Auto-Populated)")]
    public GameObject backPanelGhost;
    public List<GameObject> boltGhosts = new List<GameObject>();

    [HideInInspector] public bool isBackPanelInstalled = false;
    private bool hasGeneratedGhosts = false;
    private Dictionary<GameObject, GameObject> ghostToOriginalMap = new Dictionary<GameObject, GameObject>();

    [Header("3D Tweezers")]
    public float followSpeed = 20f;
    public float rotationSpeed = 15f;
    public float hoverHeight = 0.05f;

    [Header("Proximity Snapping")]
    [Tooltip("How close the held part needs to be to the ghost socket to snap into place.")]
    public float magneticSnapRadius = 0.25f;

    [Tooltip("Tighter snap radius used only for bolts/screws.")]
    public float boltSnapRadius = 0.1f;

    [Tooltip("Draw the snap radius around active ghost sockets in the Scene view (and Game view with Gizmos on).")]
    public bool showSnapGizmos = true;

    private GameObject heldPart = null;
    private Collider heldPartCollider = null;
    private Collider[] heldPartColliders = null;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();
        if (pickupController == null) pickupController = GetComponent<ItemPickupController>();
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
        
        Collider[] oldColliders = ghost.GetComponentsInChildren<Collider>();
        foreach (Collider oldCol in oldColliders) Destroy(oldCol);
        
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

        // F26: Only the item currently picked up for inspection should handle tweezer inputs
        if (pickupController != null && !pickupController.isPickedUp)
        {
            if (heldPart != null) ReturnPartToTray();
            return;
        }
        
        if (stateManager.currentState == ItemState.InternalRepair || stateManager.currentState == ItemState.Reassembly)
        {
            HandleTweezerInput();
        }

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
            PhysicalReplacementPart repPart = clickedObj.GetComponent<PhysicalReplacementPart>();
            if (repPart != null)
            {
                PickUp(clickedObj);
                return;
            }
            if (clickedObj.transform.IsChildOf(this.transform)) return; 
            
            if (disassemblyController != null && disassemblyController.accessCoverMesh == clickedObj)
            {
                PickUp(clickedObj);
            }
            else if (disassemblyController != null && clickedObj.CompareTag(disassemblyController.boltTag) && disassemblyController.IsOwnBolt(clickedObj))
            {
                PickUp(clickedObj);
            }
        }
    }

    private void TryInstallPart()
    {
        GameObject targetGhost = null;
        bool isBolt = disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag);

        PhysicalReplacementPart repPart = heldPart.GetComponent<PhysicalReplacementPart>();
        if (repPart != null)
        {
            PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);
            PartInstallationController targetInstaller = null;
            string targetPartID = repPart.partID;
            float closestDist = float.MaxValue;
            
            foreach (var installer in installers)
            {
                // Check primary part
                if (installer.ghostSocketRef != null && installer.ghostSocketRef.activeInHierarchy)
                {
                    if (string.Equals(installer.requiredPartID.Trim(), repPart.partID.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        float dist = Vector3.Distance(heldPart.transform.position, installer.ghostSocketRef.transform.position);
                        if (dist <= magneticSnapRadius && dist < closestDist)
                        {
                            closestDist = dist;
                            targetInstaller = installer;
                        }
                    }
                }

                // Check extraParts
                if (installer.extraParts != null)
                {
                    foreach (var extra in installer.extraParts)
                    {
                        if (extra != null && extra.ghostSocketRef != null && extra.ghostSocketRef.activeInHierarchy)
                        {
                            if (!string.IsNullOrEmpty(extra.requiredPartID) &&
                                string.Equals(extra.requiredPartID.Trim(), repPart.partID.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                float dist = Vector3.Distance(heldPart.transform.position, extra.ghostSocketRef.transform.position);
                                if (dist <= magneticSnapRadius && dist < closestDist)
                                {
                                    closestDist = dist;
                                    targetInstaller = installer;
                                }
                            }
                        }
                    }
                }
            }

            if (targetInstaller != null)
            {
                PartsBinUIController bin = FindFirstObjectByType<PartsBinUIController>();
                if (bin != null) bin.ConsumePart(repPart.partID);
                
                targetInstaller.CompleteInstallation(targetPartID);
                
                GameObject consumed = heldPart;
                heldPart = null;
                heldPartCollider = null;
                heldPartColliders = null;
                
                DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
                if (drawer != null) drawer.ReleaseAndResync(consumed);
                else Destroy(consumed);
                
                return;
            }
            else
            {
                Debug.LogWarning("No matching active Ghost Socket in range for: " + repPart.partID);
            }
            
            ReturnPartToTray();
            return;
        }

        if (isBolt)
        {
            float closestDist = float.MaxValue;
            foreach (GameObject boltGhost in boltGhosts)
            {
                if (boltGhost.activeInHierarchy)
                {
                    float dist = Vector3.Distance(heldPart.transform.position, boltGhost.transform.position);
                    if (dist <= boltSnapRadius && dist < closestDist)
                    {
                        closestDist = dist;
                        targetGhost = boltGhost;
                    }
                }
            }
        }
        else
        {
            foreach (var kvp in ghostToOriginalMap)
            {
                if (kvp.Value == heldPart)
                {
                    targetGhost = kvp.Key;
                    break;
                }
            }

            if (targetGhost != null && targetGhost.activeInHierarchy)
            {
                float distance = Vector3.Distance(heldPart.transform.position, targetGhost.transform.position);
                if (distance > magneticSnapRadius)
                {
                    Debug.Log($"Too far away to install! Distance was {distance:F2} (Needs to be < {magneticSnapRadius})");
                    targetGhost = null;
                }
            }
        }

        if (targetGhost != null && targetGhost.activeInHierarchy)
        {
            InstallPart(targetGhost);
            return;
        }
        else
        {
            if (isBolt)
                Debug.LogWarning("Move the bolt closer to an empty bolt socket to snap it in!");
            else
                Debug.LogWarning("That part cannot be installed right now. (Check ordering or distance!)");
        }
        
        ReturnPartToTray();
    }

    private void ReturnPartToTray()
    {
        if (heldPart == null) return;
        
        PhysicalReplacementPart repPart = heldPart.GetComponent<PhysicalReplacementPart>();
        if (repPart != null)
        {
            DiegeticInventoryDrawer drawer = FindFirstObjectByType<DiegeticInventoryDrawer>();
            GameObject returning = heldPart;
            DropPart();
            if (drawer != null) drawer.ReleaseAndResync(returning);
            else Destroy(returning);
            return;
        }

        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null)
        {
            if (disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag))
            {
                heldPart.transform.position = holders.GetRandomScrewPosition(disassemblyController.boltTag, heldPart);
                heldPart.transform.rotation = holders.GetRandomScrewRotation() * Quaternion.Euler(disassemblyController.boltRotationOffset);
            }
            else
            {
                bool isCustomer = pickupController == null || pickupController.isCustomerItem;
                heldPart.transform.position = holders.GetBackPanelPosition(isCustomer);
                heldPart.transform.rotation = holders.GetBackPanelRotation(isCustomer) * Quaternion.Euler(disassemblyController != null ? disassemblyController.coverRotationOffset : Vector3.zero);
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
            heldPart.transform.Translate(disassemblyController.GetUnscrewDirection() * disassemblyController.movePerClick * disassemblyController.clicksToRemove, Space.Self);
            disassemblyController.PrepareBoltForReassembly(heldPart);
        }
        
        RestoreHeldColliders();
        heldPart = null;
        heldPartCollider = null;
    }

    private void PickUp(GameObject part)
    {
        heldPart = part;
        heldPartCollider = heldPart.GetComponent<Collider>();
        heldPartColliders = heldPart.GetComponentsInChildren<Collider>();
        foreach (Collider c in heldPartColliders) { if (c != null) c.enabled = false; }

        heldPart.transform.SetParent(null);
        Debug.Log($"[Tweezers] Picked up {heldPart.name}");
    }

    private void RestoreHeldColliders()
    {
        if (heldPartColliders == null) return;
        foreach (Collider c in heldPartColliders) { if (c != null) c.enabled = true; }
        heldPartColliders = null;
    }

    private void DropPart()
    {
        RestoreHeldColliders();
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
            Vector3 offset = Vector3.zero;
            if (disassemblyController != null)
            {
                if (heldPart.CompareTag(disassemblyController.boltTag)) offset = disassemblyController.boltRotationOffset;
                else if (heldPart == disassemblyController.accessCoverMesh) offset = disassemblyController.coverRotationOffset;
            }
            PhysicalReplacementPart rp = heldPart.GetComponent<PhysicalReplacementPart>();
            if (rp != null) offset = rp.heldRotationOffset;
            Quaternion targetRotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(offset);
            heldPart.transform.rotation = Quaternion.Slerp(heldPart.transform.rotation, targetRotation, Time.deltaTime * rotationSpeed);
        }
    }

    private void OnDrawGizmos()
    {
        if (!showSnapGizmos) return;
        Gizmos.color = new Color(0f, 1f, 0.3f, 0.9f);

        if (boltGhosts != null)
        {
            foreach (GameObject g in boltGhosts)
            {
                if (g != null && g.activeInHierarchy) Gizmos.DrawWireSphere(g.transform.position, boltSnapRadius);
            }
        }

        if (backPanelGhost != null && backPanelGhost.activeInHierarchy)
            Gizmos.DrawWireSphere(backPanelGhost.transform.position, magneticSnapRadius);

        foreach (var installer in GetComponentsInChildren<PartInstallationController>(true))
        {
            if (installer.ghostSocketRef != null && installer.ghostSocketRef.activeInHierarchy)
                Gizmos.DrawWireSphere(installer.ghostSocketRef.transform.position, magneticSnapRadius);

            if (installer.extraParts != null)
            {
                foreach (var extra in installer.extraParts)
                {
                    if (extra != null && extra.ghostSocketRef != null && extra.ghostSocketRef.activeInHierarchy)
                        Gizmos.DrawWireSphere(extra.ghostSocketRef.transform.position, magneticSnapRadius);
                }
            }
        }
    }
}
