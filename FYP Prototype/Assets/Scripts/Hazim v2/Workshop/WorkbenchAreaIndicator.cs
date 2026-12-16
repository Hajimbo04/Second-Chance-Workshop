using UnityEngine;

public class WorkbenchAreaIndicator : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("References (Auto-found if null)")]
    public WorkshopViewManager viewManager;
    [Tooltip("Optional child renderers to tint/toggle. Auto-collected from this object and its children if empty.")]
    public Renderer[] indicatorRenderers;

    [Header("Motion Animation")]
    [Tooltip("Vertical bob height in meters.")]
    public float bobAmplitude = 0.035f;
    [Tooltip("Vertical bob cycles per second (radians/sec).")]
    public float bobSpeed = 2.2f;
    [Tooltip("Degrees per second to rotate around each axis.")]
    public Vector3 rotationSpeed = new Vector3(0f, 35f, 0f);
    [Tooltip("Scale pulse percentage (e.g. 0.06 = +/- 6%).")]
    [Range(0f, 0.4f)] public float pulseAmplitude = 0.06f;
    [Tooltip("Pulse speed when player is outside the workbench zone.")]
    public float idlePulseSpeed = 2.5f;
    [Tooltip("Pulse speed when player is standing inside the workbench zone.")]
    public float activePulseSpeed = 5.0f;

    [Header("Color & Glow (Optional)")]
    [Tooltip("Apply idle/active tint & emission via MaterialPropertyBlock.")]
    public bool applyColorTint = true;
    public Color idleColor = new Color(0.3608f, 1f, 0.5412f, 0.85f);
    public Color inZoneColor = new Color(0.3f, 0.94f, 1f, 1f);
    [Min(0f)] public float idleEmissionIntensity = 0.4f;
    [Min(0f)] public float inZoneEmissionIntensity = 1.1f;

    [Header("Visibility")]
    [Tooltip("Hide the indicator while in Workbench View, Computer View, or camera transitions.")]
    public bool hideInCloseupViews = true;

    private Vector3 initialLocalPosition;
    private Vector3 initialLocalScale;
    private MaterialPropertyBlock propBlock;
    private float pulsePhase = 0f;
    private bool currentlyVisible = true;

    private void Awake()
    {
        initialLocalPosition = transform.localPosition;
        initialLocalScale = transform.localScale;
        propBlock = new MaterialPropertyBlock();

        if (indicatorRenderers == null || indicatorRenderers.Length == 0)
        {
            indicatorRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }

    private void Start()
    {
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }
    }

    private void Update()
    {
        if (viewManager == null)
        {
            viewManager = FindFirstObjectByType<WorkshopViewManager>();
        }

        bool shouldHide = hideInCloseupViews && viewManager != null &&
                          (viewManager.IsInWorkshopMode || viewManager.IsInComputerMode || viewManager.IsTransitioning);

        SetVisible(!shouldHide);
        if (shouldHide) return;

        bool playerInZone = viewManager != null && viewManager.isPlayerInWorkbenchZone;
        float dt = Time.deltaTime;

        if (rotationSpeed.sqrMagnitude > 0.0001f)
        {
            transform.Rotate(rotationSpeed * dt, Space.Self);
        }

        float bobOffset = bobAmplitude > 0f ? Mathf.Sin(Time.time * bobSpeed) * bobAmplitude : 0f;
        transform.localPosition = initialLocalPosition + new Vector3(0f, bobOffset, 0f);

        float currentPulseSpeed = playerInZone ? activePulseSpeed : idlePulseSpeed;
        pulsePhase += dt * currentPulseSpeed;
        float pulseWave = Mathf.Sin(pulsePhase);
        float scaleFactor = 1f + (pulseWave * pulseAmplitude);
        transform.localScale = initialLocalScale * scaleFactor;

        if (applyColorTint && indicatorRenderers != null && indicatorRenderers.Length > 0)
        {
            Color targetColor = playerInZone ? inZoneColor : idleColor;
            float baseEmission = playerInZone ? inZoneEmissionIntensity : idleEmissionIntensity;
            float emissionPulse = baseEmission * (0.85f + 0.15f * pulseWave);

            for (int i = 0; i < indicatorRenderers.Length; i++)
            {
                Renderer r = indicatorRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, targetColor);
                propBlock.SetColor(ColorId, targetColor);
                propBlock.SetColor(EmissionColorId, targetColor * emissionPulse);
                r.SetPropertyBlock(propBlock);
            }
        }
    }

    private void SetVisible(bool visible)
    {
        if (currentlyVisible == visible) return;
        currentlyVisible = visible;

        if (indicatorRenderers == null) return;
        for (int i = 0; i < indicatorRenderers.Length; i++)
        {
            if (indicatorRenderers[i] != null)
            {
                indicatorRenderers[i].enabled = visible;
            }
        }
    }
}
