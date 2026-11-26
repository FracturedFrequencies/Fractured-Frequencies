using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FracturedFrequencies.Pattern.Editor {
    /// <summary>
    /// Tools > Fractured Frequencies > Create Key Field Pair:
    /// puts two 4 x 4 m ChladniFields next to the Player, A holds a key (C major, blue), B is empty.
    /// Walk to A, press E to take the key, walk to B, press E to insert it.
    /// </summary>
    public static class ChladniFieldMenu {
        private const string MaterialPath = "Assets/Art/Materials/ChladniPlate.mat";

        [MenuItem("Tools/Fractured Frequencies/Create Key Field Pair")]
        private static void CreatePair() {
            var player = Object.FindFirstObjectByType<Player>();
            Vector3 origin = player != null ? player.transform.position : Vector3.zero;
            origin.y = GroundHeight(origin, player) + 0.02f;

            var a = CreateField("ChladniField A (has key)", origin + new Vector3(-4f, 0f, 4f), true);
            CreateField("ChladniField B (empty)", origin + new Vector3(4f, 0f, 4f), false);

            EditorSceneManager.MarkSceneDirty(a.scene);
            Selection.activeGameObject = a;
            Debug.Log("Created two ChladniFields. Save the scene to keep them. Press E near A to take the key, then E near B to insert it.");
        }

        private static GameObject CreateField(string name, Vector3 position, bool hasKey) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 x 10 m, UV 0..1
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());     // visual only, walk on the real floor
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.4f, 1f, 0.4f);    // 4 x 4 m

            var renderer = go.GetComponent<MeshRenderer>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) renderer.sharedMaterial = material;
            else Debug.LogWarning($"ChladniField: material not found at {MaterialPath}");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var field = go.AddComponent<ChladniField>();
            var so = new SerializedObject(field);
            so.FindProperty("startsWithKey").boolValue = hasKey;
            so.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(go, "Create ChladniField");
            return go;
        }

        /// <summary>Highest surface below the point, ignoring the player's own collider.</summary>
        private static float GroundHeight(Vector3 p, Player player) {
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 5f, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore)) {
                if (player != null && hit.collider.transform.IsChildOf(player.transform)) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            return float.IsNegativeInfinity(best) ? p.y : best;
        }
    }
}
