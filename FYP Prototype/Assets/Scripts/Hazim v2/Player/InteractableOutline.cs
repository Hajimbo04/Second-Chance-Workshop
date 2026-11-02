using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Look-at silhouette with a subtle per-object pulse. Supports the 3D outline graph
/// and legacy outline materials. The new graph keeps the item's current mesh intact.
/// </summary>
[DisallowMultipleComponent]
public class InteractableOutline : MonoBehaviour
{
    private const string DefaultMaterialPath = "Assets/Scripts/Hazim v2/3D outline/Outline Mat.mat";
    private const string ShaderName = "Shader Graphs/Outline";

    [Header("Outline Material")]
    [Tooltip("Assign 3D outline/Outline Mat. Expansion and pulse are controlled below.")]
    [SerializeField] private Material outlineMaterial;

    [Header("Optional Per-Object Override")]
    [Tooltip("If enabled, the values below replace the material's values (uses a per-object material instance).")]
    public bool overrideMaterialProperties = false;

    [ColorUsage(true, true)]
    public Color outlineColor = new Color(0.25f, 0.85f, 1.0f, 1.0f);

    [Tooltip("Outline thickness as a fraction of camera distance (~0.001 is about 1 pixel at 1080p / 60° FOV).")]
    [Range(0.0f, 0.02f)]
    public float outlineWidth = 0.003f;

    [Tooltip("Subtle pulse animation speed (0 = steady).")]
    [Range(0.0f, 5.0f)]
    public float pulseSpeed = 1.5f;

    [Tooltip("Fraction of outline thickness varied by the pulse. 0 = steady.")]
    [Range(0f, 0.5f)] public float pulseAmount = 0.15f;

    [Tooltip("Expansion of the new outline shader: 0.025 = 2.5% larger.")]
    [Range(0.001f, 0.15f)] public float outlineExpansion = 0.025f;

    private float pulseStartedAt;

    private class RendererCache
    {
        public Renderer renderer;
        public MeshFilter meshFilter;
        public Mesh originalMesh;
        public Mesh smoothedMesh;
        public Material[] originalMaterials;
        public Material[] outlinedMaterials;
    }

    private readonly List<RendererCache> cachedRenderers = new List<RendererCache>();
    private Material runtimeMaterial;      // the material actually applied
    private Material instancedMaterial;    // only set if we created an instance (override mode / shader fallback)
    private bool isOutlined = false;
    private bool isInitialized = false;

    private void Awake()
    {
        InitializeRenderers();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        if (outlineMaterial == null)
        {
            outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        }
#endif
        if (Application.isPlaying && isOutlined)
        {
            UpdateMaterialProperties();
        }
    }

    private void InitializeRenderers()
    {
        if (isInitialized) return;

        if (!ResolveMaterial()) return;

        UpdateMaterialProperties();

        cachedRenderers.Clear();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            // Smoothed normals live in mesh tangents, so only static mesh renderers are supported.
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            RendererCache cache = new RendererCache();
            cache.renderer = r;
            cache.originalMaterials = r.sharedMaterials;
            cache.meshFilter = mf;
            cache.originalMesh = mf.sharedMesh;
            cache.smoothedMesh = runtimeMaterial.HasProperty("_Outline_Size") ? null : MeshNormalSmoother.GetSmoothedMesh(mf.sharedMesh);

            // Append outline hull material as an extra pass
            Material[] withOutline = new Material[cache.originalMaterials.Length + 1];
            for (int i = 0; i < cache.originalMaterials.Length; i++)
            {
                withOutline[i] = cache.originalMaterials[i];
            }
            withOutline[withOutline.Length - 1] = runtimeMaterial;
            cache.outlinedMaterials = withOutline;

            cachedRenderers.Add(cache);
        }

