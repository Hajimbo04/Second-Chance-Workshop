using UnityEngine; 
using UnityEngine.EventSystems; 
using UnityEngine.UI;
using System.Collections.Generic; 
using System; 
using System.Collections;

public class DisassemblyController : MonoBehaviour 
{ 
    [Header("References")] 
    public ItemPickupController itemController; 
    public ItemStateManager stateManager;

    [Header("Removable Cover (Radio/Walkman/Toaster)")]
    [Tooltip("Drag BackPanel_Mesh / CassetteShell_Mesh here so it auto-hides when unbolted and reappears during Reassembly.")]
    public GameObject accessCoverMesh;
    /// <summary>True while the detached cover is flying to the workbench holder (not pickable yet).</summary>
    [HideInInspector] public bool isPanelFlying = false;
    /// <summary>Frame on which the cover was last detached.</summary>
    [HideInInspector] public int lastPanelExtractFrame = -100;
    /// <summary>When true (e.g. on placement hologram clones), OnDestroy will not sweep detached scene parts.</summary>
    [HideInInspector] public bool suppressDestroyCleanup = false;
    private bool hasCoverBeenDetached = false;
    public bool HasCoverBeenDetached => hasCoverBeenDetached;
    [Header("Disassembly & Reassembly Settings")]
    public string boltTag = "Bolt";
    [Tooltip("Used for bolts without a ScrewTypeRequirement component. Individual bolts can override this.")]
    public ScrewdriverType defaultScrewType = ScrewdriverType.Type1;
    public int clicksToRemove = 3;
    [Tooltip("How far the bolt moves out/in per click unit (total travel = movePerClick * clicksToRemove).")]
    public float movePerClick = 0.05f;
    [Tooltip("Direction the bolt travels when unscrewing, in the BOLT's local space (e.g. 0,1,0 = local Y; 0,0,-1 = local -Z). Screwing back in uses the opposite direction.")]
    public Vector3 unscrewDirection = Vector3.up;

    [Header("Screw Hold & Rotation Settings (Feature 20)")]
    [Tooltip("How long (in seconds) the player must hold Left-Click to screw or unscrew a bolt.")]
    public float screwHoldDuration = 1.25f;
    [Tooltip("Axis in the bolt's local space to rotate around while holding Left-Click (e.g. 0,1,0 = local Y; 0,0,1 = local Z).")]
    public Vector3 screwRotationAxis = Vector3.up;
    [Tooltip("Rotation speed (degrees per second) while holding Left-Click on a bolt.")]
    public float screwRotationSpeed = 720f;
    [Tooltip("Flip the held screwdriver to the opposite end of the screw axis if this model faces the other way.")]
    public bool reverseScrewdriverFacing = false;

    [Header("Screw Progress Bar Settings (Feature 20)")]
    [Tooltip("Screen-space pixel offset from the screw's 3D position for the progress bar.")]
    public Vector2 progressBarScreenOffset = new Vector2(0f, 35f);
    [Tooltip("Size of the visual progress bar in pixels (width, height).")]
    public Vector2 progressBarSize = new Vector2(70f, 12f);
    public Color progressBarFillColor = new Color(0.2f, 0.9f, 0.4f, 1f);
    public Color progressBarBackColor = new Color(0.1f, 0.1f, 0.1f, 0.85f);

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

    /// <summary>Normalized rotation axis (local space). Falls back to unscrew direction if zero.</summary>
    public Vector3 GetScrewRotationAxis()
    {
        return screwRotationAxis.sqrMagnitude > 0.0001f ? screwRotationAxis.normalized : GetUnscrewDirection();
    }

    /// <summary>Total distance the bolt travels from fully tightened to fully unscrewed.</summary>
    public float GetTotalUnscrewDistance()
    {
        return movePerClick * Mathf.Max(1, clicksToRemove);
    }

