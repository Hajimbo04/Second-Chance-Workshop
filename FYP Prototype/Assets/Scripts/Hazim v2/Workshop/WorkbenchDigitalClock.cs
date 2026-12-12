using UnityEngine;
using TMPro;

/// <summary>
/// 3D Digital Clock prop for the Workbench.
/// Displays the live shift countdown timer (MM:SS) on a world-space TextMeshPro display,
/// reacting to low-time warnings and time penalties in sync with ShiftTimerManager.
/// Can be placed manually in a scene (with custom mesh/TMP_Text) or auto-built procedurally.
/// </summary>
public class WorkbenchDigitalClock : MonoBehaviour
{
    [Header("Display References (Auto-built if empty)")]
    [Tooltip("World-space TMP_Text displaying MM:SS on the clock face.")]
    public TMP_Text timeDisplayText;
    [Tooltip("Optional secondary world-space TMP_Text displaying the current day (e.g. 'DAY 2').")]
    public TMP_Text dayLabelText;
    [Tooltip("Optional emissive/LED screen backing Renderer whose accent border tints on low time.")]
    public Renderer ledAccentRenderer;

    [Header("Procedural 3D Clock Builder")]
    [Tooltip("If true and no TMP_Text is assigned, builds a stylized low-poly 3D digital desk clock casing & world-space TMP readout.")]
    public bool buildProceduralClockIfEmpty = true;
    public TMP_FontAsset optionalFont;

    [Header("LED Display Colors")]
    public Color normalLedColor = new Color(0.3608f, 1f, 0.5412f, 1f);     // #5CFF8A
    public Color warningLedColor = new Color(1f, 0.25f, 0.28f, 1f);        // #FF4047
    public Color penaltyFlashColor = new Color(1f, 0.15f, 0.15f, 1f);
    public float pulseSpeed = 4f;
    public float penaltyFlashDuration = 1f;

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;

    private float penaltyFlashTimer = 0f;
    private bool isSubscribed = false;
    private Material runtimeAccentMat;

    private void Awake()
    {
        if (timeDisplayText == null)
        {
            timeDisplayText = GetComponentInChildren<TMP_Text>(true);
        }

        if (timeDisplayText == null && buildProceduralClockIfEmpty)
        {
            BuildProceduralClockVisuals();
        }
    }

    private void Start()
    {
        ResolveManager();
        RefreshAll();
    }

    private void OnEnable()
    {
        ShiftTimerManager.OnTimeUpdated += HandleTimeUpdated;
        ShiftTimerManager.OnShiftStarted += HandleShiftStarted;
        ShiftTimerManager.OnTimePenaltyApplied += HandleTimePenaltyApplied;
        isSubscribed = true;
    }

    private void OnDisable()
    {
        if (isSubscribed)
        {
            ShiftTimerManager.OnTimeUpdated -= HandleTimeUpdated;
            ShiftTimerManager.OnShiftStarted -= HandleShiftStarted;
            ShiftTimerManager.OnTimePenaltyApplied -= HandleTimePenaltyApplied;
            isSubscribed = false;
        }
    }

    private void OnDestroy()
    {
        if (runtimeAccentMat != null)
        {
            Destroy(runtimeAccentMat);
        }
    }

    private void Update()
    {
        if (timerManager == null) ResolveManager();
        if (timerManager != null)
        {
            UpdateDisplay(timerManager.TimeRemaining, timerManager.TotalDuration);
        }
    }

    private void ResolveManager()
    {
        if (timerManager == null)
        {
            timerManager = ShiftTimerManager.Instance != null
                ? ShiftTimerManager.Instance
                : FindFirstObjectByType<ShiftTimerManager>();
        }
    }

    private void HandleShiftStarted(ShiftTimerManager.DayConfig config)
    {
        UpdateDayLabel();
        if (timerManager != null)
        {
            UpdateDisplay(timerManager.TimeRemaining, timerManager.TotalDuration);
        }
    }

    private void HandleTimeUpdated(float remaining, float total)
    {
        UpdateDisplay(remaining, total);
    }

    private void HandleTimePenaltyApplied(float seconds)
    {
        penaltyFlashTimer = penaltyFlashDuration;
    }

    public void RefreshAll()
    {
        UpdateDayLabel();
        if (timerManager != null)
        {
            UpdateDisplay(timerManager.TimeRemaining, timerManager.TotalDuration);
        }
        else if (timeDisplayText != null)
        {
            timeDisplayText.text = "00:00";
            timeDisplayText.color = normalLedColor;
        }
    }

