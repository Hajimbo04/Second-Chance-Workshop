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

    [Header("Disassembly & Reassembly Settings")]
    public string boltTag = "Bolt";
    public int clicksToRemove = 3;
    [Tooltip("How far the bolt moves out/in per click unit (total travel = movePerClick * clicksToRemove).")]
    public float movePerClick = 0.05f;
    [Tooltip("Direction the bolt travels when unscrewing, in the BOLT's local space (e.g. 0,1,0 = local Y; 0,0,-1 = local -Z). Screwing back in uses the opposite direction.")]
    public Vector3 unscrewDirection = Vector3.up;

    [Header("Screw Hold & Rotation Settings (Feature 20)")]
    [Tooltip("How long (in seconds) the player must hold Left-Click to screw or unscrew a bolt.")]
    public float screwHoldDuration = 2f;
    [Tooltip("Axis in the bolt's local space to rotate around while holding Left-Click (e.g. 0,1,0 = local Y; 0,0,1 = local Z).")]
    public Vector3 screwRotationAxis = Vector3.up;
    [Tooltip("Rotation speed (degrees per second) while holding Left-Click on a bolt.")]
    public float screwRotationSpeed = 720f;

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
    public event Action<Vector3> OnBoltLandedInTray;
    public event Action<Vector3> OnPanelExtracted;
    /// <summary>Read-only: true while Left-Click is held on a bolt (screwing or unscrewing). Used by DisassemblyAudioBridge.</summary>
    public bool IsHoldingBolt => activeHoldBolt != null;
    /// <summary>Read-only: world position of the bolt currently being held (falls back to the item position).</summary>
    public Vector3 ActiveBoltPosition => activeHoldBolt != null ? activeHoldBolt.transform.position : transform.position;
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

    // Hold state & runtime UI progress bar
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
    }

    private void OnDestroy()
    {
        SweepDetachedParts();
        if (progressCanvas != null)
        {
            Destroy(progressCanvas.gameObject);
        }
    }

    private void HandleMouseDownRaycast()
    {
        if (Camera.main == null) return;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.CompareTag(boltTag))
            {
                if (Time.frameCount == boltPlacedFrame) return;
                TryBeginBoltHold(hit.collider.gameObject);
            }
            else if (accessCoverMesh != null && hit.collider.gameObject == accessCoverMesh && isBackPanelReadyToRemove)
            {
                ExtractBackPanel();
            }
        }
    }

    private void TryBeginBoltHold(GameObject bolt)
    {
        if (bolt == null || !bolt.transform.IsChildOf(this.transform))
            return;

        EnsureBoltTracked(bolt);

        if (!isReassemblingBolts)
        {
            if (stateManager != null && stateManager.currentState != ItemState.Disassembly && stateManager.currentState != ItemState.Inspection)
                return;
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

        if (!IsCursorStillOnBolt(activeHoldBolt))
        {
            StopHoldingBolt();
            return;
        }

        EnsureBoltTracked(activeHoldBolt);
        float duration = Mathf.Max(0.05f, screwHoldDuration);
        float deltaProgress = Time.deltaTime / duration;
        Vector3 worldUnscrewDir = GetBoltWorldUnscrewDirection(activeHoldBolt);
        Vector3 rotAxis = GetScrewRotationAxis();

        if (!isReassemblingBolts)
        {
            if (stateManager != null && stateManager.currentState != ItemState.Disassembly && stateManager.currentState != ItemState.Inspection)
            {
                StopHoldingBolt();
                return;
            }

            float prev = boltProgress[activeHoldBolt];
            float next = Mathf.Clamp01(prev + deltaProgress);
            float actualDelta = next - prev;
            boltProgress[activeHoldBolt] = next;
            boltClickCounts[activeHoldBolt] = Mathf.RoundToInt(next * Mathf.Max(1, clicksToRemove));

            activeHoldBolt.transform.position += worldUnscrewDir * (actualDelta * GetTotalUnscrewDistance());
            activeHoldBolt.transform.Rotate(rotAxis, screwRotationSpeed * Time.deltaTime, Space.Self);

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
            activeHoldBolt.transform.Rotate(rotAxis, -screwRotationSpeed * Time.deltaTime, Space.Self);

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

        if (remainingParts <= 0)
        {
            if (accessCoverMesh != null)
            {
                isBackPanelReadyToRemove = true;
                Debug.Log("All bolts removed! Click the Back Panel to remove it.");
            }
            else
            {
                if (stateManager != null)
                {
                    stateManager.ChangeState(ItemState.InternalRepair);
                    Debug.Log("All bolts removed! Phase updated to InternalRepair.");
                }
            }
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
        remainingParts++;
        int boltsLeftToTighten = Mathf.Max(0, totalBolts - remainingParts);
        Debug.Log($"Bolt tightened! ({remainingParts}/{totalBolts} bolts secured, {boltsLeftToTighten} remaining).");

        if (remainingParts >= totalBolts)
        {
            isReassemblingBolts = false;
            PartInstallationController installCtrl = GetComponent<PartInstallationController>();
            SurfaceCleaning cleanCtrl = GetComponent<SurfaceCleaning>();
            SurfacePainting paintCtrl = GetComponent<SurfacePainting>();
            SaveManager saveMgr = FindFirstObjectByType<SaveManager>();
            bool isPartInstalled = (installCtrl == null || installCtrl.AreAllPartsInstalled());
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
                    stateManager.ChangeState(ItemState.Disassembly);
                    Debug.Log("Bolts screwed back in before internal repair was finished. State reset to Disassembly so you can unscrew them again anytime!");
                }
            }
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
        Quaternion baseLocalRot = boltOriginals.TryGetValue(bolt, out BoltData data) ? data.localRot : bolt.transform.localRotation;
        Vector3 localDir = baseLocalRot * GetUnscrewDirection();
        if (bolt.transform.parent != null)
        {
            return bolt.transform.parent.TransformDirection(localDir);
        }
        return localDir;
    }

    private bool IsCursorStillOnBolt(GameObject bolt)
    {
        if (Camera.main == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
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
        Vector3 panelPos = accessCoverMesh != null ? accessCoverMesh.transform.position : transform.position;
        OnPanelExtracted?.Invoke(panelPos);

        WorkbenchPartHolders holders = FindFirstObjectByType<WorkbenchPartHolders>();
        if (holders != null && accessCoverMesh != null)
        {
            accessCoverMesh.transform.SetParent(null);
            StartCoroutine(FlyPanelToTable(accessCoverMesh, holders));
        }
        else if (accessCoverMesh != null)
        {
            accessCoverMesh.SetActive(false); 
            if (stateManager != null) stateManager.ChangeState(ItemState.InternalRepair);
        }
    }

    private IEnumerator FlyPanelToTable(GameObject panel, WorkbenchPartHolders holders)
    {
        Vector3 startPos = panel.transform.position;
        Quaternion startRot = panel.transform.rotation;
        bool isCustomer = itemController == null || itemController.isCustomerItem;
        Vector3 targetPos = holders.GetBackPanelPosition(isCustomer);
        Quaternion targetRot = holders.GetBackPanelRotation(isCustomer) * Quaternion.Euler(coverRotationOffset);
        Collider col = panel.GetComponent<Collider>();
        if (col != null) col.enabled = false;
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
        if (col != null) col.enabled = true;
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.InternalRepair);
            Debug.Log("Back Panel removed! Phase updated to InternalRepair.");
        }
    }

    private IEnumerator FlyBoltToTray(GameObject bolt, WorkbenchPartHolders holders)
    {
        Vector3 startPos = bolt.transform.position;
        Quaternion startRot = bolt.transform.rotation;
        Vector3 targetPos = holders.GetRandomScrewPosition(boltTag, bolt);
        Quaternion targetRot = holders.GetRandomScrewRotation() * Quaternion.Euler(boltRotationOffset);
        Collider col = bolt.GetComponent<Collider>();
        if (col != null) col.enabled = false;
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
        if (col != null) col.enabled = true;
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