    [Header("State Tracking")]
    public int totalBolts = 0;
    public int remainingParts = 0;
    public bool isReassemblingBolts = false;
    public event Action OnBoltTurned;
    public event Action OnBoltRemoved;
    public event Action OnBoltTightened;
    public event Action OnAllBoltsTightened;
    public event Action<Vector3> OnBoltLandedInTray;
    public event Action<Vector3> OnPanelExtracted;
    public event Action OnScrewFit;
    public event Action OnScrewNotFit;
    /// <summary>Read-only: true while Left-Click is held on a bolt (screwing or unscrewing). Used by DisassemblyAudioBridge.</summary>
    public bool IsHoldingBolt => activeHoldBolt != null;
    /// <summary>Read-only: world position of the bolt currently being held (falls back to the item position).</summary>
    public Vector3 ActiveBoltPosition => activeHoldBolt != null ? activeHoldBolt.transform.position : transform.position;

    public float CurrentBoltProgress
    {
        get
        {
            if (activeHoldBolt != null && boltProgress.TryGetValue(activeHoldBolt, out float prog))
                return prog;
            return 0f;
        }
    }

    public bool IsUnscrewing => !isReassemblingBolts;

    private List<GameObject> boltObjects = new List<GameObject>();
    private Dictionary<GameObject, int> boltClickCounts = new Dictionary<GameObject, int>();
    private Dictionary<GameObject, float> boltProgress = new Dictionary<GameObject, float>();
    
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

    private GameObject activeHoldBolt = null;
    private int lastTurnStep = -1;
    private int boltPlacedFrame = -1;
    private Canvas progressCanvas;
    private RectTransform progressBarRoot;
    private RectTransform progressBarFill;
    private Image progressBarBackImage;
    private Image progressBarFillImage;

