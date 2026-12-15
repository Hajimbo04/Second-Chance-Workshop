using UnityEngine;
using TMPro;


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

    [Header("Pegboard Removal")]
    [Tooltip("If false, players cannot pick up or scoop tools once placed on a Pegboard zone.")]
    public bool allowTakeOutFromPegboard = false;

    [Header("Ghost Hologram Materials")]
    public Material validGhostMaterial;
    public Material invalidGhostMaterial;

    [Header("UI Prompts (Optional)")]
    public TMP_Text interactionPromptText;


    public string CurrentPrompt { get; private set; } = "";

    [Header("Dependencies")]
    public ToolHandStack handStack;
    public WorkshopViewManager viewManager;
    public PlayerCarryController carryController;
    public ElectricBoxInteractor electricBoxInteractor;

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
        if (electricBoxInteractor == null) electricBoxInteractor = FindFirstObjectByType<ElectricBoxInteractor>();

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

    private bool IsHoldingElectricBoxPart()
    {
        if (electricBoxInteractor == null) electricBoxInteractor = FindFirstObjectByType<ElectricBoxInteractor>();
        return electricBoxInteractor != null && electricBoxInteractor.HeldPart != null;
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


        if (carryController != null && carryController.isCarrying)
        {
            ClearHoverState();
            HideGhost();
            UpdatePrompt("");
            return;
        }

        PerformRaycast();
        if (IsHoldingElectricBoxPart())
        {
            keyHoldTimer = 0f;
            hasTriggeredBulkPickup = false;
            return;
        }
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
            if (CanPickUpTool(tool) && hit.distance < closestToolDist)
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


        bool holdingElectricBoxPart = IsHoldingElectricBoxPart();
        if (hitTool != currentHoveredTool)
        {
            if (currentHoveredTool != null) currentHoveredTool.SetOutline(false);
            currentHoveredTool = hitTool;
            if (currentHoveredTool != null && !holdingElectricBoxPart) currentHoveredTool.SetOutline(true);
        }
        else if (currentHoveredTool != null && holdingElectricBoxPart)
        {
            currentHoveredTool.SetOutline(false);
        }

        currentHoveredZone = hitZone;

        UpdateHoverFeedback();
    }

    private void UpdateHoverFeedback()
    {
        if (IsHoldingElectricBoxPart())
        {
            HideGhost();
            if (currentHoveredTool != null)
            {
                UpdatePrompt("<color=#FFB84D>Drop held part [Q] before picking up screwdriver</color>");
            }
            else
            {
                UpdatePrompt("");
            }
            return;
        }

        int heldCount = handStack != null ? handStack.Count : 0;
        int maxCount = handStack != null ? handStack.maxCapacity : 5;


        if (currentHoveredZone != null && heldCount > 0)
        {
            SortableTool nextTool = handStack.PeekNextTool();
            if (nextTool != null)
            {
                if (!currentHoveredZone.CanAcceptTool(nextTool, out string rejectReason))
                {
                    HideGhost();
                    UpdatePrompt($"<color=#FF5555>{rejectReason}</color>");
                    return;
                }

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


        if (currentHoveredZone != null && heldCount == 0 && currentHoveredZone.PlacedCount > 0 && CanTakeOutFromZone(currentHoveredZone))
        {
            UpdatePrompt($"Hold [E] to Scoop Tools from {currentHoveredZone.zoneName} ({currentHoveredZone.PlacedCount} tools)");
            return;
        }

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
        if (Input.GetKeyDown(dropKey) && handStack != null && !handStack.IsEmpty)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 dropOrigin = cam.transform.position + (cam.transform.forward * 0.8f);
            handStack.DropAllTools(dropOrigin, cam.transform.forward);
            HideGhost();
            return;
        }

        if (Input.GetKey(interactKey))
        {
            keyHoldTimer += Time.deltaTime;
            if (keyHoldTimer >= holdDurationForBulkPickup && !hasTriggeredBulkPickup)
            {
                if (currentHoveredZone != null && handStack != null && !handStack.IsFull && currentHoveredZone.PlacedCount > 0 && CanTakeOutFromZone(currentHoveredZone))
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
        if (IsHoldingElectricBoxPart()) return;

        if (currentHoveredZone != null && handStack != null && !handStack.IsEmpty)
        {
            ExecutePlaceOneTool(currentHoveredZone);
            return;
        }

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
        if (IsHoldingElectricBoxPart()) return;
        if (zone == null || handStack == null || !CanTakeOutFromZone(zone)) return;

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

        foreach (Collider c in currentGhostInstance.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Rigidbody r in currentGhostInstance.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(r);
        foreach (MonoBehaviour m in currentGhostInstance.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(m);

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
        CurrentPrompt = text ?? "";


        FPCRaycaster fpcRaycaster = GetComponent<FPCRaycaster>();
        if (fpcRaycaster != null && fpcRaycaster.interactionPromptText == interactionPromptText)
        {
            return;
        }

        if (interactionPromptText != null)
        {
            bool hasText = !string.IsNullOrEmpty(text);
            interactionPromptText.gameObject.SetActive(hasText);
            interactionPromptText.text = text;
        }
    }

    private static bool IsPegboardZone(ToolPlacementZone zone)
    {
        return zone != null && string.Equals(zone.zoneCategory, "Pegboard", System.StringComparison.OrdinalIgnoreCase);
    }

    private bool CanTakeOutFromZone(ToolPlacementZone zone)
    {
        return allowTakeOutFromPegboard || !IsPegboardZone(zone);
    }

    private bool CanPickUpTool(SortableTool tool)
    {
        if (tool == null || tool.IsCarried) return false;
        if (tool.IsPlacedInZone && !CanTakeOutFromZone(tool.CurrentZone)) return false;
        return true;
    }

    private void OnDisable()
    {
        ClearHoverState();
        HideGhost();
        UpdatePrompt("");
    }

    private void OnDestroy()
    {
        if (currentGhostInstance != null) Destroy(currentGhostInstance);
    }
}

