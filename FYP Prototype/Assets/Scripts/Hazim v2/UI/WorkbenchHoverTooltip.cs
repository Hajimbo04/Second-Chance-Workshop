using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;


public class WorkbenchHoverTooltip : MonoBehaviour
{
    public static WorkbenchHoverTooltip Instance { get; private set; }

    [Header("References (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    public WorkbenchToolController toolController;
    public ToolManager toolManager;
    public SaveManager saveManager;

    [Header("Behavior")]
    [Tooltip("Hide tooltips whenever the player is holding any physical workbench tool or legacy tool.")]
    public bool hideWhileHoldingTool = true;
    [Tooltip("When holding a screwdriver, show a 'Put down screwdriver first' hint over non-screw parts (internal components, back panel, ghost sockets) instead of hiding tooltips.")]
    public bool showScrewdriverHintOnNonScrewParts = true;
    [Tooltip("When holding the cleaning cloth, show a hint over donor items informing the player they do not need to be cleaned.")]
    public bool showDonorNoCleanHintOnCloth = true;
    [Tooltip("Hide tooltips while holding a part with the tweezers.")]
    public bool hideWhileHoldingTweezerPart = true;
    [Tooltip("Maximum raycast distance from the workbench camera.")]
    public float maxRaycastDistance = 8f;
    [Tooltip("Layers included in tooltip hover raycasts.")]
    public LayerMask raycastLayers = Physics.DefaultRaycastLayers;
    [Tooltip("Small delay (seconds) before showing the tooltip when hovering a new object. Set 0 for instant.")]
    [Min(0f)] public float showDelay = 0.04f;
    [Tooltip("Fade in/out speed for the tooltip CanvasGroup.")]
    public float fadeSpeed = 18f;

    [Header("Customizable Labels & Status Hints")]
    [Tooltip("Master toggle for showing helpful status hints like (Broken), (Working), (Click to remove), (Locked - Lv. 2).")]
    public bool showStatusHints = true;
    [Tooltip("Include the required screwdriver color on screw tooltips (e.g. 'Blue Screw').")]
    public bool showScrewColor = true;
    [Tooltip("Include the Job Item / Donor Item role tag on appliance tooltips.")]
    public bool showItemRoleTag = true;

    public string tutorialTabletLabel = "Tutorial Tablet";
    public string screwLabelSuffix = "Screw";
    public string backPanelLabel = "Back Panel";
    public string backPanelLockedHint = "Unscrew bolts first";
    public string backPanelReadyHint = "Click to remove";
    public string jobItemRoleLabel = "Job Item";
    public string donorItemRoleLabel = "Donor Item";
    public string brokenComponentHint = "Broken";
    public string workingComponentHint = "Working";
    public string ghostSocketHint = "Empty Slot";
    public string sprayPaintLockedHint = "Locked - Lv. 2";
    public string putDownScrewdriverHint = "Put down screwdriver first";
    public string donorNoCleanHint = "Salvage parts only — no need to clean";
    public string donorClothWarningHint = "Donor items don't need to be cleaned";

    [Header("Optional Custom UI Override (Auto-built if left empty)")]
    [Tooltip("Optional custom RectTransform panel for the tooltip. If unassigned, a runtime UI is created automatically.")]
    public RectTransform tooltipRoot;
    [Tooltip("Optional custom TMP_Text inside tooltipRoot.")]
    public TMP_Text tooltipText;
    [Tooltip("Optional CanvasGroup on tooltipRoot for smooth fading.")]
    public CanvasGroup tooltipCanvasGroup;
    [Tooltip("Optional TMP font asset used when auto-building the runtime tooltip.")]
    public TMP_FontAsset customFont;

    [Header("Auto-Built UI Styling & Positioning")]
    public Vector2 cursorOffset = new Vector2(18f, -18f);
    public float screenEdgePadding = 12f;
    public int canvasSortingOrder = 250;
    public float fontSize = 18f;
    public Color textColor = Color.white;
    public Color backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.9f);
    public Vector2 panelPadding = new Vector2(14f, 8f);

    private Canvas runtimeCanvas;
    private RectTransform canvasRect;
    private WorkshopDropZone workbenchZone;
    private string currentTargetText = string.Empty;
    private string pendingText = string.Empty;
    private float hoverTimer = 0f;
    private bool isVisible = false;
    private string temporaryStatusText = string.Empty;
    private float temporaryStatusTimer = 0f;

    public void ShowTemporaryStatus(string message, float duration = 1.5f)
    {
        temporaryStatusText = message ?? string.Empty;
        temporaryStatusTimer = Mathf.Max(0f, duration);
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Instance = this;
    }

    private void Start()
    {
        ResolveReferences();
        EnsureTooltipUI();
        SetAlphaImmediate(0f);
    }

    private void OnDisable()
    {
        HideImmediate();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (runtimeCanvas != null)
        {
            Destroy(runtimeCanvas.gameObject);
        }
    }

    private void ResolveReferences()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (toolController == null) toolController = WorkbenchToolController.Instance != null
            ? WorkbenchToolController.Instance
            : FindFirstObjectByType<WorkbenchToolController>();
        if (toolManager == null) toolManager = FindFirstObjectByType<ToolManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();

        if (workbenchZone == null)
        {
            foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
            {
                if (zone != null && zone.isWorkbenchZone)
                {
                    workbenchZone = zone;
                    break;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (viewManager == null) ResolveReferences();

        if (temporaryStatusTimer > 0f)
        {
            temporaryStatusTimer -= Time.unscaledDeltaTime;
            if (temporaryStatusTimer <= 0f)
            {
                temporaryStatusText = string.Empty;
            }
        }

        if (TryUpdateSprayPaintTooltip())
        {
            UpdateFadeAndPosition();
            return;
        }

        if (!CanShowTooltipNow())
        {
            ClearHoverState();
            UpdateFadeAndPosition();
            return;
        }

        Camera cam = GetActiveWorkbenchCamera();
        if (cam == null)
        {
            ClearHoverState();
            UpdateFadeAndPosition();
            return;
        }

        string detectedText = DetectHoveredTooltipText(cam);

        if (string.IsNullOrEmpty(detectedText))
        {
            ClearHoverState();
        }
        else
        {
            if (detectedText != pendingText)
            {
                pendingText = detectedText;
                hoverTimer = 0f;
            }

            hoverTimer += Time.unscaledDeltaTime;
            if (hoverTimer >= showDelay)
            {
                if (currentTargetText != pendingText)
                {
                    currentTargetText = pendingText;
                    ApplyTooltipText(currentTargetText);
                }
                isVisible = true;
            }
        }

        UpdateFadeAndPosition();
    }

    private bool TryUpdateSprayPaintTooltip()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode || viewManager.IsTransitioning)
            return false;
        if (Time.timeScale <= 0f)
            return false;
        if (PaintColorWheelUI.Instance != null && PaintColorWheelUI.Instance.IsOpen)
            return false;

        if (toolController == null) toolController = WorkbenchToolController.Instance;
        bool holdingSpray = toolController != null &&
                            toolController.HeldTool != null &&
                            toolController.HeldTool.toolKind == WorkbenchToolKind.SprayPaint;
        if (!holdingSpray) return false;

        string msg = !string.IsNullOrEmpty(temporaryStatusText)
            ? temporaryStatusText
            : (PaintColorWheelUI.Instance != null ? PaintColorWheelUI.Instance.ChooseColorTooltip : "Press [C] to choose color");

        if (currentTargetText != msg)
        {
            currentTargetText = msg;
            ApplyTooltipText(currentTargetText);
        }
        isVisible = true;
        return true;
    }

    private bool IsHoldingScrewdriver()
    {
        if (toolController == null) toolController = WorkbenchToolController.Instance;
        if (toolController != null && toolController.HeldTool != null &&
            toolController.HeldTool.toolKind == WorkbenchToolKind.Screwdriver)
        {
            return true;
        }

        if ((toolManager == null || !toolManager.isToolModeActive) &&
            PlayerToolInventory.Instance != null &&
            PlayerToolInventory.Instance.EquippedType != ScrewdriverType.None)
        {
            return true;
        }

        return false;
    }

    private bool IsHoldingCleaningCloth()
    {
        if (toolController == null) toolController = WorkbenchToolController.Instance;
        if (toolController != null && toolController.HeldTool != null &&
            toolController.HeldTool.toolKind == WorkbenchToolKind.CleaningCloth)
        {
            return true;
        }

        if (toolManager != null && toolManager.isToolModeActive && toolManager.activeToolID == 1)
        {
            return true;
        }

        return false;
    }

    private string FormatPutDownScrewdriverTooltip(string partLabel)
    {
        string hint = string.IsNullOrWhiteSpace(putDownScrewdriverHint) ? "Put down screwdriver first" : putDownScrewdriverHint;
        if (string.IsNullOrWhiteSpace(partLabel))
            return $"<color=#FFB84D>{hint}</color>";
        return $"{partLabel}\n<color=#FFB84D>{hint}</color>";
    }

    private bool CanShowTooltipNow()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode || viewManager.IsTransitioning)
            return false;