    public bool IsOwnBolt(GameObject bolt)
    {
        return bolt != null && boltObjects != null && boltObjects.Contains(bolt);
    }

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
        boltProgress.Clear();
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
                boltProgress[boltObj] = 0f;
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
        {
            StopHoldingBolt();
            return;
        }
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            StopHoldingBolt();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            HandleMouseDownRaycast();
        }

        if (Input.GetMouseButton(0) && activeHoldBolt != null)
        {
            ProcessBoltHold();
        }
        else if (!Input.GetMouseButton(0) && activeHoldBolt != null)
        {
            StopHoldingBolt();
        }
    }

    void LateUpdate()
    {
        if (activeHoldBolt != null && progressBarRoot != null && progressBarRoot.gameObject.activeSelf)
        {
            UpdateProgressBarPosition(activeHoldBolt);
        }
    }

    private void OnDisable()
    {
        StopHoldingBolt();
        isPanelFlying = false;
    }

    private void OnDestroy()
    {
        if (!suppressDestroyCleanup)
        {
            SweepDetachedParts();
        }
        if (progressCanvas != null)
        {
            Destroy(progressCanvas.gameObject);
        }
    }

    private GameObject FindBoltInHierarchy(Transform t)
    {
        Transform curr = t;
        while (curr != null)
        {
            if (curr.CompareTag(boltTag))
                return curr.gameObject;
            curr = curr.parent;
        }
        return null;
    }

    private void HandleMouseDownRaycast()
    {
        if (Camera.main == null) return;
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            GameObject bolt = FindBoltInHierarchy(hit.collider.transform);
            if (bolt != null && bolt.transform.IsChildOf(this.transform))
            {
                if (Time.frameCount == boltPlacedFrame) return;
                if (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.LastToolPickedUpFrame == Time.frameCount) return;
                TryBeginBoltHold(bolt);
                return;
            }
        }

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            GameObject bolt = FindBoltInHierarchy(hit.collider.transform);
            if (bolt != null && !bolt.transform.IsChildOf(this.transform))
            {
                return;
            }
        }

        ReassemblyController reassembly = GetComponent<ReassemblyController>();
        bool tweezerBusy = reassembly != null && (reassembly.IsHoldingPart || reassembly.LastActionFrame == Time.frameCount);
        bool screwingOrReassembling = isReassemblingBolts || activeHoldBolt != null || IsHoldingAnyScrewdriver() || HasAnyAttachedBolt();
        bool coverCanBeDetached = !screwingOrReassembling && (isBackPanelReadyToRemove || remainingParts <= 0);
        if (accessCoverMesh != null && !isPanelFlying && !tweezerBusy && coverCanBeDetached && accessCoverMesh.transform.IsChildOf(this.transform))
        {
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                if (hit.collider.gameObject == accessCoverMesh || hit.collider.transform.IsChildOf(accessCoverMesh.transform))
                {
                    ExtractBackPanel();
                    return;
                }
            }
        }
    }

    private bool IsHoldingAnyScrewdriver()
    {
        if (WorkbenchToolController.Instance != null &&
            WorkbenchToolController.Instance.HeldTool != null &&
            WorkbenchToolController.Instance.HeldTool.toolKind == WorkbenchToolKind.Screwdriver)
        {
            return true;
        }
        if (PlayerToolInventory.Instance != null &&
            PlayerToolInventory.Instance.EquippedType != ScrewdriverType.None)
        {
            return true;
        }
        return false;
    }

    private bool HasAnyAttachedBolt()
    {
        if (boltObjects == null) return false;
        for (int i = 0; i < boltObjects.Count; i++)
        {
            GameObject b = boltObjects[i];
            if (b != null && b.activeInHierarchy && b.transform.IsChildOf(this.transform))
            {
                return true;
            }
        }
        return false;
    }

    public GameObject ActiveHoldBolt => activeHoldBolt;
    public float EffectiveScrewRotationSpeed =>
        screwRotationSpeed * (UpgradeManager.Instance != null ? UpgradeManager.Instance.GetScrewdriverSpeedMultiplier() : 1f);

    public Vector3 GetActiveBoltUnscrewDirection()
    {
        return activeHoldBolt != null ? GetBoltWorldUnscrewDirection(activeHoldBolt) : Vector3.up;
    }

    public Vector3 GetActiveBoltScrewdriverDirection(out float spinDirection)
    {
        spinDirection = 1f;
        if (activeHoldBolt == null) return Vector3.up;

        Vector3 axis = GetBoltWorldAxis(activeHoldBolt, GetScrewRotationAxis());
        Vector3 outward = GetBoltWorldUnscrewDirection(activeHoldBolt);
        // The screwdriver must be coaxial with the actual screw rotation.
        // Use the removal direction only to choose which end faces outward.
        if (Vector3.Dot(axis, outward) < -0.0001f) spinDirection = -1f;
        if (reverseScrewdriverFacing) spinDirection = -spinDirection;
        return axis * spinDirection;
    }

    private bool HasMatchingScrewdriver(GameObject bolt, bool logFailure)
    {
        ScrewTypeRequirement requirement = bolt != null ? bolt.GetComponent<ScrewTypeRequirement>() : null;
        ScrewdriverType required = requirement != null ? requirement.requiredType : defaultScrewType;

        if (WorkbenchToolController.Instance != null && WorkbenchToolController.Instance.HasPhysicalScrewdriver(required))
        {
            return true;
        }

        PlayerToolInventory inventory = PlayerToolInventory.Instance;
        bool matches = inventory != null && inventory.CanUseOn(itemController, required);
        if (!matches && logFailure)
        {
            ScrewdriverType physicalEquipped = WorkbenchToolController.Instance != null
                ? WorkbenchToolController.Instance.ActiveScrewdriverType
                : ScrewdriverType.None;
            ScrewdriverType equipped = physicalEquipped != ScrewdriverType.None
                ? physicalEquipped
                : (inventory != null ? inventory.EquippedType : ScrewdriverType.None);
            Debug.Log($"[Screwdriver] Cannot turn {bolt.name}. Required: {required.ToDisplayName()}; equipped: {equipped.ToDisplayName()}. Click the matching screwdriver on the workbench.", this);

            if (WorkbenchToolController.Instance != null)
            {
                string msg = equipped == ScrewdriverType.None
                    ? $"Requires {required.ToScrewdriverName()}"
                    : $"Wrong screwdriver! Requires {required.ToScrewdriverName()}";
                WorkbenchToolController.Instance.ShowFeedback(msg);
            }
        }
        return matches;
    }
    private void TryBeginBoltHold(GameObject bolt)
    {
        if (bolt == null || !bolt.transform.IsChildOf(this.transform))
            return;

        if (!HasMatchingScrewdriver(bolt, true))
        {
            OnScrewNotFit?.Invoke();
            return;
        }

        EnsureBoltTracked(bolt);

        if (!isReassemblingBolts)
        {
            if (boltProgress[bolt] >= 1f)
                return;
        }
        else
        {
            if (boltProgress[bolt] <= 0f)
            {
                Debug.Log("This bolt is already fully tightened!");
                return;
            }
        }

        activeHoldBolt = bolt;
        lastTurnStep = GetTurnStep(boltProgress[bolt]);
        OnBoltTurned?.Invoke();
        OnScrewFit?.Invoke();

        float displayProgress = isReassemblingBolts ? (1f - boltProgress[bolt]) : boltProgress[bolt];
        ShowProgressBar(bolt, displayProgress);
    }

    private void ProcessBoltHold()
    {
        if (activeHoldBolt == null || !activeHoldBolt.activeInHierarchy || !activeHoldBolt.transform.IsChildOf(this.transform))
        {
            StopHoldingBolt();
            return;
        }

        if (!HasMatchingScrewdriver(activeHoldBolt, true))
        {
            StopHoldingBolt();
            return;
        }
        ToolManager tm = FindFirstObjectByType<ToolManager>();
        if (tm != null && tm.isToolModeActive)
        {
            StopHoldingBolt();
            return;
        }

        if (!IsCursorStillOnBolt(activeHoldBolt))
        {
            StopHoldingBolt();
            return;
        }

        EnsureBoltTracked(activeHoldBolt);
        float speedMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetScrewdriverSpeedMultiplier() : 1f;
        float duration = Mathf.Max(0.05f, screwHoldDuration / Mathf.Max(0.1f, speedMult));
        float deltaProgress = Time.deltaTime / duration;
        float effectiveRotSpeed = screwRotationSpeed * speedMult;
        Vector3 worldUnscrewDir = GetBoltWorldUnscrewDirection(activeHoldBolt);
        Vector3 rotAxis = GetScrewRotationAxis();

        if (!isReassemblingBolts)
        {
            float prev = boltProgress[activeHoldBolt];
            float next = Mathf.Clamp01(prev + deltaProgress);
            float actualDelta = next - prev;
            boltProgress[activeHoldBolt] = next;
            boltClickCounts[activeHoldBolt] = Mathf.RoundToInt(next * Mathf.Max(1, clicksToRemove));

            activeHoldBolt.transform.position += worldUnscrewDir * (actualDelta * GetTotalUnscrewDistance());
            activeHoldBolt.transform.Rotate(rotAxis, effectiveRotSpeed * Time.deltaTime, Space.Self);

            int currentStep = GetTurnStep(next);
            if (currentStep != lastTurnStep && next < 1f)
            {
                lastTurnStep = currentStep;
                OnBoltTurned?.Invoke();
            }

            ShowProgressBar(activeHoldBolt, next);

            if (next >= 1f)
            {
                GameObject finishedBolt = activeHoldBolt;
                StopHoldingBolt();
                CompleteBoltRemoval(finishedBolt);
            }
        }
        else
        {
            float prev = boltProgress[activeHoldBolt];
            float next = Mathf.Clamp01(prev - deltaProgress);
            float actualDelta = prev - next;
            boltProgress[activeHoldBolt] = next;
            boltClickCounts[activeHoldBolt] = Mathf.RoundToInt(next * Mathf.Max(1, clicksToRemove));

            activeHoldBolt.transform.position -= worldUnscrewDir * (actualDelta * GetTotalUnscrewDistance());
            activeHoldBolt.transform.Rotate(rotAxis, -effectiveRotSpeed * Time.deltaTime, Space.Self);

            int currentStep = GetTurnStep(next);
            if (currentStep != lastTurnStep && next > 0f)
            {
                lastTurnStep = currentStep;
                OnBoltTurned?.Invoke();
            }

            ShowProgressBar(activeHoldBolt, 1f - next);

            if (next <= 0f)
            {
                GameObject finishedBolt = activeHoldBolt;
                StopHoldingBolt();
                CompleteBoltTightening(finishedBolt);
            }
        }
    }

    private void CompleteBoltRemoval(GameObject bolt)
    {
        boltProgress[bolt] = 1f;
        boltClickCounts[bolt] = clicksToRemove;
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

        ReassemblyController reassembly = GetComponent<ReassemblyController>();
        if (reassembly != null)
        {
            reassembly.ReleaseBoltSlot(bolt);
        }

        if (remainingParts <= 0)
        {
            if (!HasAnyAttachedBolt())
            {
                isReassemblingBolts = false;
            }
            if (accessCoverMesh != null)
            {
                isBackPanelReadyToRemove = true;
                Debug.Log("All bolts removed! Click the Back Panel to remove it.");
            }
        }

        if (stateManager != null)
        {
            stateManager.EvaluateOverallItemState();
        }
    }

    private void CompleteBoltTightening(GameObject bolt)
    {
        boltProgress[bolt] = 0f;
        boltClickCounts[bolt] = 0;

        if (boltOriginals.TryGetValue(bolt, out BoltData data))
        {
            bolt.transform.localPosition = data.localPos;
            bolt.transform.localRotation = data.localRot;
        }

        OnBoltTurned?.Invoke();
        OnBoltTightened?.Invoke();
        remainingParts++;
        int boltsLeftToTighten = Mathf.Max(0, totalBolts - remainingParts);
        Debug.Log($"Bolt tightened! ({remainingParts}/{totalBolts} bolts secured, {boltsLeftToTighten} remaining).");

        if (remainingParts >= totalBolts)
        {
            isReassemblingBolts = false;
            OnAllBoltsTightened?.Invoke();
            ReassemblyController reassembly = GetComponent<ReassemblyController>();
            if (reassembly != null)
            {
                reassembly.HideAllBoltGhosts();
            }
        }

        if (stateManager != null)
        {
            stateManager.EvaluateOverallItemState();
        }
    }

    private void EnsureBoltTracked(GameObject bolt)
    {
        if (!boltProgress.ContainsKey(bolt))
        {
            boltProgress[bolt] = isReassemblingBolts ? 1f : 0f;
        }
        if (!boltClickCounts.ContainsKey(bolt))
        {
            boltClickCounts[bolt] = isReassemblingBolts ? clicksToRemove : 0;
        }
        if (!boltOriginals.ContainsKey(bolt))
        {
            boltOriginals[bolt] = new BoltData
            {
                parent = bolt.transform.parent,
                localPos = bolt.transform.localPosition,
                localRot = bolt.transform.localRotation
            };
        }
    }

    private Vector3 GetBoltWorldUnscrewDirection(GameObject bolt)
    {
        return GetBoltWorldAxis(bolt, GetUnscrewDirection());
    }

    private Vector3 GetBoltWorldAxis(GameObject bolt, Vector3 boltLocalAxis)
    {
        Quaternion baseLocalRot = boltOriginals.TryGetValue(bolt, out BoltData data) ? data.localRot : bolt.transform.localRotation;
        Vector3 localDir = baseLocalRot * boltLocalAxis;
        if (bolt.transform.parent != null)
        {
            return bolt.transform.parent.TransformDirection(localDir);
        }
        return localDir;
    }

    private bool IsCursorStillOnBolt(GameObject bolt)
    {
        if (Camera.main == null || bolt == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.gameObject == bolt || hit.collider.transform.IsChildOf(bolt.transform))
                return true;
        }
        Vector3 screenPos = Camera.main.WorldToScreenPoint(bolt.transform.position);
        if (screenPos.z > 0f)
        {
            float screenDist = Vector2.Distance(Input.mousePosition, new Vector2(screenPos.x, screenPos.y));
            if (screenDist <= 65f)
                return true;
        }
        return false;
    }

    private int GetTurnStep(float progress)
    {
        int steps = Mathf.Max(1, clicksToRemove);
        return Mathf.FloorToInt(Mathf.Clamp01(progress) * steps);
    }

    private void StopHoldingBolt()
    {
        activeHoldBolt = null;
        lastTurnStep = -1;
        HideProgressBar();
    }

    private void EnsureProgressBarUI()
    {
        if (progressCanvas != null) return;

        GameObject canvasObj = new GameObject("ScrewProgressBarCanvas");
        progressCanvas = canvasObj.AddComponent<Canvas>();
        progressCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        progressCanvas.sortingOrder = 200;

        CanvasGroup cg = canvasObj.AddComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;

        GameObject rootObj = new GameObject("ScrewProgressBar");
        rootObj.transform.SetParent(canvasObj.transform, false);
        progressBarRoot = rootObj.AddComponent<RectTransform>();
        progressBarRoot.sizeDelta = progressBarSize;
        progressBarBackImage = rootObj.AddComponent<Image>();
        progressBarBackImage.color = progressBarBackColor;
        progressBarBackImage.raycastTarget = false;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(rootObj.transform, false);
        progressBarFill = fillObj.AddComponent<RectTransform>();
        progressBarFill.anchorMin = new Vector2(0f, 0f);
        progressBarFill.anchorMax = new Vector2(0f, 1f);
        progressBarFill.offsetMin = new Vector2(2f, 2f);
        progressBarFill.offsetMax = new Vector2(-2f, -2f);
        progressBarFillImage = fillObj.AddComponent<Image>();
        progressBarFillImage.color = progressBarFillColor;
        progressBarFillImage.raycastTarget = false;

        progressBarRoot.gameObject.SetActive(false);
    }

    private void ShowProgressBar(GameObject bolt, float normalizedProgress)
    {
        EnsureProgressBarUI();
        if (progressBarRoot == null) return;

        progressBarRoot.sizeDelta = progressBarSize;
        if (progressBarBackImage != null) progressBarBackImage.color = progressBarBackColor;
        if (progressBarFillImage != null) progressBarFillImage.color = progressBarFillColor;

        float clamped = Mathf.Clamp01(normalizedProgress);
        progressBarFill.anchorMin = new Vector2(0f, 0f);
        progressBarFill.anchorMax = new Vector2(clamped, 1f);
        progressBarFill.offsetMin = new Vector2(2f, 2f);
        progressBarFill.offsetMax = new Vector2(-2f, -2f);

        if (!progressBarRoot.gameObject.activeSelf)
        {
            progressBarRoot.gameObject.SetActive(true);
        }
        UpdateProgressBarPosition(bolt);
    }

    private void UpdateProgressBarPosition(GameObject bolt)
    {
        if (bolt == null || progressBarRoot == null || Camera.main == null) return;
        Vector3 screenPos = Camera.main.WorldToScreenPoint(bolt.transform.position);
        if (screenPos.z < 0f)
        {
            progressBarRoot.gameObject.SetActive(false);
            return;
        }
        progressBarRoot.position = new Vector3(
            screenPos.x + progressBarScreenOffset.x,
            screenPos.y + progressBarScreenOffset.y,
            0f
        );
    }

    private void HideProgressBar()
    {
        if (progressBarRoot != null && progressBarRoot.gameObject.activeSelf)
        {
            progressBarRoot.gameObject.SetActive(false);
        }
    }

    private void ExtractBackPanel()
    {
        isBackPanelReadyToRemove = false;
        hasCoverBeenDetached = true;
        lastPanelExtractFrame = Time.frameCount;
        Vector3 panelPos = accessCoverMesh != null ? accessCoverMesh.transform.position : transform.position;
        OnPanelExtracted?.Invoke(panelPos);

        ReassemblyController reassembly = GetComponent<ReassemblyController>();
        if (reassembly != null)
        {
            reassembly.OnBackPanelRemoved();
        }

        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null && accessCoverMesh != null)
        {
            isPanelFlying = true;
            accessCoverMesh.transform.SetParent(null);
            StartCoroutine(FlyPanelToTable(accessCoverMesh, holders));
        }
        else if (accessCoverMesh != null)
        {
            isPanelFlying = false;
            accessCoverMesh.SetActive(false); 
            if (stateManager != null) stateManager.EvaluateOverallItemState();
        }
        else
        {
            isPanelFlying = false;
        }
    }

    private IEnumerator FlyPanelToTable(GameObject panel, WorkbenchPartHolders holders)
    {
        Vector3 startPos = panel.transform.position;
        Quaternion startRot = panel.transform.rotation;
        bool isCustomer = itemController == null || itemController.isCustomerItem;
        Vector3 targetPos = holders.GetBackPanelPosition(isCustomer);
        Quaternion targetRot = holders.GetBackPanelRotation(isCustomer) * Quaternion.Euler(coverRotationOffset);
        Collider[] cols = panel.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in cols) if (c != null) c.enabled = false;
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
        foreach (Collider c in cols) if (c != null) c.enabled = true;
        isPanelFlying = false;
        if (cols.Length == 0 && panel.GetComponent<Collider>() == null)
        {
            panel.AddComponent<BoxCollider>();
        }
        if (stateManager != null)
        {
            stateManager.EvaluateOverallItemState();
            Debug.Log("Back Panel removed! Internal components and cover reassembly are now accessible.");
        }
    }

    private IEnumerator FlyBoltToTray(GameObject bolt, WorkbenchPartHolders holders)
    {
        Vector3 startPos = bolt.transform.position;
        Quaternion startRot = bolt.transform.rotation;
        Vector3 targetPos = holders.GetRandomScrewPosition(boltTag, bolt);
        Quaternion targetRot = holders.GetRandomScrewRotation() * Quaternion.Euler(boltRotationOffset);
        Collider[] cols = bolt.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in cols) if (c != null) c.enabled = false;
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
        foreach (Collider c in cols) if (c != null) c.enabled = true;
        OnBoltLandedInTray?.Invoke(targetPos);
    }

    public void PrepareBoltForReassembly(GameObject bolt)
    {
        isReassemblingBolts = true;
        boltPlacedFrame = Time.frameCount;
        boltClickCounts[bolt] = clicksToRemove;
        boltProgress[bolt] = 1f;

        if (bolt != null)
        {
            if (boltObjects != null && !boltObjects.Contains(bolt))
            {
                boltObjects.Add(bolt);
            }
            Vector3 worldUnscrewOffset = bolt.transform.TransformDirection(GetUnscrewDirection()) * GetTotalUnscrewDistance();
            Vector3 tightenedWorldPos = bolt.transform.position - worldUnscrewOffset;
            Vector3 tightenedLocalPos = bolt.transform.parent != null
                ? bolt.transform.parent.InverseTransformPoint(tightenedWorldPos)
                : tightenedWorldPos;

            boltOriginals[bolt] = new BoltData
            {
                parent = bolt.transform.parent,
                localPos = tightenedLocalPos,
                localRot = bolt.transform.localRotation
            };
        }

        Debug.Log($"[Disassembly] {bolt.name} loosely placed! Hold Left-Click for {screwHoldDuration:F1}s to tighten it down.");
    }

    public void MarkBackPanelReattached()
    {
        hasCoverBeenDetached = false;
        isBackPanelReadyToRemove = remainingParts <= 0 && !isReassemblingBolts && !HasAnyAttachedBolt();
    }

    public void BeginBoltReassembly() { }

    public void SweepDetachedParts()
    {
        StopHoldingBolt();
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
