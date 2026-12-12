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
    private Dictionary<GameObject, GameObject> boltGhostOccupants = new Dictionary<GameObject, GameObject>();

    /// <summary>True when tweezers are currently holding any part (bolt, back panel, or replacement component).</summary>
    public bool IsHoldingPart => heldPart != null;
    /// <summary>Frame index on which a part was picked up, installed, or dropped by tweezers.</summary>
    public int LastActionFrame { get; private set; } = -1;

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

    public event Action OnBackPanelInstalled;
    public event Action<GameObject> OnPartSnapped;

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
                boltGhostOccupants[boltGhost] = child.gameObject;
            }
        }
        Debug.Log($"[Reassembly] Auto-generated 1 Back Panel Ghost and {boltGhosts.Count} Bolt Ghosts.");
        ApplyGhostMaterialToInternalSockets();
    }

    private void ApplyGhostMaterialToInternalSockets()
    {
        PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);
        foreach (var installer in installers)
        {
            if (installer == null) continue;
            PrepareInternalGhostSocket(installer.ghostSocketRef);
            if (installer.extraParts != null)
            {
                foreach (var extra in installer.extraParts)
                {
                    if (extra != null) PrepareInternalGhostSocket(extra.ghostSocketRef);
                }
            }
        }
    }

    private void PrepareInternalGhostSocket(GameObject socket)
    {
        if (socket == null) return;

        // Ensure ghost socket has a trigger collider so hover tooltips can detect it without pushing held parts away
        Collider[] cols = socket.GetComponentsInChildren<Collider>(true);
        if (cols == null || cols.Length == 0)
        {
            BoxCollider bc = socket.AddComponent<BoxCollider>();
            bc.isTrigger = true;
        }
        else
        {
            foreach (Collider col in cols)
            {
                if (col != null) col.isTrigger = true;
            }
        }

        if (ghostMaterial == null) return;

        foreach (Renderer r in socket.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Material[] newMats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < newMats.Length; i++) newMats[i] = ghostMaterial;
            r.materials = newMats;
        }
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

        ToolManager tm = FindFirstObjectByType<ToolManager>();
        bool holdingPhysicalTool = WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HasHeldTool;
        if ((tm != null && tm.isToolModeActive) || holdingPhysicalTool)
        {
            if (heldPart != null) ReturnPartToTray();
            return;
        }

        // F36: Allow tweezer interactions (picking up replacement parts, cover, or loose screws) at any time
        HandleTweezerInput();
        UpdateActiveGhosts();
    }

    public void OnBackPanelRemoved()
    {
        isBackPanelInstalled = false;
        HideAllBoltGhosts();
    }

    public void HideAllBoltGhosts()
    {
        if (boltGhosts == null) return;
        foreach (GameObject boltGhost in boltGhosts)
        {
            if (boltGhost != null && boltGhost.activeSelf)
                boltGhost.SetActive(false);
        }
    }

    public void ReleaseBoltSlot(GameObject bolt)
    {
        if (bolt == null) return;
        List<GameObject> keysToClear = new List<GameObject>();
        foreach (var kvp in boltGhostOccupants)
        {
            if (kvp.Value == bolt)
            {
                keysToClear.Add(kvp.Key);
            }
        }
        foreach (var key in keysToClear)
        {
            boltGhostOccupants[key] = null;
        }
    }

    private bool IsBoltGhostOccupied(GameObject boltGhost)
    {
        if (boltGhost == null) return false;
        if (boltGhostOccupants.TryGetValue(boltGhost, out GameObject occupant) && occupant != null)
        {
            if (occupant != heldPart && occupant.activeInHierarchy && occupant.transform.IsChildOf(this.transform))
            {
                return true;
            }
            boltGhostOccupants[boltGhost] = null;
        }
        return false;
    }

    private void UpdateActiveGhosts()
    {
        if (disassemblyController == null) return;

        bool coverAttached = stateManager.IsCoverAttached();
        bool holdingCover = heldPart != null && IsCoverMatching(heldPart);
        bool holdingBolt = heldPart != null && heldPart.CompareTag(disassemblyController.boltTag);
        PhysicalReplacementPart heldRepPart = heldPart != null ? heldPart.GetComponent<PhysicalReplacementPart>() : null;

        // 1. Back Panel Ghost (Bug a42): Only visible when the player is holding the back panel with tweezers!
        // This keeps the view of the interior completely unobstructed while inspecting or replacing internal parts.
        if (backPanelGhost != null)
        {
            bool shouldShowBackGhost = !coverAttached && holdingCover;
            if (backPanelGhost.activeSelf != shouldShowBackGhost)
            {
                backPanelGhost.SetActive(shouldShowBackGhost);
            }
            if (coverAttached)
            {
                isBackPanelInstalled = true;
            }
        }
        else
        {
            isBackPanelInstalled = true;
        }

        // 2. Bolt Ghosts (Bug a42 & a45): Only visible when holding a bolt, and only for unoccupied bolt sockets!
        foreach (GameObject boltGhost in boltGhosts)
        {
            if (boltGhost == null) continue;
            bool shouldShowBoltGhost = coverAttached && holdingBolt && !IsBoltGhostOccupied(boltGhost);
            if (boltGhost.activeSelf != shouldShowBoltGhost)
            {
                boltGhost.SetActive(shouldShowBoltGhost);
            }
        }

        // 3. Internal Replacement Part Ghosts: Visible on Job Items whenever cover is off and broken part is removed (hidden on Donor Items)
        UpdateInternalReplacementGhosts(!coverAttached, heldRepPart);
    }

    private void UpdateInternalReplacementGhosts(bool coverOff, PhysicalReplacementPart heldRepPart)
    {
        bool isCustomer = pickupController == null || pickupController.isCustomerItem;
        PartExtractionController extractor = GetComponent<PartExtractionController>();
        PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);

        foreach (var installer in installers)
        {
            if (installer == null) continue;

            // Primary part socket
            if (installer.ghostSocketRef != null)
            {
                bool isAlreadyInstalled = installer.cleanPartObject != null && installer.cleanPartObject.activeSelf;
                bool isBrokenStillPresent = IsBrokenPartStillPresent(extractor, installer.ghostSocketRef);

                bool shouldShow = isCustomer && coverOff && !isAlreadyInstalled && !isBrokenStillPresent;
                if (installer.ghostSocketRef.activeSelf != shouldShow)
                {
                    installer.ghostSocketRef.SetActive(shouldShow);
                }
            }

            // Extra parts sockets
            if (installer.extraParts != null)
            {
                foreach (var extra in installer.extraParts)
                {
                    if (extra == null || extra.ghostSocketRef == null) continue;
                    bool isAlreadyInstalled = extra.cleanPartObject != null && extra.cleanPartObject.activeSelf;
                    bool isBrokenStillPresent = IsBrokenPartStillPresent(extractor, extra.ghostSocketRef);

                    bool shouldShow = isCustomer && coverOff && !isAlreadyInstalled && !isBrokenStillPresent;
                    if (extra.ghostSocketRef.activeSelf != shouldShow)
                    {
                        extra.ghostSocketRef.SetActive(shouldShow);
                    }
                }
            }
        }
    }

    private bool IsBrokenPartStillPresent(PartExtractionController extractor, GameObject ghostSocket)
    {
        if (extractor == null || ghostSocket == null) return false;

        if (extractor.extraParts != null)
        {
            foreach (var entry in extractor.extraParts)
            {
                if (entry != null && entry.ghostSocket == ghostSocket && entry.brokenPartObject != null)
                {
                    return entry.brokenPartObject.activeInHierarchy && entry.brokenPartObject.transform.IsChildOf(this.transform);
                }
            }
        }

        if (extractor.ghostSocket == ghostSocket)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child == null || !child.CompareTag(extractor.brokenPartTag) || !child.gameObject.activeInHierarchy)
                    continue;

                // Ignore broken parts explicitly owned by extraParts entries so extracting the primary part shows its ghost immediately
                bool ownedByExtra = false;
                if (extractor.extraParts != null)
                {
                    foreach (var extra in extractor.extraParts)
                    {
                        if (extra != null && extra.brokenPartObject == child.gameObject)
                        {
                            ownedByExtra = true;
                            break;
                        }
                    }
                }
                if (!ownedByExtra) return true;
            }
        }

        return false;
    }

    private void HandleTweezerInput()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        
        if (Input.GetMouseButtonDown(0))
        {
            if (heldPart == null)
            {
                if (disassemblyController != null && (disassemblyController.isPanelFlying || disassemblyController.lastPanelExtractFrame == Time.frameCount))
                    return;
                TryPickUpPart();
            }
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

    public bool IsCoverMatching(GameObject part)
    {
        if (part == null || disassemblyController == null) return false;
        if (disassemblyController.accessCoverMesh != null)
        {
            if (part == disassemblyController.accessCoverMesh ||
                part.transform.IsChildOf(disassemblyController.accessCoverMesh.transform) ||
                disassemblyController.accessCoverMesh.transform.IsChildOf(part.transform))
            {
                return true;
            }

            string ownCoverName = disassemblyController.accessCoverMesh.name.Replace("(Clone)", "").Trim();
            string partName = part.name.Replace("(Clone)", "").Trim();
            if (string.Equals(partName, ownCoverName, StringComparison.OrdinalIgnoreCase) ||
                partName.IndexOf("BackPanel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                partName.IndexOf("Cover", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        else
        {
            string partName = part.name.Replace("(Clone)", "").Trim();
            if (partName.IndexOf("BackPanel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                partName.IndexOf("Cover", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private bool IsCompatibleCover(GameObject clickedObj, out GameObject coverRoot)
    {
        coverRoot = null;
        if (disassemblyController == null || clickedObj == null) return false;

        // Never pick up something still attached to the item currently being inspected
        if (clickedObj.transform.IsChildOf(this.transform)) return false;

        if (disassemblyController.accessCoverMesh != null)
        {
            if (clickedObj == disassemblyController.accessCoverMesh ||
                clickedObj.transform.IsChildOf(disassemblyController.accessCoverMesh.transform) ||
                disassemblyController.accessCoverMesh.transform.IsChildOf(clickedObj.transform))
            {
                coverRoot = disassemblyController.accessCoverMesh;
                return true;
            }
        }

        Transform curr = clickedObj.transform;
        while (curr != null)
        {
            string currName = curr.name.Replace("(Clone)", "").Trim();
            string ownCoverName = disassemblyController.accessCoverMesh != null
                ? disassemblyController.accessCoverMesh.name.Replace("(Clone)", "").Trim()
                : "BackPanel";

            if (string.Equals(currName, ownCoverName, StringComparison.OrdinalIgnoreCase) ||
                currName.IndexOf("BackPanel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                currName.IndexOf("Cover", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ItemPickupController parentItem = curr.GetComponentInParent<ItemPickupController>();
                if (parentItem == null || parentItem.transform == curr)
                {
                    coverRoot = curr.gameObject;
                    return true;
                }
            }
            curr = curr.parent;
        }

        return false;
    }

    private bool IsCompatibleBolt(GameObject clickedObj, out GameObject boltRoot)
    {
        boltRoot = null;
        if (disassemblyController == null || clickedObj == null) return false;

        // Walk up hierarchy so child colliders (e.g. Radio_Body 1 screw 'Cylinder' mesh) match parent 'Bolt' tag
        Transform curr = clickedObj.transform;
        while (curr != null)
        {
            if (curr.CompareTag(disassemblyController.boltTag))
            {
                if (curr.IsChildOf(this.transform)) return false;
                ItemPickupController parentItem = curr.GetComponentInParent<ItemPickupController>();
                if (parentItem != null && parentItem.transform != curr) return false;

                boltRoot = curr.gameObject;
                return true;
            }
            curr = curr.parent;
        }
        return false;
    }

    private void TryPickUpPart()
    {
        if (Camera.main == null) return;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        // Bug a58: Collide with triggers too (bolt colliders may be triggers); non-part triggers are skipped below
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        // 1. Physical Replacement Part (e.g. from drawer miniature or shelf)
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            GameObject clickedObj = hit.collider.gameObject;
            PhysicalReplacementPart repPart = clickedObj.GetComponentInParent<PhysicalReplacementPart>();
            if (repPart != null)
            {
                PickUp(repPart.gameObject);
                return;
            }
        }

        // 2. Bolt (own bolt or compatible donor bolt) - checked BEFORE cover so screws near/over cover take priority
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            GameObject clickedObj = hit.collider.gameObject;
            if (clickedObj.transform.IsChildOf(this.transform)) continue;

            if (IsCompatibleBolt(clickedObj, out GameObject boltRoot))
            {
                PickUp(boltRoot);
                return;
            }
        }

        // 3. Back Panel Cover (original customer cover or compatible donor cover)
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            GameObject clickedObj = hit.collider.gameObject;
            if (clickedObj.transform.IsChildOf(this.transform)) continue;

            if (IsCompatibleCover(clickedObj, out GameObject coverRoot))
            {
                PickUp(coverRoot);
                return;
            }
        }

        // Bug a58: Forgiving fallback - pick the nearest loose cover/bolt on screen near the cursor
        GameObject nearest = FindNearestLoosePartOnScreen(Input.mousePosition);
        if (nearest != null) PickUp(nearest);
    }

    [Header("Click Forgiveness (Bug a58)")]
    [Tooltip("Pixel radius around the cursor used to grab loose back panels/screws when the click misses the collider.")]
    public float screenPickRadius = 45f;

    private GameObject FindNearestLoosePartOnScreen(Vector3 mousePos)
    {
        Camera cam = Camera.main;
        if (cam == null || disassemblyController == null) return null;

        List<GameObject> candidates = new List<GameObject>();
        try
        {
            foreach (GameObject b in GameObject.FindGameObjectsWithTag(disassemblyController.boltTag))
                if (IsCompatibleBolt(b, out GameObject r)) candidates.Add(r);
        }
        catch (UnityException) { }

        foreach (DisassemblyController dc in FindObjectsByType<DisassemblyController>(FindObjectsSortMode.None))
        {
            GameObject cover = dc != null ? dc.accessCoverMesh : null;
            if (cover == null || !cover.activeInHierarchy || cover.transform.IsChildOf(dc.transform)) continue;
            if (dc.isPanelFlying || Time.frameCount - dc.lastPanelExtractFrame <= 2) continue;
            if (cover.transform.IsChildOf(this.transform)) continue;
            candidates.Add(cover);
        }

        GameObject best = null;
        float bestDist = screenPickRadius;
        foreach (GameObject c in candidates)
        {
            if (c == null || c == heldPart) continue;
            Renderer rend = c.GetComponentInChildren<Renderer>();
            Vector3 world = rend != null ? rend.bounds.center : c.transform.position;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) continue;
            float d = Vector2.Distance(new Vector2(sp.x, sp.y), new Vector2(mousePos.x, mousePos.y));

            if (d < bestDist) { bestDist = d; best = c; }
        }
        return best;
    }

    private void TryInstallPart()
    {
        GameObject targetGhost = null;
        bool isBolt = disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag);

        PhysicalReplacementPart repPart = heldPart.GetComponent<PhysicalReplacementPart>();
        if (repPart != null)
        {
            if (stateManager != null && stateManager.IsCoverAttached())
            {
                Debug.LogWarning("[Reassembly] Remove the back panel first to install internal replacement parts!");
                ReturnPartToTray();
                return;
            }

            PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);
            PartInstallationController targetInstaller = null;
            string targetPartID = repPart.partID;
            float closestDist = float.MaxValue;

            // 1. Direct cursor raycast onto a matching active GhostSocket (handles hollow items like Toaster where the table is behind the slot)
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit[] rayHits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit rh in rayHits)
                {
                    if (rh.collider == null) continue;
                    Transform ht = rh.collider.transform;
                    foreach (var installer in installers)
                    {
                        if (installer == null) continue;
                        if (IsMatchingActiveGhostSocket(installer.ghostSocketRef, installer.requiredPartID, repPart.partID, ht))
                        {
                            targetInstaller = installer;
                            break;
                        }
                        if (installer.extraParts != null)
                        {
                            foreach (var extra in installer.extraParts)
                            {
                                if (extra != null && IsMatchingActiveGhostSocket(extra.ghostSocketRef, extra.requiredPartID, repPart.partID, ht))
                                {
                                    targetInstaller = installer;
                                    break;
                                }
                            }
                        }
                        if (targetInstaller != null) break;
                    }
                    if (targetInstaller != null) break;
                }
            }

            // 2. Proximity magnetic snap fallback
            if (targetInstaller == null)
            {
                foreach (var installer in installers)
                {
                    // Check primary part
                    if (installer.ghostSocketRef != null && installer.ghostSocketRef.activeInHierarchy)
                    {
                        if (string.Equals(installer.requiredPartID.Trim(), repPart.partID.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            float dist = GetSnapDistance(heldPart, installer.ghostSocketRef);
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
                                    float dist = GetSnapDistance(heldPart, extra.ghostSocketRef);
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
            }

            if (targetInstaller != null)
            {
                LastActionFrame = Time.frameCount;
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
                if (boltGhost != null && boltGhost.activeInHierarchy && !IsBoltGhostOccupied(boltGhost))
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
            if (IsCoverMatching(heldPart))
            {
                if (backPanelGhost != null && backPanelGhost.activeInHierarchy)
                {
                    float distance = Vector3.Distance(heldPart.transform.position, backPanelGhost.transform.position);
                    if (distance <= magneticSnapRadius)
                    {
                        targetGhost = backPanelGhost;
                    }
                    else
                    {
                        Debug.Log($"Too far away to install cover! Distance was {distance:F2} (Needs to be < {magneticSnapRadius})");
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
        LastActionFrame = Time.frameCount;
        heldPart.transform.SetParent(ghostSocket.transform.parent);
        heldPart.transform.localPosition = ghostSocket.transform.localPosition;
        heldPart.transform.localRotation = ghostSocket.transform.localRotation;
        Debug.Log($"[Reassembly] Placed {heldPart.name} in position!");
        ghostSocket.SetActive(false);

        if (disassemblyController != null && IsCoverMatching(heldPart))
        {
            if (disassemblyController.accessCoverMesh != heldPart)
            {
                disassemblyController.accessCoverMesh = heldPart;
            }
            isBackPanelInstalled = true;
            disassemblyController.MarkBackPanelReattached();
            OnBackPanelInstalled?.Invoke();
            OnPartSnapped?.Invoke(heldPart);
            Debug.Log("[Reassembly] Back Panel secured! Pick up a screw to see the bolt sockets.");
            if (stateManager != null) stateManager.EvaluateOverallItemState();
        }
        else if (disassemblyController != null && heldPart.CompareTag(disassemblyController.boltTag))
        {
            ReleaseBoltSlot(heldPart);
            boltGhostOccupants[ghostSocket] = heldPart;
            heldPart.transform.Translate(disassemblyController.GetUnscrewDirection() * disassemblyController.movePerClick * disassemblyController.clicksToRemove, Space.Self);
            disassemblyController.PrepareBoltForReassembly(heldPart);
            if (stateManager != null) stateManager.EvaluateOverallItemState();
        }
        
        RestoreHeldColliders();
        heldPart = null;
        heldPartCollider = null;
    }

    private void PickUp(GameObject part)
    {
        LastActionFrame = Time.frameCount;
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
        LastActionFrame = Time.frameCount;
        RestoreHeldColliders();
        heldPart = null;
        heldPartCollider = null;
    }

    private void UpdateHeldPartTransform()
    {
        if (Camera.main == null) return;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);

        // If holding a replacement part and hovering directly over its matching active GhostSocket,
        // magnet-hover onto the socket itself (prevents rays passing through hollow items like Toaster onto the table behind)
        PhysicalReplacementPart rp = heldPart.GetComponent<PhysicalReplacementPart>();
        if (rp != null)
        {
            GameObject hoveredSocket = FindHoveredMatchingGhostSocket(ray, rp.partID);
            if (hoveredSocket != null)
            {
                Vector3 socketCenter = GetVisualCenter(hoveredSocket);
                heldPart.transform.position = Vector3.Lerp(heldPart.transform.position, socketCenter, Time.deltaTime * followSpeed);
                Quaternion socketRot = hoveredSocket.transform.rotation * Quaternion.Euler(rp.heldRotationOffset);
                heldPart.transform.rotation = Quaternion.Slerp(heldPart.transform.rotation, socketRot, Time.deltaTime * rotationSpeed);
                return;
            }
        }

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
            if (rp != null) offset = rp.heldRotationOffset;
            Quaternion targetRotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(offset);
            heldPart.transform.rotation = Quaternion.Slerp(heldPart.transform.rotation, targetRotation, Time.deltaTime * rotationSpeed);
        }
    }

    private bool IsMatchingActiveGhostSocket(GameObject socket, string requiredPartID, string heldPartID, Transform hitTransform)
    {
        if (socket == null || !socket.activeInHierarchy || hitTransform == null) return false;
        if (string.IsNullOrEmpty(requiredPartID) || string.IsNullOrEmpty(heldPartID)) return false;
        if (!string.Equals(requiredPartID.Trim(), heldPartID.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        return hitTransform.gameObject == socket || hitTransform.IsChildOf(socket.transform);
    }

    private GameObject FindHoveredMatchingGhostSocket(Ray ray, string heldPartID)
    {
        if (string.IsNullOrEmpty(heldPartID)) return null;
        RaycastHit[] rayHits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (rayHits == null || rayHits.Length == 0) return null;
        Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));

        PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);
        foreach (RaycastHit rh in rayHits)
        {
            if (rh.collider == null) continue;
            Transform ht = rh.collider.transform;
            foreach (var installer in installers)
            {
                if (installer == null) continue;
                if (IsMatchingActiveGhostSocket(installer.ghostSocketRef, installer.requiredPartID, heldPartID, ht))
                    return installer.ghostSocketRef;

                if (installer.extraParts != null)
                {
                    foreach (var extra in installer.extraParts)
                    {
                        if (extra != null && IsMatchingActiveGhostSocket(extra.ghostSocketRef, extra.requiredPartID, heldPartID, ht))
                            return extra.ghostSocketRef;
                    }
                }
            }
        }
        return null;
    }

    private float GetSnapDistance(GameObject heldObj, GameObject socketObj)
    {
        float pivotDist = Vector3.Distance(heldObj.transform.position, socketObj.transform.position);
        float visualDist = Vector3.Distance(GetVisualCenter(heldObj), GetVisualCenter(socketObj));
        return Mathf.Min(pivotDist, visualDist);
    }

    private Vector3 GetVisualCenter(GameObject obj)
    {
        if (obj == null) return Vector3.zero;
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;
        Bounds combined = default;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || !renderers[i].enabled) continue;
            if (!hasBounds)
            {
                combined = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(renderers[i].bounds);
            }
        }
        return hasBounds ? combined.center : obj.transform.position;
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
