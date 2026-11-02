using UnityEngine;
using TMPro;

/// <summary>
/// First-person interaction controller for tidy tool organization.
/// Handles raycasting, hover outlines, ghost hologram previews, single pickup, bulk scoop, and one-by-one volume placement.
/// </summary>
public class ToolRaycastController : MonoBehaviour
{
    [Header("Raycast Range & Controls")]
    public float interactionDistance = 3.2f;
    public KeyCode interactKey = KeyCode.E;
    public KeyCode dropKey = KeyCode.Q;
    public bool allowLeftClickToPlace = true;

    [Header("Bulk Pickup Timing")]
    [Tooltip("How long in seconds player must hold interactKey on a zone to scoop multiple tools.")]
    public float holdDurationForBulkPickup = 0.45f;

    [Header("Ghost Hologram Materials")]
    public Material validGhostMaterial;
    public Material invalidGhostMaterial;

    [Header("UI Prompts (Optional)")]
    public TMP_Text interactionPromptText;

    [Header("Dependencies")]
    public ToolHandStack handStack;
    public WorkshopViewManager viewManager;
    public PlayerCarryController carryController;

    private Camera cam;
    private SortableTool currentHoveredTool;
    private ToolPlacementZone currentHoveredZone;
    private GameObject currentGhostInstance;
    private Renderer[] ghostRenderers;
    private string lastGhostToolName = "";

    private float keyHoldTimer = 0f;
    private bool hasTriggeredBulkPickup = false;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    private void Start()
    {
        if (handStack == null) handStack = ToolHandStack.Instance != null ? ToolHandStack.Instance : FindFirstObjectByType<ToolHandStack>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (carryController == null) carryController = FindFirstObjectByType<PlayerCarryController>();

        ResolveGhostMaterials();
    }

    private void ResolveGhostMaterials()
    {
        if (validGhostMaterial == null || invalidGhostMaterial == null)
        {
            GhostPlacementController ghostCtrl = FindFirstObjectByType<GhostPlacementController>();
            if (ghostCtrl != null)
            {
                if (validGhostMaterial == null) validGhostMaterial = ghostCtrl.validMaterial;
                if (invalidGhostMaterial == null) invalidGhostMaterial = ghostCtrl.invalidMaterial;
            }
        }
    }

    private void Update()
    {
        if (viewManager != null && (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning))
        {
            ClearHoverState();
            HideGhost();
            UpdatePrompt("");
            return;
        }

        // Cannot pick up or place tools while carrying heavy customer/donor appliances
        if (carryController != null && carryController.isCarrying)
        {
            ClearHoverState();
            HideGhost();
            return;
        }

        PerformRaycast();
        HandleInputs();
    }

    private void PerformRaycast()
    {
        if (cam == null) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);

        SortableTool hitTool = null;
        ToolPlacementZone hitZone = null;
        float closestToolDist = float.MaxValue;
        float closestZoneDist = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            SortableTool tool = hit.collider.GetComponentInParent<SortableTool>();
            if (tool != null && !tool.IsCarried && hit.distance < closestToolDist)
            {
                closestToolDist = hit.distance;
                hitTool = tool;
            }