        isInitialized = true;
    }

    private bool ResolveMaterial()
    {
        Material source = outlineMaterial;
#if UNITY_EDITOR
        // Also resolves the default for components added during Play Mode.
        if (source == null)
            source = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
#endif

        if (source == null)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[InteractableOutline] No outline material assigned and shader '{ShaderName}' not found on '{name}'.");
                return false;
            }
            source = new Material(shader);
            instancedMaterial = source;
            runtimeMaterial = source;
            return true;
        }

        if (overrideMaterialProperties || source.HasProperty("_Outline_Size"))
        {
            instancedMaterial = new Material(source);
            instancedMaterial.name = $"{gameObject.name}_OutlineMat_Instance";
            runtimeMaterial = instancedMaterial;
        }
        else
        {
            runtimeMaterial = source; // shared, no per-object allocation
        }
        return true;
    }

    public void UpdateMaterialProperties()
    {
        if (instancedMaterial == null) return;
        if (instancedMaterial.HasProperty("_Outline_Size"))
        {
            float wave = pulseSpeed > 0f
                ? Mathf.Sin((Time.unscaledTime - pulseStartedAt) * pulseSpeed * Mathf.PI * 2f) : 0f;
            instancedMaterial.SetFloat("_Outline_Size", 1f + outlineExpansion * (1f + wave * pulseAmount));
            Color color = overrideMaterialProperties ? outlineColor : instancedMaterial.GetColor("_Outline_Color");
            // The supplied material starts black; give it a visible highlight by default.
            if (color.maxColorComponent < 0.01f) color = outlineColor;
            instancedMaterial.SetColor("_Outline_Color", color);
            return;
        }
        if (!overrideMaterialProperties && outlineMaterial != null) return;

        instancedMaterial.SetColor("_OutlineColor", outlineColor);
        instancedMaterial.SetFloat("_OutlineWidth", outlineWidth);
        instancedMaterial.SetFloat("_PulseSpeed", pulseSpeed);
    }

    public void RefreshRenderers()
    {
        bool wasOutlined = isOutlined;
        if (wasOutlined) HideOutline();
        isInitialized = false;
        if (instancedMaterial != null) Destroy(instancedMaterial);
        instancedMaterial = null;
        InitializeRenderers();
        if (wasOutlined) ShowOutline();
    }

    public void ShowOutline()
    {
        if (isOutlined || !isActiveAndEnabled) return;
        if (!isInitialized) InitializeRenderers();
        if (!isInitialized) return;
        pulseStartedAt = Time.unscaledTime;
        foreach (RendererCache cache in cachedRenderers)
        {
            if (cache.renderer == null) continue;
            cache.originalMaterials = cache.renderer.sharedMaterials;
            cache.outlinedMaterials = new Material[cache.originalMaterials.Length + 1];
            cache.originalMaterials.CopyTo(cache.outlinedMaterials, 0);
            cache.outlinedMaterials[cache.originalMaterials.Length] = runtimeMaterial;
        }

        UpdateMaterialProperties();

        for (int i = 0; i < cachedRenderers.Count; i++)
        {
            RendererCache c = cachedRenderers[i];
            if (c.renderer != null)
            {
                // Swap to smoothed normal mesh to fill all edge cracks/gaps
                if (c.meshFilter != null && c.smoothedMesh != null)
                {
                    c.meshFilter.sharedMesh = c.smoothedMesh;
                }
                c.renderer.sharedMaterials = c.outlinedMaterials;
            }
        }

        isOutlined = true;
    }

    public void HideOutline()
    {
        if (!isOutlined) return;

        for (int i = 0; i < cachedRenderers.Count; i++)
        {
            RendererCache c = cachedRenderers[i];
            if (c.renderer != null)
            {
                // Restore original mesh
                if (c.smoothedMesh != null && c.meshFilter != null && c.originalMesh != null)
                {
                    c.meshFilter.sharedMesh = c.originalMesh;
                }
                c.renderer.sharedMaterials = c.originalMaterials;
            }
        }

        isOutlined = false;
    }

    private void Update()
    {
        if (isOutlined) UpdateMaterialProperties();
    }

    private void OnDisable()
    {
        HideOutline();
    }

    private void OnDestroy()
    {
        HideOutline();
        if (instancedMaterial != null)
        {
            Destroy(instancedMaterial);
        }
    }
}