        if (Time.timeScale <= 0f)
            return false;

        if (WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning)
            return false;

        if (TutorialPopupUI.Instance != null && TutorialPopupUI.Instance.IsOpen)
            return false;

        if (IsBlockingUIOpen())
            return false;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return false;

        if (hideWhileHoldingTool)
        {
            if (toolController == null) toolController = WorkbenchToolController.Instance;
            bool holdingScrewdriver = IsHoldingScrewdriver();
            bool holdingCloth = IsHoldingCleaningCloth();
            bool allowScrewdriverHint = holdingScrewdriver && showScrewdriverHintOnNonScrewParts;
            bool allowClothHint = holdingCloth && showDonorNoCleanHintOnCloth;

            if (toolController != null && toolController.HasHeldTool)
            {
                if (!allowScrewdriverHint && !allowClothHint)
                    return false;
            }
            if (toolManager != null && toolManager.isToolModeActive && !allowClothHint)
                return false;
        }

        if (Input.GetMouseButton(1))
            return false;

        ItemPickupController[] items = FindObjectsByType<ItemPickupController>(FindObjectsSortMode.None);
        foreach (ItemPickupController item in items)
        {
            if (item == null) continue;
            if (item.isDraggingOnTable || item.IsTransitioning)
                return false;

            if (item.isPickedUp)
            {
                DisassemblyController dis = item.GetComponent<DisassemblyController>();
                if (dis != null && dis.IsHoldingBolt)
                    return false;

                if (hideWhileHoldingTweezerPart)
                {
                    ReassemblyController reassembly = item.GetComponent<ReassemblyController>();
                    if (reassembly != null && reassembly.IsHoldingPart)
                        return false;
                }
            }
        }

