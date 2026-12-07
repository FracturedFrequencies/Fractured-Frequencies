using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts the stylized ripple water on the river of the open scene.
/// Renderers that use a material called "River" get "River Water.mat" instead. Because the river
/// lives inside the Village Layout prefab, this is stored as a prefab override in the scene;
/// the original River material and the prefab itself are not changed.
/// </summary>
public static class WaterSetupMenu
{
    const string WaterShaderName = "FracturedFrequencies/StylizedWater";
    const string MaterialFolder = "Assets/Art/Materials";
    const string WaterMaterialPath = MaterialFolder + "/River Water.mat";
    const string RiverMaterialName = "River";
    const string StreaksObjectName = "Current Streaks";

    [MenuItem("Tools/Water/Apply Ripple Water To River")]
    static void ApplyRippleWater()
    {
        var rivers = new List<MeshRenderer>();
        Material original = null;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null && m.name == RiverMaterialName)
                {
                    rivers.Add(r);
                    original = m;
                    break;
                }
            }
        }
        if (rivers.Count == 0)
        {
            Debug.LogWarning("Water: no renderer with a material called '" + RiverMaterialName + "' found in the open scene.");
            return;
        }

        Material water = GetOrCreateWaterMaterial(original);
        if (water == null) return;

        // Flow along the longest horizontal side of the river
        Bounds bounds = rivers[0].bounds;
        foreach (MeshRenderer r in rivers) bounds.Encapsulate(r.bounds);
        Vector3 flow = bounds.size.x > bounds.size.z ? Vector3.right : Vector3.forward;
        Undo.RecordObject(water, "Apply Ripple Water");
        water.SetVector("_FlowDir", new Vector4(flow.x, 0f, flow.z, 0f));
        EditorUtility.SetDirty(water);

        foreach (MeshRenderer r in rivers)
        {
            Undo.RecordObject(r, "Apply Ripple Water");
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == RiverMaterialName) mats[i] = water;
            }
            r.sharedMaterials = mats;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        // The static streak meshes would look frozen on moving water; hide them (prefab override, easy to undo).
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.gameObject.name != StreaksObjectName) continue;
            Undo.RecordObject(r, "Apply Ripple Water");
            r.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        EditorSceneManager.MarkAllScenesDirty();
        AssetDatabase.SaveAssets();
        Debug.Log("Water: ripple water applied to " + rivers.Count + " river renderer(s). Save the scene to keep it.");
    }

    static Material GetOrCreateWaterMaterial(Material river)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
        if (material != null) return material;

        Shader shader = Shader.Find(WaterShaderName);
        if (shader == null)
        {
            Debug.LogError("Water: shader '" + WaterShaderName + "' not found.");
            return null;
        }

        material = new Material(shader) { name = "River Water" };
        // Keep the river's existing colour as the shallow colour so it still fits the palette
        if (river != null && river.HasProperty("_BaseColor"))
        {
            Color c = river.GetColor("_BaseColor");
            Color shallow = Color.Lerp(c, Color.white, 0.12f);
            Color deep = c * 0.62f;
            shallow.a = deep.a = 1f;
            material.SetColor("_ShallowColor", shallow);
            material.SetColor("_DeepColor", deep);
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Art", "Materials");
        AssetDatabase.CreateAsset(material, WaterMaterialPath);
        return material;
    }
}
