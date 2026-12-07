using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Adds butterflies and flying bugs to the Grass Field of the open scene.</summary>
public static class GrassCrittersMenu
{
    [MenuItem("Tools/Grass/Add Butterflies And Bugs")]
    static void AddCritters()
    {
        GrassField field = Object.FindFirstObjectByType<GrassField>();
        if (field == null)
        {
            Debug.LogWarning("Grass: add a Grass Field first (Tools > Grass > Add Grass To Open Scene).");
            return;
        }

        GrassCritters critters = field.GetComponent<GrassCritters>();
        if (critters == null) critters = Undo.AddComponent<GrassCritters>(field.gameObject);

        Undo.RecordObject(critters, "Set Up Grass Critters");
        if (critters.butterflyShader == null) critters.butterflyShader = Shader.Find("FracturedFrequencies/Butterfly");
        if (critters.bugShader == null) critters.bugShader = Shader.Find("FracturedFrequencies/BugGlow");
        EditorUtility.SetDirty(critters);
        EditorSceneManager.MarkSceneDirty(field.gameObject.scene);
        Selection.activeObject = field.gameObject;

        if (critters.butterflyShader == null || critters.bugShader == null)
        {
            Debug.LogError("Grass: butterfly / bug shaders not found. Wait for Unity to finish importing and try again.");
            return;
        }
        Debug.Log("Grass: butterflies and bugs added. They appear in Play mode. Save the scene to keep them.");
    }
}
