using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Adds the flowing light (moving sun, light and dark, cloud shadows) to the directional light of the open scene.</summary>
public static class LightFlowMenu
{
    const string CloudTexturePath = "Assets/Art/Textures/Lighting/CloudShadows.png";

    [MenuItem("Tools/Village/Setup Flowing Light")]
    static void Setup()
    {
        Light sun = RenderSettings.sun;
        if (sun == null || sun.type != LightType.Directional)
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { sun = l; break; }
            }
        }
        if (sun == null)
        {
            Debug.LogWarning("Light: no directional light found in the open scene.");
            return;
        }

        // Cloud texture must tile and should not be treated as a colour (sRGB) texture
        var importer = AssetImporter.GetAtPath(CloudTexturePath) as TextureImporter;
        if (importer != null)
        {
            bool dirty = false;
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (importer.sRGBTexture) { importer.sRGBTexture = false; dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }
        var cloud = AssetDatabase.LoadAssetAtPath<Texture2D>(CloudTexturePath);
        if (cloud == null) Debug.LogWarning("Light: " + CloudTexturePath + " not found; cloud shadows will be off.");

        LightFlow flow = sun.GetComponent<LightFlow>();
        if (flow == null) flow = Undo.AddComponent<LightFlow>(sun.gameObject);
        Undo.RecordObject(flow, "Setup Flowing Light");
        flow.cloudTexture = cloud;
        // Clearly visible defaults (re-running the menu resets them)
        flow.moveSun = true;
        flow.swingDegrees = 40f;
        flow.heightDegrees = 12f;
        flow.swingPeriod = 45f;
        flow.breathe = true;
        flow.intensityVariation = 0.4f;
        flow.breathingPeriod = 20f;

        // Also set the cookie on the light itself so the clouds are visible in the editor
        Undo.RecordObject(sun, "Setup Flowing Light");
        sun.cookie = cloud;
        if (sun.shadows == LightShadows.None) sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 1f;
        // Less flat ambient light so the sun's shadows and its brightening / dimming are easier to see
        if (RenderSettings.ambientIntensity > 0.75f) RenderSettings.ambientIntensity = 0.75f;
        var data = sun.GetComponent<UniversalAdditionalLightData>();
        if (data != null)
        {
            Undo.RecordObject(data, "Setup Flowing Light");
            data.lightCookieSize = new Vector2(flow.cloudSize, flow.cloudSize);
            EditorUtility.SetDirty(data);
        }

        EditorUtility.SetDirty(flow);
        EditorUtility.SetDirty(sun);
        EditorSceneManager.MarkSceneDirty(sun.gameObject.scene);
        Selection.activeObject = sun.gameObject;
        Debug.Log("Light: flowing light added to '" + sun.name + "'. It animates in Play mode. Save the scene to keep it.");
    }
}
