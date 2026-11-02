// using System.Collections.Generic;
// using UnityEngine;

// /// <summary>
// /// Interactive highlight component (outer silhouette hull).
// /// Uses a Shader Graph based material (SG_InteractableOutline / M_InteractableOutline).
// /// The hull is extruded along smoothed normals (stored in mesh tangents by <see cref="MeshNormalSmoother"/>)
// /// so hard-edged meshes get a continuous outline with no gaps.
// /// Tweak the look directly on the assigned material, or tick "Override Material Properties" to drive it from here.
// /// </summary>
// [DisallowMultipleComponent]
// public class InteractableOutline : MonoBehaviour
// {
//     private const string DefaultMaterialPath = "Assets/Shaders/M_InteractableOutline.mat";
//     private const string ShaderName = "Shader Graphs/SG_InteractableOutline";

//     [Header("Outline Material")]
//     [Tooltip("Material using the SG_InteractableOutline Shader Graph. Edit this material to change the look.")]
//     [SerializeField] private Material outlineMaterial;

//     [Header("Optional Per-Object Override")]
//     [Tooltip("If enabled, the values below replace the material's values (uses a per-object material instance).")]
//     public bool overrideMaterialProperties = false;

//     [ColorUsage(true, true)]
//     public Color outlineColor = new Color(0.25f, 0.85f, 1.0f, 1.0f);

//     [Tooltip("Outline thickness as a fraction of camera distance (~0.001 is about 1 pixel at 1080p / 60° FOV).")]
//     [Range(0.0f, 0.02f)]
//     public float outlineWidth = 0.003f;

//     [Tooltip("Subtle pulse animation speed (0 = steady).")]
//     [Range(0.0f, 5.0f)]
//     public float pulseSpeed = 1.5f;

//     private class RendererCache
//     {
//         public Renderer renderer;
//         public MeshFilter meshFilter;
//         public Mesh originalMesh;
//         public Mesh smoothedMesh;
//         public Material[] originalMaterials;
//         public Material[] outlinedMaterials;
//     }

//     private readonly List<RendererCache> cachedRenderers = new List<RendererCache>();
//     private Material runtimeMaterial;      // the material actually applied
//     private Material instancedMaterial;    // only set if we created an instance (override mode / shader fallback)
//     private bool isOutlined = false;
//     private bool isInitialized = false;

//     private void Awake()
//     {
//         InitializeRenderers();
//     }

//     private void OnValidate()
//     {
// #if UNITY_EDITOR
//         if (outlineMaterial == null)
//         {
//             outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
//         }
// #endif
//         if (Application.isPlaying && isOutlined)
//         {
//             UpdateMaterialProperties();
//         }
//     }

//     private void InitializeRenderers()
//     {
//         if (isInitialized) return;

//         if (!ResolveMaterial()) return;

//         UpdateMaterialProperties();

//         cachedRenderers.Clear();
//         Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
//         foreach (Renderer r in renderers)
//         {
//             if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

//             // Smoothed normals live in mesh tangents, so only static mesh renderers are supported.
//             MeshFilter mf = r.GetComponent<MeshFilter>();
//             if (mf == null || mf.sharedMesh == null) continue;

//             RendererCache cache = new RendererCache();
//             cache.renderer = r;
//             cache.originalMaterials = r.sharedMaterials;
//             cache.meshFilter = mf;
//             cache.originalMesh = mf.sharedMesh;
//             cache.smoothedMesh = MeshNormalSmoother.GetSmoothedMesh(mf.sharedMesh);

//             // Append outline hull material as an extra pass
//             Material[] withOutline = new Material[cache.originalMaterials.Length + 1];
//             for (int i = 0; i < cache.originalMaterials.Length; i++)
//             {
//                 withOutline[i] = cache.originalMaterials[i];
//             }
//             withOutline[withOutline.Length - 1] = runtimeMaterial;
//             cache.outlinedMaterials = withOutline;

//             cachedRenderers.Add(cache);
//         }

//         isInitialized = true;
//     }

//     private bool ResolveMaterial()
//     {
//         Material source = outlineMaterial;

//         if (source == null)
//         {
//             Shader shader = Shader.Find(ShaderName);
//             if (shader == null)
//             {
//                 Debug.LogWarning($"[InteractableOutline] No outline material assigned and shader '{ShaderName}' not found on '{name}'.");
//                 return false;
//             }
//             source = new Material(shader);
//             instancedMaterial = source;
//             runtimeMaterial = source;
//             return true;
//         }

//         if (overrideMaterialProperties)
//         {
//             instancedMaterial = new Material(source);
//             instancedMaterial.name = $"{gameObject.name}_OutlineMat_Instance";
//             runtimeMaterial = instancedMaterial;
//         }
//         else
//         {
//             runtimeMaterial = source; // shared, no per-object allocation
//         }
//         return true;
//     }

//     public void UpdateMaterialProperties()
//     {
//         if (instancedMaterial == null) return;
//         if (!overrideMaterialProperties && outlineMaterial != null) return;

//         instancedMaterial.SetColor("_OutlineColor", outlineColor);
//         instancedMaterial.SetFloat("_OutlineWidth", outlineWidth);
//         instancedMaterial.SetFloat("_PulseSpeed", pulseSpeed);
//     }

//     public void RefreshRenderers()
//     {
//         bool wasOutlined = isOutlined;
//         if (wasOutlined) HideOutline();
//         isInitialized = false;
//         InitializeRenderers();
//         if (wasOutlined) ShowOutline();
//     }

//     public void ShowOutline()
//     {
//         if (isOutlined) return;
//         if (!isInitialized) InitializeRenderers();

//         UpdateMaterialProperties();

//         for (int i = 0; i < cachedRenderers.Count; i++)
//         {
//             RendererCache c = cachedRenderers[i];
//             if (c.renderer != null)
//             {
//                 // Swap to smoothed normal mesh to fill all edge cracks/gaps
//                 if (c.meshFilter != null && c.smoothedMesh != null)
//                 {
//                     c.meshFilter.sharedMesh = c.smoothedMesh;
//                 }
//                 c.renderer.sharedMaterials = c.outlinedMaterials;
//             }
//         }

//         isOutlined = true;
//     }

//     public void HideOutline()
//     {
//         if (!isOutlined) return;

//         for (int i = 0; i < cachedRenderers.Count; i++)
//         {
//             RendererCache c = cachedRenderers[i];
//             if (c.renderer != null)
//             {
//                 // Restore original mesh
//                 if (c.meshFilter != null && c.originalMesh != null)
//                 {
//                     c.meshFilter.sharedMesh = c.originalMesh;
//                 }
//                 c.renderer.sharedMaterials = c.originalMaterials;
//             }
//         }

//         isOutlined = false;
//     }

//     private void OnDisable()
//     {
//         HideOutline();
//     }

//     private void OnDestroy()
//     {
//         HideOutline();
//         if (instancedMaterial != null)
//         {
//             Destroy(instancedMaterial);
//         }
//     }
// }
