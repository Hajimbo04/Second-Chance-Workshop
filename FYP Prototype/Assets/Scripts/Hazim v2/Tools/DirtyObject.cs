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
    [Header("Local Wiping")]
    [Range(2,24)] public int cleaningSubdivisions = 16;
    [Tooltip("Base cloth radius in world metres. Increase this to clean a larger patch.")]
    [Min(0.001f)] public float brushRadius = 0.04f;
    [Tooltip("Cloth upgrade multiplier: 1 = normal radius, 2 = double radius (about four times the area).")]
    [Min(0.01f)] public float brushSizeMultiplier = 1f;
    public float EffectiveBrushRadius => Mathf.Max(0.001f, brushRadius) * Mathf.Max(0.01f, brushSizeMultiplier);

    // Upgrade systems can call these at runtime; existing cleaned patches remain unchanged.
    public void SetBrushRadius(float radius)
    {
        if (!float.IsNaN(radius) && !float.IsInfinity(radius))
            brushRadius = Mathf.Max(0.001f, radius);
    }
    public void SetBrushSizeMultiplier(float multiplier)
    {
        if (!float.IsNaN(multiplier) && !float.IsInfinity(multiplier))
            brushSizeMultiplier = Mathf.Max(0.01f, multiplier);
    }
    [Tooltip("Maximum brush depth. Keeps the opposite side dirty.")]
    [Min(0.0001f)] public float brushDepth = 0.008f;
    public bool LocalCleaningStarted { get; private set; }
    public float LocalCleanFraction
    {
        get
        {
            float total=0, remaining=0;
            foreach (LocalDirtSurface surface in localSurfaces)
            { total+=surface.TotalWeight; remaining+=surface.RemainingWeight; }
            return total>0.0000001f ? Mathf.Clamp01(1-remaining/total) : 1f;
        }
    }
    private readonly List<LocalDirtSurface> localSurfaces = new List<LocalDirtSurface>();
    private bool localSetupAttempted;
    public float DirtAmount => dirtAmount;
    public bool IsReady => instances.Count > 0;

    private readonly List<Material> instances = new List<Material>();
    private readonly List<Renderer> owners = new List<Renderer>();
    private readonly List<Material[]> originals = new List<Material[]>();
    private MaterialPropertyBlock visualProperties;
    private readonly List<Material> liveMaterials = new List<Material>();
    private bool initialized;
    private bool outlined;
    private float noiseSeed;
    public float NoiseSeed => noiseSeed;
    private static readonly int DirtID = Shader.PropertyToID("_DirtAmount");
    private static readonly int OutlineID = Shader.PropertyToID("_ShowOutline");

    void Awake() { Initialize(); }

    public void Initialize()
    {
        if (initialized) return;
        visualProperties = new MaterialPropertyBlock();
        initialized = true;

        List<Renderer> validRenderers = new List<Renderer>();
        if (targetRenderers != null && targetRenderers.Length > 0)
        {
            foreach (Renderer r in targetRenderers)
            {
                if (r != null && !validRenderers.Contains(r)) validRenderers.Add(r);
            }
        }
        else
        {
            Renderer selfRenderer = GetComponent<Renderer>();
            if (selfRenderer != null) validRenderers.Add(selfRenderer);
        }

        // Bug a43: Also automatically include the removable access cover renderer if present
        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis != null && dis.accessCoverMesh != null)
        {
            Renderer coverRenderer = dis.accessCoverMesh.GetComponent<Renderer>();
            if (coverRenderer != null && !validRenderers.Contains(coverRenderer))
            {
                validRenderers.Add(coverRenderer);
            }
        }

        targetRenderers = validRenderers.ToArray();
        noiseSeed = Random.Range(0f, 1000f);
        float seed = noiseSeed;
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

    public void SetNoiseSeed(float seed)
    {
        if (float.IsNaN(seed) || float.IsInfinity(seed)) return;
        noiseSeed = seed;
        foreach (Material m in instances)
            if (m != null && m.HasProperty("_NoiseSeed")) m.SetFloat("_NoiseSeed", noiseSeed);
    }

    public void SetDirtAmount(float amount)
    {
        if (float.IsNaN(amount) || float.IsInfinity(amount)) return;
        dirtAmount = Mathf.Clamp01(amount);
        if (LocalCleaningStarted)
        {
            foreach (LocalDirtSurface surface in localSurfaces) surface.Begin(dirtAmount);
            LocalCleaningStarted = false;
        }
        foreach (Material m in instances) if (m != null) m.SetFloat(DirtID, dirtAmount);
        ApplyRendererProperties();
    }
    private bool localPaintingStarted;
    public float LocalPaintFraction
    {
        get
        {
            float total=0,painted=0;
            foreach(LocalDirtSurface surface in localSurfaces){total+=surface.PaintArea;painted+=surface.PaintedArea;}
            return total>0.0000001f ? Mathf.Clamp01(painted/total) : 0f;
        }
    }
    public bool BeginLocalPainting()
    {
        if(!EnsureLocalSurfaces())return false;
        localPaintingStarted=true;
        ApplyRendererProperties();
        return true;
    }
    public void BeginSprayStroke()
    {
        if(!BeginLocalPainting())return;
        foreach(LocalDirtSurface surface in localSurfaces)surface.BeginSprayStroke();
    }
    public void EndSprayStroke()
    {
        foreach(LocalDirtSurface surface in localSurfaces)surface.EndSprayStroke();
    }
    public bool Spray(Ray ray,float radius,float depth,float strength,Color color)
    {
        if(!BeginLocalPainting())return false;
        LocalDirtSurface best=null;
        Vector3 point=Vector3.zero,normal=Vector3.zero;
        float nearest=float.PositiveInfinity;
        foreach(LocalDirtSurface surface in localSurfaces)
            if(surface.Raycast(ray,out Vector3 p,out Vector3 n,out float distance) && distance<nearest)
            {best=surface;point=p;normal=n;nearest=distance;}
        if(best==null)return false;
        best.Paint(point,normal,Mathf.Max(.001f,radius),Mathf.Max(0,strength),Mathf.Max(.0001f,depth),true,color);
        return true;
    }
    public void FinishLocalPainting(Color color)
    {
        if(!BeginLocalPainting())return;
        foreach(LocalDirtSurface surface in localSurfaces)surface.FinishPaint(color);
    }
    private bool EnsureLocalSurfaces()
    {
        Initialize();
        if (!localSetupAttempted)
        {
            localSetupAttempted = true;
            foreach (Renderer owner in owners)
            {
                try { localSurfaces.Add(new LocalDirtSurface(owner, cleaningSubdivisions)); }
                catch (System.Exception e) { Debug.LogWarning(e.Message, owner); }
            }
        }
        if (localSurfaces.Count == 0) return false;
        return true;
    }
    public bool BeginLocalCleaning()
    {
        if(!EnsureLocalSurfaces())return false;
        if (!LocalCleaningStarted)
        {
            foreach (LocalDirtSurface surface in localSurfaces) surface.Begin(dirtAmount);
            LocalCleaningStarted = true;
            ApplyRendererProperties();
        }
        return true;
    }
    public bool Wipe(Ray ray, float strength, bool deferUpload = false)
    {
        if (!BeginLocalCleaning()) return false;
        LocalDirtSurface best=null;
        Vector3 point=Vector3.zero, normal=Vector3.zero;
        float nearest=float.PositiveInfinity;
        foreach (LocalDirtSurface surface in localSurfaces)
        {
            if (surface.Raycast(ray,out Vector3 p,out Vector3 n,out float distance) && distance<nearest)
            { best=surface; nearest=distance; point=p; normal=n; }
        }
        if (best==null) return false;
        best.Paint(point,normal,EffectiveBrushRadius,Mathf.Max(0,strength),Mathf.Max(.0001f,brushDepth),false,default,deferUpload);
        return true;
    }
    public void FlushCleanUpload()
    {
        foreach (LocalDirtSurface surface in localSurfaces) surface.FlushCleanUpload();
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
                bool local = LocalCleaningStarted && localSurfaces.Exists(s => s.Renderer == owner);
                visualProperties.SetFloat("_LocalCleaning", local ? 1f : 0f);
                visualProperties.SetFloat("_LocalPainting", localPaintingStarted && localSurfaces.Exists(s => s.Renderer==owner) ? 1f : 0f);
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
        foreach (LocalDirtSurface surface in localSurfaces) surface.Dispose();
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
                visualProperties.SetFloat("_LocalCleaning", 0f);
                visualProperties.SetFloat("_LocalPainting", 0f);
                owners[i].SetPropertyBlock(visualProperties, slot);
            }
        }
        foreach (Material m in instances) if (m != null) Destroy(m);
    }
}
