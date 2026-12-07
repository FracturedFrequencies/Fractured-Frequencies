using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Adds the player glow to the open scene (a separate object, the player prefab is not changed).</summary>
public static class PlayerGlowMenu
{
    [MenuItem("Tools/Village/Add Player Glow")]
    static void AddPlayerGlow()
    {
        PlayerGlow glow = Object.FindFirstObjectByType<PlayerGlow>();
        if (glow == null)
        {
            var go = new GameObject("Player Glow");
            Undo.RegisterCreatedObjectUndo(go, "Add Player Glow");
            glow = go.AddComponent<PlayerGlow>();
        }
        // Bright, steady glow without the expanding rings (re-running the menu resets these)
        Undo.RecordObject(glow, "Add Player Glow");
        glow.intensity = 1.5f;
        glow.breathing = 0f;
        glow.ringsPerSecond = 0f;
        glow.ringStrength = 0f;
        EditorUtility.SetDirty(glow);
        Selection.activeObject = glow.gameObject;
        EditorSceneManager.MarkSceneDirty(glow.gameObject.scene);

        if (GameObject.FindWithTag("Player") == null)
            Debug.LogWarning("Player Glow: no object tagged Player in this scene. Assign a Target on the Player Glow object.");
        else
            Debug.Log("Player Glow added. It is visible in Play mode. Save the scene to keep it.");
    }
}