            ToolPlacementZone zone = hit.collider.GetComponentInParent<ToolPlacementZone>();
            if (zone != null && hit.distance < closestZoneDist)
            {
                closestZoneDist = hit.distance;
                hitZone = zone;
            }
        }

        // Update Tool Hover
        if (hitTool != currentHoveredTool)
        {
            if (currentHoveredTool != null) currentHoveredTool.SetOutline(false);
            currentHoveredTool = hitTool;
            if (currentHoveredTool != null) currentHoveredTool.SetOutline(true);
        }

        currentHoveredZone = hitZone;

        UpdateHoverFeedback();
    }

    private void UpdateHoverFeedback()
    {
        int heldCount = handStack != null ? handStack.Count : 0;
        int maxCount = handStack != null ? handStack.maxCapacity : 5;

        // Case 1: Hovering a placement zone while holding tools -> Show Ghost & Placement Prompt
        if (currentHoveredZone != null && heldCount > 0)
        {
            SortableTool nextTool = handStack.PeekNextTool();
            if (nextTool != null)
            {
                bool fits = currentHoveredZone.TryCalculateNextSlot(nextTool, out Vector3 nextPos, out Quaternion nextRot);
                UpdateGhostPreview(nextTool, nextPos, nextRot, fits, currentHoveredZone.transform);

                if (fits)
                {
                    UpdatePrompt($"Press [E] or [Click] to Place {nextTool.toolName} ({heldCount}/{maxCount})");
                }
                else
                {
                    UpdatePrompt($"<color=#FF5555>{currentHoveredZone.zoneName} Full!</color>");
                }
                return;
            }
        }
        else
        {
            HideGhost();
        }

        // Case 2: Hovering an individual tool (loose or in zone)
        if (currentHoveredTool != null)
        {
            if (handStack != null && handStack.IsFull)
            {
                UpdatePrompt($"Hands Full ({heldCount}/{maxCount})");
            }
            else
            {
                UpdatePrompt($"Press [E] to Pick Up {currentHoveredTool.toolName} ({heldCount}/{maxCount})");
            }
            return;
        }

        // Case 3: Hovering a zone with empty hands -> Bulk scoop prompt
        if (currentHoveredZone != null && heldCount == 0 && currentHoveredZone.PlacedCount > 0)
        {
            UpdatePrompt($"Hold [E] to Scoop Tools from {currentHoveredZone.zoneName} ({currentHoveredZone.PlacedCount} tools)");
            return;
        }

        // Case 4: Holding tools with hands free in open space
        if (heldCount > 0)
        {
            SortableTool nextTool = handStack.PeekNextTool();
            string toolName = nextTool != null ? nextTool.toolName : "Tools";
            UpdatePrompt($"Holding {toolName} ({heldCount}/{maxCount}) — Press [Q] to Drop");
            return;
        }

        UpdatePrompt("");
    }

    private void HandleInputs()
    {
        // Drop all carried tools with [Q]
        if (Input.GetKeyDown(dropKey) && handStack != null && !handStack.IsEmpty)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 dropOrigin = cam.transform.position + (cam.transform.forward * 0.8f);
            handStack.DropAllTools(dropOrigin, cam.transform.forward);
            HideGhost();
            return;
        }

        // Bulk pickup hold timer
        if (Input.GetKey(interactKey))
        {
            keyHoldTimer += Time.deltaTime;
            if (keyHoldTimer >= holdDurationForBulkPickup && !hasTriggeredBulkPickup)
            {
                if (currentHoveredZone != null && handStack != null && !handStack.IsFull && currentHoveredZone.PlacedCount > 0)
                {
                    hasTriggeredBulkPickup = true;
                    ExecuteBulkPickup(currentHoveredZone);
                }
            }
        }

        if (Input.GetKeyUp(interactKey))
        {
            if (!hasTriggeredBulkPickup)
            {
                ExecuteTapInteract();
            }
            keyHoldTimer = 0f;
            hasTriggeredBulkPickup = false;
        }

        // Mouse click placement shortcut
        if (allowLeftClickToPlace && Input.GetMouseButtonDown(0))
        {
            if (currentHoveredZone != null && handStack != null && !handStack.IsEmpty)
            {
                ExecutePlaceOneTool(currentHoveredZone);
            }
        }
    }

    private void ExecuteTapInteract()
    {
        // 1) If looking at a zone while holding tools -> Place one tool
        if (currentHoveredZone != null && handStack != null && !handStack.IsEmpty)
        {
            ExecutePlaceOneTool(currentHoveredZone);
            return;
        }

        // 2) If looking at a tool -> Pick it up
        if (currentHoveredTool != null && handStack != null && !handStack.IsFull)
        {
            SortableTool toolToPick = currentHoveredTool;
            currentHoveredTool.SetOutline(false);
            currentHoveredTool = null;
            handStack.TryAddTool(toolToPick);
            return;
        }
    }

    private void ExecutePlaceOneTool(ToolPlacementZone zone)
    {
        if (zone == null || handStack == null || handStack.IsEmpty) return;

        SortableTool tool = handStack.PeekNextTool();
        if (tool == null) return;

        if (zone.PlaceTool(tool))
        {
            handStack.PopNextTool();
            HideGhost();
        }
    }

    private void ExecuteBulkPickup(ToolPlacementZone zone)
    {
        if (zone == null || handStack == null) return;

        int toTake = Mathf.Min(handStack.RemainingCapacity, zone.PlacedCount);
        for (int i = 0; i < toTake; i++)
        {
            if (zone.PlacedTools.Count > 0)
            {
                SortableTool tool = zone.PlacedTools[zone.PlacedTools.Count - 1];
                if (tool != null)
                {
                    handStack.TryAddTool(tool);
                }
            }
        }
    }

    private void UpdateGhostPreview(SortableTool sourceTool, Vector3 targetPos, Quaternion targetRot, bool isValid, Transform zoneTransform = null)
    {
        if (sourceTool == null)
        {
            HideGhost();
            return;
        }

        if (currentGhostInstance == null || lastGhostToolName != sourceTool.name)
        {
            CreateGhostInstance(sourceTool, zoneTransform);
        }

        if (currentGhostInstance != null)
        {
            if (zoneTransform != null && currentGhostInstance.transform.parent != zoneTransform)
            {
                currentGhostInstance.transform.SetParent(zoneTransform, true);
            }

            if (!currentGhostInstance.activeSelf) currentGhostInstance.SetActive(true);
            currentGhostInstance.transform.position = targetPos;
            currentGhostInstance.transform.rotation = targetRot;

            // Ensure the ghost precisely retains the original tool's true unscaled size
            // Use OriginalLocalScale to guarantee it is NEVER affected by the mini dock scaling!
            Vector3 sourceOriginalLossy = sourceTool.OriginalLocalScale;
            if (currentGhostInstance.transform.parent != null)
            {
                Vector3 parentLossy = currentGhostInstance.transform.parent.lossyScale;
                currentGhostInstance.transform.localScale = new Vector3(
                    Mathf.Abs(parentLossy.x) > 1e-5f ? sourceOriginalLossy.x / parentLossy.x : sourceOriginalLossy.x,
                    Mathf.Abs(parentLossy.y) > 1e-5f ? sourceOriginalLossy.y / parentLossy.y : sourceOriginalLossy.y,
                    Mathf.Abs(parentLossy.z) > 1e-5f ? sourceOriginalLossy.z / parentLossy.z : sourceOriginalLossy.z
                );
            }
            else
            {
                currentGhostInstance.transform.localScale = sourceOriginalLossy;
            }

            Material mat = isValid ? validGhostMaterial : invalidGhostMaterial;
            if (mat != null && ghostRenderers != null)
            {
                for (int i = 0; i < ghostRenderers.Length; i++)
                {
                    Renderer rend = ghostRenderers[i];
                    if (rend != null)
                    {
                        Material[] mats = new Material[rend.sharedMaterials.Length];
                        for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                        rend.materials = mats;
                    }
                }
            }
        }
    }

    private void CreateGhostInstance(SortableTool sourceTool, Transform parentTransform = null)
    {
        if (currentGhostInstance != null) Destroy(currentGhostInstance);

        currentGhostInstance = Instantiate(sourceTool.gameObject, parentTransform);
        currentGhostInstance.name = "[Tool_Ghost_Preview]";
        lastGhostToolName = sourceTool.name;

        // Copy source tool's true original scale (immune to mini-tool scaling)
        Vector3 sourceOriginalLossy = sourceTool.OriginalLocalScale;
        if (parentTransform != null)
        {
            Vector3 parentLossy = parentTransform.lossyScale;
            currentGhostInstance.transform.localScale = new Vector3(
                Mathf.Abs(parentLossy.x) > 1e-5f ? sourceOriginalLossy.x / parentLossy.x : sourceOriginalLossy.x,
                Mathf.Abs(parentLossy.y) > 1e-5f ? sourceOriginalLossy.y / parentLossy.y : sourceOriginalLossy.y,
                Mathf.Abs(parentLossy.z) > 1e-5f ? sourceOriginalLossy.z / parentLossy.z : sourceOriginalLossy.z
            );
        }
        else
        {
            currentGhostInstance.transform.localScale = sourceOriginalLossy;
        }

        foreach (Collider c in currentGhostInstance.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Rigidbody r in currentGhostInstance.GetComponentsInChildren<Rigidbody>(true)) Destroy(r);
        foreach (MonoBehaviour m in currentGhostInstance.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(m);

        ghostRenderers = currentGhostInstance.GetComponentsInChildren<Renderer>(true);
    }

    private void HideGhost()
    {
        if (currentGhostInstance != null && currentGhostInstance.activeSelf)
        {
            currentGhostInstance.SetActive(false);
        }
    }

    private void ClearHoverState()
    {
        if (currentHoveredTool != null)
        {
            currentHoveredTool.SetOutline(false);
            currentHoveredTool = null;
        }
        currentHoveredZone = null;
    }

    private void UpdatePrompt(string text)
    {
        if (interactionPromptText != null)
        {
            bool hasText = !string.IsNullOrEmpty(text);
            interactionPromptText.gameObject.SetActive(hasText);
            interactionPromptText.text = text;
        }
    }

    private void OnDestroy()
    {
        if (currentGhostInstance != null) Destroy(currentGhostInstance);
    }
}

