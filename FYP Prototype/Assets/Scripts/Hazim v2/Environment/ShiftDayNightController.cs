using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class ShiftDayNightController : MonoBehaviour
{
    [Header("Shift Timer")]
    public ShiftTimerManager timerManager;
    [Tooltip("Percent of the shift spent between sunrise and sunset. Remaining percent is night.")]
    [Range(0f, 100f)] public float dayPercentage = 70f;
    public float NightPercentage => 100f - dayPercentage;
    [Range(0f, 1f)] public float CurrentShiftProgress;
    public bool IsDaytime { get; private set; }

    [Header("Sun And Moon (Directional Lights)")]
    public Light sunLight;
    public Light moonLight;
    [Tooltip("World compass direction of the sun's path.")]
    [Range(0f, 360f)] public float orbitYaw = 170f;
    [Min(0f)] public float sunIntensity = 1.2f;
    [Min(0f)] public float moonIntensity = 0.15f;
    public Color sunDayColor = new Color(1f, 0.95f, 0.85f);
    public Color sunHorizonColor = new Color(1f, 0.45f, 0.2f);
    public Color moonColor = new Color(0.55f, 0.68f, 1f);
    [Tooltip("Strength of the light below which it is disabled to avoid unnecessary rendering.")]
    [Min(0f)] public float lightDisableThreshold = 0.001f;

    [Header("Night Visibility")]
    [Tooltip("Brightens moonlight, ambient lighting, reflections and sky at night. 1 restores the original lighting.")]
    [Range(1f, 5f)] public float nightVisibilityMultiplier = 3f;

    [Header("Ambient Lighting")]
    public bool controlAmbient = true;
    public Color dayAmbientColor = new Color(0.55f, 0.62f, 0.7f);
    public Color nightAmbientColor = new Color(0.035f, 0.05f, 0.09f);
    [Min(0f)] public float dayReflectionIntensity = 1f;
    [Min(0f)] public float nightReflectionIntensity = 0.15f;
    [Tooltip("Fraction of each daylight/night phase used to blend around sunrise/sunset.")]
    [Range(0.01f, 0.45f)] public float twilightFraction = 0.15f;

    [Header("Sky And Fog")]
    [Tooltip("Animates _Exposure on a private copy of the skybox. Requires a skybox shader with that property.")]
    public bool controlSkyboxExposure = true;
    [Min(0f)] public float daySkyExposure = 1.3f;
    [Min(0f)] public float nightSkyExposure = 0.12f;
    [Tooltip("Only changes fog colour; does not turn fog on or change its density.")]
    public bool controlFogColor = false;
    public Color dayFogColor = new Color(0.65f, 0.72f, 0.8f);
    public Color nightFogColor = new Color(0.015f, 0.025f, 0.05f);

    [Header("Visible Sun / Moon Objects")]
    [Tooltip("Optional decorative objects. Directional lights alone do not render visible discs.")]
    public Transform sunVisual;
    public Transform moonVisual;
    public Transform orbitCenter;
    [Min(1f)] public float visualOrbitRadius = 200f;

    private AmbientMode originalAmbientMode;
    private Color originalAmbientColor, originalFogColor;
    private float originalReflection;
    private Light originalSun;
    private Material originalSkybox, skyboxCopy;
    private struct LightState
    {
        public Light light;
        public bool enabled;
        public float intensity;
        public Color color;
        public Quaternion rotation;
        public static LightState Capture(Light source)
        {
            if (source == null) return default;
            return new LightState { light = source, enabled = source.enabled, intensity = source.intensity,
                color = source.color, rotation = source.transform.rotation };
        }
        public void Restore()
        {
            if (light == null) return;
            light.enabled = enabled; light.intensity = intensity; light.color = color;
            light.transform.rotation = rotation;
        }
    }
    private LightState savedSun, savedMoon;

    private void OnEnable()
    {
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbientColor = RenderSettings.ambientLight;
        originalFogColor = RenderSettings.fogColor;
        originalReflection = RenderSettings.reflectionIntensity;
        originalSun = RenderSettings.sun;
        originalSkybox = RenderSettings.skybox;
        savedSun = LightState.Capture(sunLight);
        savedMoon = LightState.Capture(moonLight);
        if (sunLight != null && sunLight == moonLight)
            Debug.LogWarning("[Day/Night] Sun and Moon must be two different Directional Lights.", this);
        if (controlSkyboxExposure && originalSkybox != null && originalSkybox.HasProperty("_Exposure"))
        {
            skyboxCopy = new Material(originalSkybox);
            RenderSettings.skybox = skyboxCopy;
        }
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance;
        if (timerManager == null) timerManager = FindFirstObjectByType<ShiftTimerManager>();
        if (timerManager == null) Debug.LogWarning("[Day/Night] Assign Shift Timer Manager.", this);
        UpdateLighting();
    }

    private void LateUpdate() { UpdateLighting(); }

    private void UpdateLighting()
    {
        if (timerManager == null) return;
        float progress = timerManager.CurrentState == ShiftTimerManager.ShiftState.NotStarted ? 0f :
            timerManager.TotalDuration > 0f ? Mathf.Clamp01(1f - timerManager.TimeRemaining / timerManager.TotalDuration) : 0f;
        CurrentShiftProgress = progress;
        float day = Mathf.Clamp01(dayPercentage / 100f);
        IsDaytime = day > 0f && (progress < day || day >= 1f);
        float phase = IsDaytime ? Mathf.Clamp01(progress / Mathf.Max(0.0001f, day)) :
            Mathf.Clamp01((progress - day) / Mathf.Max(0.0001f, 1f - day));
        float angle = IsDaytime ? Mathf.Lerp(0f, 180f, phase) : Mathf.Lerp(180f, 360f, phase);
        Quaternion sunRotation = Quaternion.Euler(angle, orbitYaw, 0f);
        Quaternion moonRotation = Quaternion.Euler(angle + 180f, orbitYaw, 0f);
        float sunStrength = Mathf.Max(0f, Mathf.Sin(angle * Mathf.Deg2Rad));
        float moonStrength = Mathf.Max(0f, -Mathf.Sin(angle * Mathf.Deg2Rad));
        SetLight(sunLight, sunRotation, sunIntensity * sunStrength,
            Color.Lerp(sunHorizonColor, sunDayColor, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sunStrength / 0.5f))));
        if (moonLight != sunLight) SetLight(moonLight, moonRotation, moonIntensity * moonStrength * nightVisibilityMultiplier, moonColor);
        float edge = Mathf.Min(phase, 1f - phase);
        float transition = Mathf.SmoothStep(0f, 1f, edge / Mathf.Max(0.01f, twilightFraction));
        float daylight = IsDaytime ? Mathf.Lerp(0.5f, 1f, transition) : Mathf.Lerp(0.5f, 0f, transition);
        if (controlAmbient)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(nightAmbientColor * nightVisibilityMultiplier, dayAmbientColor, daylight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(nightReflectionIntensity * nightVisibilityMultiplier, dayReflectionIntensity, daylight);
        }
        Light mainLight = IsDaytime ? sunLight : moonLight;
        if (mainLight != null) RenderSettings.sun = mainLight;
        if (skyboxCopy != null && controlSkyboxExposure)
            skyboxCopy.SetFloat("_Exposure", Mathf.Lerp(nightSkyExposure * nightVisibilityMultiplier, daySkyExposure, daylight));
        if (controlFogColor) RenderSettings.fogColor = Color.Lerp(nightFogColor, dayFogColor, daylight);
        Vector3 center = orbitCenter != null ? orbitCenter.position : transform.position;
        if (sunVisual != null) sunVisual.position = center - (sunRotation * Vector3.forward) * visualOrbitRadius;
        if (moonVisual != null) moonVisual.position = center - (moonRotation * Vector3.forward) * visualOrbitRadius;
    }

    private void SetLight(Light source, Quaternion rotation, float intensity, Color color)
    {
        if (source == null) return;
        source.transform.rotation = rotation;
        source.intensity = intensity;
        source.color = color;
        source.enabled = intensity > lightDisableThreshold;
    }

    private void OnDisable()
    {
        savedSun.Restore(); savedMoon.Restore();
        if (controlAmbient)
        {
            RenderSettings.ambientMode = originalAmbientMode;
            RenderSettings.ambientLight = originalAmbientColor;
            RenderSettings.reflectionIntensity = originalReflection;
        }
        if (controlFogColor) RenderSettings.fogColor = originalFogColor;
        RenderSettings.sun = originalSun;
        if (skyboxCopy != null)
        {
            if (RenderSettings.skybox == skyboxCopy) RenderSettings.skybox = originalSkybox;
            Destroy(skyboxCopy);
            skyboxCopy = null;
        }
    }
}