using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pro interactive highlight component.
/// Eliminates mesh seams/gaps by smoothing normals for the outline pass.
/// Guarantees visibility from all angles with calibrated depth-bias and ambient surface presence.
/// </summary>
[DisallowMultipleComponent]
public class InteractableOutline : MonoBehaviour
{
    [Header("Silhouette Outline")]
    [Tooltip("Crisp edge silhouette color.")]
    [ColorUsage(true, true)]
    public Color outlineColor = new Color(0.25f, 0.85f, 1.0f, 1.0f);

    [Tooltip("Outline thickness in screen pixels (constant thickness at any distance).")]
    [Range(0.5f, 12.0f)]
    public float outlineWidthInPixels = 3.5f;

    [Header("Inner Highlight & Visibility")]
    [Tooltip("Soft surface glow so the outline is clearly visible from any camera angle.")]
    [ColorUsage(true, true)]
    public Color innerGlowColor = new Color(0.2f, 0.8f, 1.0f, 0.35f);

    [Tooltip("How tightly the glow hugs the silhouette (higher = sharper rim).")]
    [Range(1.0f, 8.0f)]
    public float innerGlowFalloff = 3.0f;

    [Tooltip("Subtle pulse animation (0 = steady).")]
    [Range(0.0f, 5.0f)]
    public float pulseSpeed = 1.5f;

    private class RendererCache
    {
        public Renderer renderer;
        public MeshFilter meshFilter;
        public Mesh originalMesh;
        public Mesh smoothedMesh;
        public Material[] originalMaterials;
        public Material[] outlinedMaterials;
    }

    private List<RendererCache> cachedRenderers = new List<RendererCache>();
    private Material outlineMaterialInstance;
    private bool isOutlined = false;
    private bool isInitialized = false;

    private static Shader outlineShader;

    private void Awake()
    {
        InitializeRenderers();
    }

    private void OnValidate()
    {
        if (Application.isPlaying && isOutlined)
        {
            UpdateMaterialProperties();
        }
    }

    private void InitializeRenderers()
    {
        if (isInitialized) return;

        if (outlineShader == null)
        {
            outlineShader = Shader.Find("Custom/URP_Outline");
            if (outlineShader == null)
            {
                Debug.LogWarning("[InteractableOutline] Shader 'Custom/URP_Outline' not found!");
                return;
            }
        }

        if (outlineMaterialInstance == null)
        {
            outlineMaterialInstance = new Material(outlineShader);
            outlineMaterialInstance.name = $"{gameObject.name}_OutlineMat_Instance";
        }

        UpdateMaterialProperties();

        cachedRenderers.Clear();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            RendererCache cache = new RendererCache();
            cache.renderer = r;
            cache.originalMaterials = r.sharedMaterials;

            // Check if this renderer has a MeshFilter we can smooth normals for
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                cache.meshFilter = mf;
                cache.originalMesh = mf.sharedMesh;
                // Generate/retrieve cached mesh with smoothed normals in tangents
                cache.smoothedMesh = MeshNormalSmoother.GetSmoothedMesh(mf.sharedMesh);
            }

            // Append outline material pass
            Material[] withOutline = new Material[cache.originalMaterials.Length + 1];
            for (int i = 0; i < cache.originalMaterials.Length; i++)
            {
                withOutline[i] = cache.originalMaterials[i];
            }
            withOutline[withOutline.Length - 1] = outlineMaterialInstance;
            cache.outlinedMaterials = withOutline;

            cachedRenderers.Add(cache);
        }

        isInitialized = true;
    }

    public void UpdateMaterialProperties()
    {
        if (outlineMaterialInstance != null)
        {
            outlineMaterialInstance.SetColor("_OutlineColor", outlineColor);
            outlineMaterialInstance.SetFloat("_OutlineWidth", outlineWidthInPixels);
            outlineMaterialInstance.SetColor("_InnerGlowColor", innerGlowColor);
            outlineMaterialInstance.SetFloat("_InnerGlowPower", innerGlowFalloff);
            outlineMaterialInstance.SetFloat("_PulseSpeed", pulseSpeed);
        }
    }

    public void RefreshRenderers()
    {
        bool wasOutlined = isOutlined;
        if (wasOutlined) HideOutline();
        isInitialized = false;
        InitializeRenderers();
        if (wasOutlined) ShowOutline();
    }

    public void ShowOutline()
    {
        if (isOutlined) return;
        if (!isInitialized) InitializeRenderers();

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
                if (c.meshFilter != null && c.originalMesh != null)
                {
                    c.meshFilter.sharedMesh = c.originalMesh;
                }
                c.renderer.sharedMaterials = c.originalMaterials;
            }
        }

        isOutlined = false;
    }

    private void OnDisable()
    {
        HideOutline();
    }

    private void OnDestroy()
    {
        HideOutline();
        if (outlineMaterialInstance != null)
        {
            Destroy(outlineMaterialInstance);
        }
    }
}