    private void UpdateDayLabel()
    {
        if (dayLabelText == null) return;
        int dayNum = (timerManager != null && timerManager.CurrentConfig != null)
            ? timerManager.CurrentConfig.dayNumber
            : 1;
        dayLabelText.text = $"SHIFT · DAY {dayNum}";
    }

    private void UpdateDisplay(float remaining, float total)
    {
        if (timeDisplayText == null) return;

        float clamped = Mathf.Max(0f, remaining);
        int minutes = Mathf.FloorToInt(clamped / 60f);
        int seconds = Mathf.FloorToInt(clamped % 60f);

        timeDisplayText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

        Color activeColor = normalLedColor;
        if (timerManager != null && timerManager.CurrentState != ShiftTimerManager.ShiftState.NotStarted)
        {
            if (penaltyFlashTimer > 0f)
            {
                penaltyFlashTimer -= Time.deltaTime;
                activeColor = penaltyFlashColor;
            }
            else if (timerManager.IsLowTime && clamped > 0f)
            {
                float sine = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
                activeColor = Color.Lerp(normalLedColor, warningLedColor, sine);
            }
        }

        timeDisplayText.color = activeColor;
        if (runtimeAccentMat != null)
        {
            runtimeAccentMat.color = activeColor;
            if (runtimeAccentMat.HasProperty("_EmissionColor"))
            {
                runtimeAccentMat.SetColor("_EmissionColor", activeColor * 1.4f);
            }
        }
    }

    /// <summary>
    /// Builds a clean stylized low-poly 3D digital desk clock (angled body, screen face,
    /// phosphor LED accent strip, and world-space TextMeshPro timer readout).
    /// No colliders are added so the prop never blocks raycasts or item placement.
    /// </summary>
    public void BuildProceduralClockVisuals()
    {
        if (transform.Find("ClockBody") != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Material casingMat = new Material(litShader) { color = new Color(0.11f, 0.13f, 0.14f, 1f) };
        Material screenMat = new Material(litShader) { color = new Color(0.025f, 0.06f, 0.035f, 1f) };
        runtimeAccentMat = new Material(litShader) { color = normalLedColor };
        if (runtimeAccentMat.HasProperty("_EmissionColor"))
        {
            runtimeAccentMat.EnableKeyword("_EMISSION");
            runtimeAccentMat.SetColor("_EmissionColor", normalLedColor * 1.4f);
        }

        // Angled clock face pivot so the display tilts gently toward the overhead Workbench Camera
        GameObject bodyPivot = new GameObject("ClockBody");
        bodyPivot.transform.SetParent(transform, false);
        bodyPivot.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        bodyPivot.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);

        // Main matte housing
        GameObject housing = CreateNoColliderPrimitive(PrimitiveType.Cube, "Housing", bodyPivot.transform);
        housing.transform.localPosition = Vector3.zero;
        housing.transform.localScale = new Vector3(0.22f, 0.095f, 0.07f);
        housing.GetComponent<Renderer>().sharedMaterial = casingMat;

        // Recessed dark LED screen backing
        GameObject screen = CreateNoColliderPrimitive(PrimitiveType.Cube, "ScreenBacking", bodyPivot.transform);
        screen.transform.localPosition = new Vector3(0f, 0f, -0.033f);
        screen.transform.localScale = new Vector3(0.195f, 0.072f, 0.008f);
        screen.GetComponent<Renderer>().sharedMaterial = screenMat;

        // Thin glowing accent bar along top edge of screen
        GameObject accentBar = CreateNoColliderPrimitive(PrimitiveType.Cube, "LedAccentBar", bodyPivot.transform);
        accentBar.transform.localPosition = new Vector3(0f, 0.038f, -0.036f);
        accentBar.transform.localScale = new Vector3(0.195f, 0.005f, 0.006f);
        ledAccentRenderer = accentBar.GetComponent<Renderer>();
        ledAccentRenderer.sharedMaterial = runtimeAccentMat;

        // Base stand foot
        GameObject baseFoot = CreateNoColliderPrimitive(PrimitiveType.Cube, "BaseFoot", transform);
        baseFoot.transform.localPosition = new Vector3(0f, 0.006f, 0.008f);
        baseFoot.transform.localScale = new Vector3(0.20f, 0.012f, 0.08f);
        baseFoot.GetComponent<Renderer>().sharedMaterial = casingMat;

        // Resolve font (reuse scene TMP font if available)
        TMP_FontAsset font = optionalFont;
        if (font == null)
        {
            TMP_Text existingTmp = FindFirstObjectByType<TMP_Text>();
            if (existingTmp != null) font = existingTmp.font;
        }

        // World-space day subtitle
        GameObject dayObj = new GameObject("DayLabel");
        dayObj.transform.SetParent(bodyPivot.transform, false);
        dayObj.transform.localPosition = new Vector3(0f, 0.022f, -0.039f);
        dayObj.transform.localRotation = Quaternion.identity;
        TextMeshPro dayTmp = dayObj.AddComponent<TextMeshPro>();
        if (font != null) dayTmp.font = font;
        dayTmp.text = "SHIFT · DAY 1";
        dayTmp.fontSize = 0.14f;
        dayTmp.fontStyle = FontStyles.Bold;
        dayTmp.alignment = TextAlignmentOptions.Center;
        dayTmp.color = new Color(0.66f, 0.83f, 0.71f, 0.9f);
        dayTmp.rectTransform.sizeDelta = new Vector2(0.19f, 0.02f);
        dayLabelText = dayTmp;

        // World-space digital countdown readout (MM:SS)
        GameObject timeObj = new GameObject("TimerDisplay");
        timeObj.transform.SetParent(bodyPivot.transform, false);
        timeObj.transform.localPosition = new Vector3(0f, -0.007f, -0.039f);
        timeObj.transform.localRotation = Quaternion.identity;
        TextMeshPro timeTmp = timeObj.AddComponent<TextMeshPro>();
        if (font != null) timeTmp.font = font;
        timeTmp.text = "03:00";
        timeTmp.fontSize = 0.42f;
        timeTmp.fontStyle = FontStyles.Bold;
        timeTmp.alignment = TextAlignmentOptions.Center;
        timeTmp.color = normalLedColor;
        timeTmp.rectTransform.sizeDelta = new Vector2(0.19f, 0.055f);
        timeDisplayText = timeTmp;
    }

