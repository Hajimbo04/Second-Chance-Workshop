using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Fade only runtime material copies; never changes the prefab's shared materials.</summary>
[RequireComponent(typeof(WaypointWalker))]
public class WaypointActorFade : MonoBehaviour
{
    [Min(0f)] public float fadeDuration = 1.2f;
    private WaypointWalker walker;
    private bool fading;
    private readonly List<Material> copies = new List<Material>();
    private readonly List<int> colorIds = new List<int>();
    private readonly List<Color> colors = new List<Color>();

    private void Awake() { walker = GetComponent<WaypointWalker>(); }
    private void OnEnable() { walker.RouteFinished += BeginFade; }
    private void OnDisable() { walker.RouteFinished -= BeginFade; }

    public void BeginFade()
    {
        if (fading || !isActiveAndEnabled) return;
        fading = true;
        walker.StopMoving();
        foreach (var contact in GetComponentsInChildren<TrafficPlayerContact>()) contact.enabled = false;
        foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
        if (fadeDuration <= 0f) { Destroy(gameObject); return; }
        foreach (var renderer in GetComponentsInChildren<Renderer>())
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                var copy = new Material(materials[i]);
                materials[i] = copy;
                int colorId = copy.HasProperty("_BaseColor") ? Shader.PropertyToID("_BaseColor") :
                    copy.HasProperty("_Color") ? Shader.PropertyToID("_Color") : -1;
                copies.Add(copy);
                colorIds.Add(colorId);
                colors.Add(colorId >= 0 ? copy.GetColor(colorId) : Color.white);
                // Standard URP Lit / Simple Lit / Unlit transparency.
                if (copy.HasProperty("_Surface")) copy.SetFloat("_Surface", 1f);
                if (copy.HasProperty("_Mode")) copy.SetFloat("_Mode", 2f);
                if (copy.HasProperty("_Blend")) copy.SetFloat("_Blend", 0f);
                if (copy.HasProperty("_SrcBlend")) copy.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (copy.HasProperty("_DstBlend")) copy.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (copy.HasProperty("_SrcBlendAlpha")) copy.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (copy.HasProperty("_DstBlendAlpha")) copy.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                if (copy.HasProperty("_ZWrite")) copy.SetFloat("_ZWrite", 0f);
                if (copy.HasProperty("_AlphaClip")) copy.SetFloat("_AlphaClip", 0f);
                copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                copy.DisableKeyword("_ALPHATEST_ON");
                copy.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                copy.DisableKeyword("_ALPHAMODULATE_ON");
                copy.SetOverrideTag("RenderType", "Transparent");
                copy.renderQueue = (int)RenderQueue.Transparent;
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / Mathf.Max(0.001f, fadeDuration));
            for (int i = 0; i < copies.Count; i++)
            {
                if (copies[i] == null || colorIds[i] < 0) continue;
                Color color = colors[i];
                color.a *= alpha;
                copies[i].SetColor(colorIds[i], color);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        foreach (var material in copies) if (material != null) Destroy(material);
    }
}