        return true;
    }

    private bool IsBlockingUIOpen()
    {
        if (viewManager == null) return false;
        return (viewManager.clipboardPanel != null && viewManager.clipboardPanel.activeInHierarchy) ||
               (viewManager.partsBinPanel != null && viewManager.partsBinPanel.activeInHierarchy) ||
               (viewManager.summaryPanel != null && viewManager.summaryPanel.activeInHierarchy) ||
               (viewManager.shopPanel != null && viewManager.shopPanel.activeInHierarchy) ||
               (viewManager.winPopupPanel != null && viewManager.winPopupPanel.activeInHierarchy) ||
               (viewManager.losePopupPanel != null && viewManager.losePopupPanel.activeInHierarchy);
    }

    private Camera GetActiveWorkbenchCamera()
    {
        if (viewManager != null && viewManager.workbenchCamera != null && viewManager.workbenchCamera.isActiveAndEnabled)
            return viewManager.workbenchCamera;
        return Camera.main;
    }

    private string DetectHoveredTooltipText(Camera cam)
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRaycastDistance, raycastLayers, QueryTriggerInteraction.Collide);
        if (hits == null || hits.Length == 0)
            return null;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        DisassemblyController[] allDisassemblers = FindObjectsByType<DisassemblyController>(FindObjectsSortMode.None);
        bool holdingScrewdriver = IsHoldingScrewdriver();
        bool holdingCloth = IsHoldingCleaningCloth();

        if (holdingCloth)
        {
            if (!showDonorNoCleanHintOnCloth)
                return null;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                ItemPickupController parentItem = hit.collider.transform.GetComponentInParent<ItemPickupController>();
                if (parentItem == null || !IsItemOnWorkbenchOrInspected(parentItem))
                    continue;

                if (!parentItem.isCustomerItem)
                {
                    string warning = string.IsNullOrWhiteSpace(donorClothWarningHint)
                        ? "Donor items don't need to be cleaned"
                        : donorClothWarningHint;
                    string itemHeader = FormatItemBodyLabel(parentItem, includeDonorHint: false);
                    return $"{itemHeader}\n<color=#FFB84D>{warning}</color>";
                }

                return null;
            }

            return null;
        }


        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            Transform hitTransform = hit.collider.transform;

            if (hitTransform.GetComponentInParent<PhysicalReplacementPart>() != null)
            {
                return holdingScrewdriver && showScrewdriverHintOnNonScrewParts
                    ? FormatPutDownScrewdriverTooltip(null)
                    : null;
            }

            WorkbenchTutorialDevice tutorialDevice = hitTransform.GetComponentInParent<WorkbenchTutorialDevice>();
            if (tutorialDevice != null)
            {
                return holdingScrewdriver ? null : tutorialTabletLabel;
            }

            WorkbenchPhysicalTool physTool = hitTransform.GetComponentInParent<WorkbenchPhysicalTool>();
            if (physTool != null && !physTool.IsHeld)
            {
                return holdingScrewdriver ? null : FormatPhysicalToolLabel(physTool);
            }

            ItemPickupController parentItem = hitTransform.GetComponentInParent<ItemPickupController>();
            if (parentItem == null)
            {
                GameObject looseBolt = FindBoltRootInHierarchy(hitTransform, "Bolt");
                if (looseBolt != null)
                {
                    if (holdingScrewdriver)
                    {
                        return showScrewdriverHintOnNonScrewParts
                            ? FormatPutDownScrewdriverTooltip(FormatScrewLabel(looseBolt, FindOwnerDisassemblyForBolt(looseBolt, allDisassemblers)))
                            : null;
                    }
                    return FormatScrewLabel(looseBolt, FindOwnerDisassemblyForBolt(looseBolt, allDisassemblers));
                }

                DisassemblyController looseCoverOwner = FindOwnerDisassemblyForCover(hitTransform, allDisassemblers);
                if (looseCoverOwner != null)
                {
                    if (holdingScrewdriver)
                    {
                        return showScrewdriverHintOnNonScrewParts
                            ? FormatPutDownScrewdriverTooltip(backPanelLabel)
                            : null;
                    }
                    return FormatBackPanelLabel(looseCoverOwner, isAttached: false);
                }

                continue;
            }

            if (!IsItemOnWorkbenchOrInspected(parentItem))
                continue;

            return ResolveItemSubTargetTooltip(parentItem, hits, cam.transform.position, holdingScrewdriver);
        }

        return null;
    }

    private string ResolveItemSubTargetTooltip(ItemPickupController item, RaycastHit[] sortedHits, Vector3 camPos, bool holdingScrewdriver)
    {
        DisassemblyController dis = item.GetComponent<DisassemblyController>();
        ItemStateManager stateMgr = item.GetComponent<ItemStateManager>();
        PartExtractionController extractor = item.GetComponent<PartExtractionController>();
        ReassemblyController reassembly = item.GetComponent<ReassemblyController>();

        string boltTag = dis != null && !string.IsNullOrEmpty(dis.boltTag) ? dis.boltTag : "Bolt";
        string brokenTag = extractor != null && !string.IsNullOrEmpty(extractor.brokenPartTag) ? extractor.brokenPartTag : "BrokenPart";
        bool coverAttached = stateMgr != null && stateMgr.IsCoverAttached();

        Vector3 itemCenter = GetItemBoundsCenter(item);
        Vector3 toCamera = (camPos - itemCenter).normalized;

        float firstItemHitDist = float.MaxValue;
        float firstChildBodyHitDist = float.MaxValue;

        foreach (RaycastHit hit in sortedHits)
        {
            if (hit.collider == null || !hit.collider.transform.IsChildOf(item.transform)) continue;
            Transform t = hit.collider.transform;
            if (t.CompareTag("GhostSocket")) continue;

            if (hit.distance < firstItemHitDist)
                firstItemHitDist = hit.distance;

            if (!hit.collider.isTrigger && t != item.transform &&
                !IsSubTargetCollider(t, item.transform, dis, boltTag, brokenTag))
            {
                if (hit.distance < firstChildBodyHitDist)
                    firstChildBodyHitDist = hit.distance;
            }
        }

        const float directHitTolerance = 0.006f;

        foreach (RaycastHit hit in sortedHits)
        {
            if (hit.collider == null || !hit.collider.transform.IsChildOf(item.transform)) continue;
            GameObject bolt = FindBoltRootInHierarchy(hit.collider.transform, boltTag);
            if (bolt != null && bolt.transform.IsChildOf(item.transform))
            {
                bool isClosestHit = hit.distance <= firstItemHitDist + directHitTolerance;
                bool occludedByBodyMesh = hit.distance > firstChildBodyHitDist + directHitTolerance;
                if (!isClosestHit && (occludedByBodyMesh || !IsPointOnCameraFacingSide(hit.point, itemCenter, toCamera)))
                    continue;

                if (holdingScrewdriver)
                    return null;

                return FormatScrewLabel(bolt, dis);
            }
        }

        if (!coverAttached && IsOpenCavityFacingCamera(item, reassembly, itemCenter, toCamera))
        {
            PartInstallationController[] installers = item.GetComponentsInChildren<PartInstallationController>(true);

            foreach (RaycastHit hit in sortedHits)
            {
                if (hit.collider == null || !hit.collider.transform.IsChildOf(item.transform)) continue;
                Transform t = hit.collider.transform;

                bool isClosestHit = hit.distance <= firstItemHitDist + directHitTolerance;
                bool occludedByBodyMesh = hit.distance > firstChildBodyHitDist + directHitTolerance;
                if (!isClosestHit && occludedByBodyMesh)
                    continue;

                if (TryResolveInternalGhostSocketLabel(t, installers, out string ghostLabel))
                {
                    return holdingScrewdriver ? FormatPutDownScrewdriverTooltip(ghostLabel) : ghostLabel;
                }

                if (t.CompareTag("GhostSocket")) continue;

                ReplaceableComponent repComp = t.GetComponentInParent<ReplaceableComponent>();
                if (repComp != null && repComp.transform.IsChildOf(item.transform))
                {
                    string compLabel = FormatInternalComponentLabel(repComp, t.GetComponentInParent<BrokenPartData>(), repComp.gameObject);
                    return holdingScrewdriver ? FormatPutDownScrewdriverTooltip(compLabel) : compLabel;
                }

                BrokenPartData brokenData = t.GetComponentInParent<BrokenPartData>();
                if (brokenData != null && brokenData.transform.IsChildOf(item.transform))
                {
                    string compLabel = FormatInternalComponentLabel(null, brokenData, brokenData.gameObject);
                    return holdingScrewdriver ? FormatPutDownScrewdriverTooltip(compLabel) : compLabel;
                }

                if (t.CompareTag(brokenTag))
                {
                    string compLabel = FormatInternalComponentLabel(null, null, t.gameObject);
                    return holdingScrewdriver ? FormatPutDownScrewdriverTooltip(compLabel) : compLabel;
                }
            }
        }

        if (dis != null && dis.accessCoverMesh != null && dis.accessCoverMesh.transform.IsChildOf(item.transform))
        {
            foreach (RaycastHit hit in sortedHits)
            {
                if (hit.collider == null) continue;
                Transform t = hit.collider.transform;
                if (t.gameObject == dis.accessCoverMesh || t.IsChildOf(dis.accessCoverMesh.transform))
                {
                    bool isClosestHit = hit.distance <= firstItemHitDist + directHitTolerance;
                    bool occludedByBodyMesh = hit.distance > firstChildBodyHitDist + directHitTolerance;
                    if (!isClosestHit && (occludedByBodyMesh || !IsPointOnCameraFacingSide(hit.point, itemCenter, toCamera)))
                        continue;

                    if (holdingScrewdriver)
                    {
                        return FormatPutDownScrewdriverTooltip(backPanelLabel);
                    }

                    return FormatBackPanelLabel(dis, isAttached: true);
                }
            }
        }

        if (holdingScrewdriver)
            return null;

        return FormatItemBodyLabel(item);
    }

    private bool TryResolveInternalGhostSocketLabel(Transform hitTransform, PartInstallationController[] installers, out string label)
    {
        label = null;
        if (hitTransform == null || installers == null) return false;

        foreach (var installer in installers)
        {
            if (installer == null) continue;

            if (installer.ghostSocketRef != null && installer.ghostSocketRef.activeInHierarchy &&
                (hitTransform.gameObject == installer.ghostSocketRef || hitTransform.IsChildOf(installer.ghostSocketRef.transform)))
            {
                label = FormatGhostSocketLabel(installer.requiredPartID, installer.ghostSocketRef.name);
                return true;
            }

            if (installer.extraParts != null)
            {
                foreach (var extra in installer.extraParts)
                {
                    if (extra != null && extra.ghostSocketRef != null && extra.ghostSocketRef.activeInHierarchy &&
                        (hitTransform.gameObject == extra.ghostSocketRef || hitTransform.IsChildOf(extra.ghostSocketRef.transform)))
                    {
                        label = FormatGhostSocketLabel(extra.requiredPartID, extra.ghostSocketRef.name);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private string FormatGhostSocketLabel(string requiredPartID, string fallbackObjName)
    {
        string partName = !string.IsNullOrWhiteSpace(requiredPartID)
            ? ShopUIController.GetDisplayPartName(requiredPartID)
            : CleanObjectName(fallbackObjName.Replace("Ghost_Socket", "").Replace("GhostSocket", ""));

        if (string.IsNullOrWhiteSpace(partName))
            partName = "Part";

        if (!showStatusHints || string.IsNullOrWhiteSpace(ghostSocketHint))
            return partName;

        return $"{partName} ({ghostSocketHint})";
    }

    private bool IsSubTargetCollider(Transform t, Transform itemRoot, DisassemblyController dis, string boltTag, string brokenTag)
    {
        if (FindBoltRootInHierarchy(t, boltTag) != null)
            return true;

        if (dis != null && dis.accessCoverMesh != null &&
            (t.gameObject == dis.accessCoverMesh || t.IsChildOf(dis.accessCoverMesh.transform)))
            return true;

        if (t.CompareTag(brokenTag))
            return true;

        ReplaceableComponent repComp = t.GetComponentInParent<ReplaceableComponent>();
        if (repComp != null && repComp.transform.IsChildOf(itemRoot))
            return true;

        BrokenPartData brokenData = t.GetComponentInParent<BrokenPartData>();
        if (brokenData != null && brokenData.transform.IsChildOf(itemRoot))
            return true;

        return false;
    }

    private Vector3 GetItemBoundsCenter(ItemPickupController item)
    {
        Renderer[] renderers = item.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;
        Bounds combined = default;

        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled) continue;
            if (r.CompareTag("GhostSocket")) continue;

            if (!hasBounds)
            {
                combined = r.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }

        return hasBounds ? combined.center : item.transform.position;
    }

    private bool IsPointOnCameraFacingSide(Vector3 worldPoint, Vector3 itemCenter, Vector3 toCameraDir)
    {
        Vector3 fromCenter = worldPoint - itemCenter;
        if (fromCenter.sqrMagnitude < 0.00001f)
            return true;

        return Vector3.Dot(fromCenter.normalized, toCameraDir) >= 0.05f;
    }

    private bool IsOpenCavityFacingCamera(ItemPickupController item, ReassemblyController reassembly, Vector3 itemCenter, Vector3 toCameraDir)
    {
        if (reassembly != null && reassembly.backPanelGhost != null)
        {
            Vector3 openBackDir = reassembly.backPanelGhost.transform.position - itemCenter;
            if (openBackDir.sqrMagnitude > 0.00001f)
            {
                return Vector3.Dot(openBackDir.normalized, toCameraDir) >= -0.05f;
            }
        }
        return true;
    }

    private bool IsItemOnWorkbenchOrInspected(ItemPickupController item)
    {
        if (item == null) return false;
        if (item.isPickedUp) return true;

        if (workbenchZone == null)
        {
            ResolveReferences();
        }

        if (workbenchZone != null)
        {
            if (workbenchZone.customerItem == item || workbenchZone.donorItem == item || workbenchZone.currentItem == item)
                return true;

            if (workbenchZone.dropPoint != null && item.transform.IsChildOf(workbenchZone.dropPoint))
                return true;

            return false;
        }

        return true;
    }

    private GameObject FindBoltRootInHierarchy(Transform t, string boltTag)
    {
        if (string.IsNullOrEmpty(boltTag)) return null;
        Transform curr = t;
        while (curr != null)
        {
            if (curr.CompareTag(boltTag))
                return curr.gameObject;
            curr = curr.parent;
        }
        return null;
    }

    private DisassemblyController FindOwnerDisassemblyForBolt(GameObject bolt, DisassemblyController[] allDisassemblers)
    {
        if (bolt == null || allDisassemblers == null) return null;
        foreach (DisassemblyController dc in allDisassemblers)
        {
            if (dc != null && dc.IsOwnBolt(bolt))
                return dc;
        }
        return null;
    }

    private DisassemblyController FindOwnerDisassemblyForCover(Transform hitTransform, DisassemblyController[] allDisassemblers)
    {
        if (hitTransform == null || allDisassemblers == null) return null;
        foreach (DisassemblyController dc in allDisassemblers)
        {
            if (dc == null || dc.accessCoverMesh == null) continue;
            if (hitTransform.gameObject == dc.accessCoverMesh || hitTransform.IsChildOf(dc.accessCoverMesh.transform))
                return dc;
        }
        return null;
    }

    private string FormatPhysicalToolLabel(WorkbenchPhysicalTool tool)
    {
        string baseName = tool.GetDisplayName();
        if (showStatusHints && tool.toolKind == WorkbenchToolKind.SprayPaint)
        {
            if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
            bool unlocked = saveManager == null || saveManager.IsToolUnlocked(2);
            if (!unlocked && !string.IsNullOrWhiteSpace(sprayPaintLockedHint))
            {
                return $"{baseName} ({sprayPaintLockedHint})";
            }
        }
        return baseName;
    }

    private string FormatScrewLabel(GameObject bolt, DisassemblyController ownerDisassembly)
    {
        if (!showScrewColor)
            return screwLabelSuffix;

        ScrewTypeRequirement req = bolt != null ? bolt.GetComponent<ScrewTypeRequirement>() : null;
        ScrewdriverType screwType = req != null
            ? req.requiredType
            : (ownerDisassembly != null ? ownerDisassembly.defaultScrewType : ScrewdriverType.None);

        if (screwType == ScrewdriverType.None)
            return screwLabelSuffix;

        return $"{screwType.ToDisplayName()} {screwLabelSuffix}";
    }

    private string FormatBackPanelLabel(DisassemblyController dis, bool isAttached)
    {
        if (!showStatusHints || !isAttached || dis == null)
            return backPanelLabel;

        if (dis.remainingParts > 0)
        {
            return string.IsNullOrWhiteSpace(backPanelLockedHint)
                ? backPanelLabel
                : $"{backPanelLabel} ({backPanelLockedHint})";
        }

        return string.IsNullOrWhiteSpace(backPanelReadyHint)
            ? backPanelLabel
            : $"{backPanelLabel} ({backPanelReadyHint})";
    }

    private string FormatInternalComponentLabel(ReplaceableComponent repComp, BrokenPartData brokenData, GameObject partObj)
    {
        string partName = null;
        if (repComp != null && !string.IsNullOrWhiteSpace(repComp.componentName))
            partName = repComp.componentName.Trim();
        else if (brokenData != null && !string.IsNullOrWhiteSpace(brokenData.partName))
            partName = brokenData.partName.Trim();
        else if (partObj != null)
            partName = CleanObjectName(partObj.name);

        if (string.IsNullOrEmpty(partName))
            partName = "Component";

        if (!showStatusHints)
            return partName;

        bool isWorking = repComp != null && repComp.currentState == ReplaceableComponent.ComponentState.Repaired;
        string hint = isWorking ? workingComponentHint : brokenComponentHint;
        return string.IsNullOrWhiteSpace(hint) ? partName : $"{partName} ({hint})";
    }

    private string FormatItemBodyLabel(ItemPickupController item, bool includeDonorHint = true)
    {
        string baseName = null;

        ItemDataHandler dataHandler = item.GetComponent<ItemDataHandler>();
        if (dataHandler != null && dataHandler.loadedData != null && !string.IsNullOrWhiteSpace(dataHandler.loadedData.itemName))
        {
            baseName = dataHandler.loadedData.itemName.Trim();
        }
        else
        {
            DonorDevice donor = item.GetComponent<DonorDevice>();
            if (donor != null && !string.IsNullOrWhiteSpace(donor.deviceName) && donor.deviceName != "Unknown Device")
            {
                baseName = donor.deviceName.Trim();
            }
        }

        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = CleanObjectName(item.gameObject.name);
        }

        string header = baseName;
        if (showItemRoleTag)
        {
            string role = item.isCustomerItem ? jobItemRoleLabel : donorItemRoleLabel;
            if (!string.IsNullOrWhiteSpace(role))
            {
                header = $"{baseName} ({role})";
            }
        }

        if (includeDonorHint && !item.isCustomerItem && showStatusHints && !string.IsNullOrWhiteSpace(donorNoCleanHint))
        {
            return $"{header}\n<color=#A8D4B5>{donorNoCleanHint}</color>";
        }

        return header;
    }

    private string CleanObjectName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
        string cleaned = rawName.Replace("(Clone)", "").Replace("_Body", "").Replace(" Body", "").Replace("_", " ").Trim();
        return cleaned;
    }

    private void ClearHoverState()
    {
        pendingText = string.Empty;
        currentTargetText = string.Empty;
        hoverTimer = 0f;
        isVisible = false;
    }

    private void HideImmediate()
    {
        ClearHoverState();
        SetAlphaImmediate(0f);
    }

    private void ApplyTooltipText(string text)
    {
        EnsureTooltipUI();
        if (tooltipText != null)
        {
            tooltipText.text = text;
        }
        if (tooltipRoot != null)
        {
            bool wasActive = tooltipRoot.gameObject.activeSelf;
            if (!wasActive) tooltipRoot.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRoot);
            if (!wasActive && !isVisible) tooltipRoot.gameObject.SetActive(false);
        }
    }

    private void UpdateFadeAndPosition()
    {
        if (tooltipRoot == null || tooltipCanvasGroup == null) return;

        float targetAlpha = isVisible ? 1f : 0f;
        if (isVisible && !tooltipRoot.gameObject.activeSelf)
        {
            tooltipRoot.gameObject.SetActive(true);
        }

        tooltipCanvasGroup.alpha = Mathf.MoveTowards(tooltipCanvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * fadeSpeed);

        if (tooltipCanvasGroup.alpha > 0.001f)
        {
            UpdateTooltipPosition();
        }
        else if (!isVisible && tooltipRoot.gameObject.activeSelf)
        {
            tooltipRoot.gameObject.SetActive(false);
        }
    }

    private void SetAlphaImmediate(float alpha)
    {
        if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = alpha;
        if (tooltipRoot != null) tooltipRoot.gameObject.SetActive(alpha > 0.001f);
    }

    private void UpdateTooltipPosition()
    {
        if (tooltipRoot == null) return;

        Vector2 mousePos = Input.mousePosition;
        Vector2 size = tooltipRoot.rect.size;
        float scaleFactor = 1f;
        Canvas parentCanvas = tooltipRoot.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            scaleFactor = parentCanvas.scaleFactor;
        }

        Vector2 scaledSize = size * scaleFactor;
        Vector2 desiredPos = mousePos + cursorOffset;

        if (desiredPos.x + scaledSize.x > Screen.width - screenEdgePadding)
        {
            desiredPos.x = mousePos.x - Mathf.Abs(cursorOffset.x) - scaledSize.x;
        }
        if (desiredPos.y - scaledSize.y < screenEdgePadding)
        {
            desiredPos.y = mousePos.y + Mathf.Abs(cursorOffset.y) + scaledSize.y;
        }

        desiredPos.x = Mathf.Clamp(desiredPos.x, screenEdgePadding, Mathf.Max(screenEdgePadding, Screen.width - scaledSize.x - screenEdgePadding));
        desiredPos.y = Mathf.Clamp(desiredPos.y, scaledSize.y + screenEdgePadding, Mathf.Max(scaledSize.y + screenEdgePadding, Screen.height - screenEdgePadding));

        tooltipRoot.position = new Vector3(desiredPos.x, desiredPos.y, 0f);
    }

    private void EnsureTooltipUI()
    {
        if (tooltipRoot != null && tooltipText != null)
        {
            if (tooltipCanvasGroup == null)
            {
                tooltipCanvasGroup = tooltipRoot.GetComponent<CanvasGroup>();
                if (tooltipCanvasGroup == null)
                    tooltipCanvasGroup = tooltipRoot.gameObject.AddComponent<CanvasGroup>();
            }
            tooltipCanvasGroup.interactable = false;
            tooltipCanvasGroup.blocksRaycasts = false;
            tooltipRoot.pivot = new Vector2(0f, 1f);
            return;
        }

        GameObject canvasObj = new GameObject("WorkbenchHoverTooltipCanvas");
        runtimeCanvas = canvasObj.AddComponent<Canvas>();
        runtimeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        runtimeCanvas.sortingOrder = canvasSortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CanvasGroup canvasGroupRoot = canvasObj.AddComponent<CanvasGroup>();
        canvasGroupRoot.interactable = false;
        canvasGroupRoot.blocksRaycasts = false;

        canvasRect = canvasObj.GetComponent<RectTransform>();

        GameObject panelObj = new GameObject("TooltipPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);
        tooltipRoot = panelObj.AddComponent<RectTransform>();
        tooltipRoot.anchorMin = Vector2.zero;
        tooltipRoot.anchorMax = Vector2.zero;
        tooltipRoot.pivot = new Vector2(0f, 1f);

        Image bg = panelObj.AddComponent<Image>();
        bg.color = backgroundColor;
        bg.raycastTarget = false;

        HorizontalLayoutGroup layout = panelObj.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(
            Mathf.RoundToInt(panelPadding.x),
            Mathf.RoundToInt(panelPadding.x),
            Mathf.RoundToInt(panelPadding.y),
            Mathf.RoundToInt(panelPadding.y)
        );
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = panelObj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        tooltipCanvasGroup = panelObj.AddComponent<CanvasGroup>();
        tooltipCanvasGroup.interactable = false;
        tooltipCanvasGroup.blocksRaycasts = false;

        GameObject textObj = new GameObject("TooltipText");
        textObj.transform.SetParent(panelObj.transform, false);
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.fontSize = fontSize;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        if (customFont != null)
        {
            tmp.font = customFont;
        }

        tooltipText = tmp;
        tooltipRoot.gameObject.SetActive(false);
    }
}