    private static GameObject CreateNoColliderPrimitive(PrimitiveType type, string name, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        return go;
    }

    /// <summary>
    /// Ensures a WorkbenchDigitalClock exists on the workbench surface in view of the Workbench Camera.
    /// If one already exists in the scene (e.g. hand-placed in the Editor), returns it without moving it.
    /// </summary>
    public static WorkbenchDigitalClock EnsureClockOnWorkbench(WorkshopViewManager viewManager)
    {
        WorkbenchDigitalClock existing = FindFirstObjectByType<WorkbenchDigitalClock>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
            return existing;
        }

        // Locate the workbench drop zone or Workbench Table to anchor the clock cleanly on the tabletop
        WorkshopDropZone workbenchZone = null;
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (zone != null && zone.isWorkbenchZone)
            {
                workbenchZone = zone;
                break;
            }
        }

        Transform anchor = null;
        Vector3 worldPos;
        Quaternion worldRot;

        if (workbenchZone != null)
        {
            anchor = workbenchZone.dropPoint != null ? workbenchZone.dropPoint : workbenchZone.transform;
            // Place cleanly toward the back-left edge of the workbench tabletop, clear of repair items & right-side screwdrivers
            Vector3 right = anchor.right;
            Vector3 forward = anchor.forward;
            worldPos = anchor.position + (-right * 0.58f) + (forward * 0.25f);
            worldRot = anchor.rotation * Quaternion.Euler(0f, 16f, 0f);
        }
        else if (viewManager != null && viewManager.workbenchCamera != null)
        {
            Transform camT = viewManager.workbenchCamera.transform;
            worldPos = camT.position + camT.forward * 1.15f - camT.right * 0.45f + camT.up * 0.22f;
            worldRot = Quaternion.LookRotation(camT.forward, Vector3.up);
        }
        else
        {
            return null;
        }

        // Aim the clock face horizontally toward the Workbench Camera so it is crisp in Workbench View
        if (viewManager != null && viewManager.workbenchCamera != null)
        {
            Vector3 toCam = viewManager.workbenchCamera.transform.position - worldPos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.001f)
            {
                // Local -Z is the front of the procedural clock face
                worldRot = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }
        }

        GameObject clockObj = new GameObject("WorkbenchDigitalClock");
        clockObj.transform.position = worldPos;
        clockObj.transform.rotation = worldRot;
        if (anchor != null && anchor.parent != null)
        {
            clockObj.transform.SetParent(anchor.parent, true);
        }

        WorkbenchDigitalClock clock = clockObj.AddComponent<WorkbenchDigitalClock>();
        return clock;
    }
}
