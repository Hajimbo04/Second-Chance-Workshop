using UnityEngine;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class DirtyObject : MonoBehaviour
{
    [Tooltip("Assign a material using FYP/Procedural Dirt. Its shader is included in builds through this reference.")]
    public Material dirtMaterial;
    [Tooltip("Optional clean appearance for the first material slot (e.g. SurfaceCleaning.matClean).")]
    public Material cleanMaterial;
    [Tooltip("Empty = only the Renderer on this GameObject. Explicitly add shell renderers if needed.")]
    public Renderer[] targetRenderers;
    public Vector2 startingDirtRange = new Vector2(0.3f, 1f);
    [Range(0,1)] public float dirtAmount = 0.7f;
    public bool randomizeOnSpawn = true;
    public float DirtAmount => dirtAmount;
    public bool IsReady => instances.Count > 0;

    private readonly List<Material> instances = new List<Material>();
    private readonly List<Renderer> owners = new List<Renderer>();
    private readonly List<Material[]> originals = new List<Material[]>();
    private MaterialPropertyBlock visualProperties;
    private readonly List<Material> liveMaterials = new List<Material>();
    private bool initialized;
    private bool outlined;
    private static readonly int DirtID = Shader.PropertyToID("_DirtAmount");
    private static readonly int OutlineID = Shader.PropertyToID("_ShowOutline");

    void Awake() { Initialize(); }

    public void Initialize()
    {
        if (initialized) return;
        visualProperties = new MaterialPropertyBlock();
        initialized = true;
        if (targetRenderers == null || targetRenderers.Length == 0)
            targetRenderers = new[] { GetComponent<Renderer>() };
        float seed = Random.Range(0f, 1000f);
        foreach (Renderer renderer in targetRenderers)
        {
            if (renderer == null || owners.Contains(renderer)) continue;
            Material[] source = renderer.sharedMaterials;
            Material[] assigned = (Material[])source.Clone();
            bool changed = false;
            for (int i = 0; i < source.Length; i++)
            {
                Material template = dirtMaterial != null ? dirtMaterial : source[i];
                if (template == null || !template.HasProperty(DirtID)) continue;
                Material instance = new Material(template);
                instance.name = template.name + " (DirtyObject)";
                Material clean = i == 0 && cleanMaterial != null ? cleanMaterial : source[i];
                if (clean != null && dirtMaterial != null)
                {
                    string tex = clean.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                    if (clean.HasProperty(tex))
                    {
                        instance.SetTexture("_BaseMap", clean.GetTexture(tex));
                        instance.SetTextureScale("_BaseMap", clean.GetTextureScale(tex));
                        instance.SetTextureOffset("_BaseMap", clean.GetTextureOffset(tex));
                    }
                    if (clean.HasProperty("_BaseColor")) instance.SetColor("_BaseColor", clean.GetColor("_BaseColor"));
                    else if (clean.HasProperty("_Color")) instance.SetColor("_BaseColor", clean.GetColor("_Color"));
                }
                instance.SetFloat("_NoiseSeed", seed);
                instance.SetFloat(OutlineID, 0);
                instances.Add(instance); assigned[i] = instance; changed = true;
            }
            if (changed) { owners.Add(renderer); originals.Add(source); renderer.sharedMaterials = assigned; }
        }
        if (randomizeOnSpawn)
            dirtAmount = Random.Range(Mathf.Clamp01(Mathf.Min(startingDirtRange.x, startingDirtRange.y)),
                                      Mathf.Clamp01(Mathf.Max(startingDirtRange.x, startingDirtRange.y)));
        SetDirtAmount(dirtAmount);
        if (!IsReady) Debug.LogWarning("DirtyObject needs a FYP/Procedural Dirt material and a target Renderer.", this);
    }

    public void SetDirtAmount(float amount)
    {
        if (float.IsNaN(amount) || float.IsInfinity(amount)) return;
        dirtAmount = Mathf.Clamp01(amount);
        foreach (Material m in instances) if (m != null) m.SetFloat(DirtID, dirtAmount);
        ApplyRendererProperties();
    }
    public void Clean(float amount) { SetDirtAmount(dirtAmount - Mathf.Max(0f, amount)); }
    public void SetOutline(bool show)
    {
        outlined = show;
        foreach (Material m in instances) if (m != null) m.SetFloat(OutlineID, show ? 1f : 0f);
        ApplyRendererProperties();
    }
    // Renderer overrides follow the visible slot even if another script calls
    // Renderer.material or replaces its material. Preserve unrelated overrides.
    private void ApplyRendererProperties()
    {
        if (visualProperties == null) return;
        foreach (Renderer owner in owners)
        {
            if (owner == null) continue;
            owner.GetSharedMaterials(liveMaterials);
            for (int slot = 0; slot < liveMaterials.Count; slot++)
            {
                Material material = liveMaterials[slot];
                if (material == null || !material.HasProperty(DirtID)) continue;
                visualProperties.Clear();
                owner.GetPropertyBlock(visualProperties, slot);
                if (visualProperties.isEmpty) owner.GetPropertyBlock(visualProperties);
                visualProperties.SetFloat(DirtID, dirtAmount);
                visualProperties.SetFloat(OutlineID, outlined ? 1f : 0f);
                owner.SetPropertyBlock(visualProperties, slot);
            }
        }
    }

    void OnDisable() { SetOutline(false); }
    void LateUpdate()
    {
        ApplyRendererProperties();
        // Reassert after material.Lerp during painting, without modifying its color or texture.
        foreach (Material m in instances)
            if (m != null) { m.SetFloat(DirtID, dirtAmount); m.SetFloat(OutlineID, outlined ? 1f : 0f); }
    }
    void OnDestroy()
    {
        for (int i = 0; i < owners.Count; i++)
        {
            if (owners[i] == null) continue;
            Material[] current = owners[i].sharedMaterials;
            for (int s = 0; s < current.Length && s < originals[i].Length; s++)
                if (instances.Contains(current[s])) current[s] = originals[i][s];
            owners[i].sharedMaterials = current;
            // Remove our visual state without clearing other systems' properties.
            for (int slot = 0; visualProperties != null && slot < current.Length; slot++)
            {
                visualProperties.Clear();
                owners[i].GetPropertyBlock(visualProperties, slot);
                if (visualProperties.isEmpty) continue;
                Material material = current[slot];
                visualProperties.SetFloat(DirtID, material != null && material.HasProperty(DirtID) ? material.GetFloat(DirtID) : 0f);
                visualProperties.SetFloat(OutlineID, 0f);
                owners[i].SetPropertyBlock(visualProperties, slot);
            }
        }
        foreach (Material m in instances) if (m != null) Destroy(m);
    }
}
