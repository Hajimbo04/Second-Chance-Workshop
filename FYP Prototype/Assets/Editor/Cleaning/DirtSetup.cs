using UnityEngine;
using UnityEditor;

public static class DirtSetup
{
    [MenuItem("Tools/Cleaning/Set Up Selected Objects")]
    public static void Setup()
    {
        Shader shader = Shader.Find("FYP/Procedural Dirt");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
        {
            Debug.LogError("Procedural Dirt shader is missing or has compilation errors. Check the Console.");
            return;
        }
        const string path = "Assets/Shaders/ProceduralDirt/DefaultDirt.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        foreach (GameObject selected in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(selected))
            {
                Debug.LogWarning("Open the prefab in Prefab Mode first, then select its body object.", selected);
                continue;
            }
            Renderer renderer = selected.GetComponent<Renderer>();
            if (renderer == null)
            {
                Debug.LogWarning("Select the body object that has a Renderer and SurfaceCleaning.", selected);
                continue;
            }
            DirtyObject dirty = selected.GetComponent<DirtyObject>();
            if (dirty == null) dirty = Undo.AddComponent<DirtyObject>(selected);
            Undo.RecordObject(dirty, "Configure procedural dirt");
            dirty.dirtMaterial = material;
            dirty.targetRenderers = new[] { renderer };
            SurfaceCleaning cleaning = selected.GetComponent<SurfaceCleaning>();
            dirty.cleanMaterial = cleaning != null && cleaning.matClean != null
                ? cleaning.matClean : renderer.sharedMaterial;
            PrefabUtility.RecordPrefabInstancePropertyModifications(dirty);
            EditorUtility.SetDirty(dirty);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Dirt configured. Save the prefab/scene, then enter Play Mode.");
    }
}
