using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FracturedFrequencies.Pattern.Editor {
    /// <summary>
    /// Puts a Chladni plate on top of the "Ground" object.
    /// Runs once automatically for DemoScene after scripts compile; also available from the Tools menu.
    /// </summary>
    [InitializeOnLoad]
    public static class ChladniPlateMenu {
        private const string MaterialPath = "Assets/Art/Materials/ChladniPlate.mat";
        private const string AutoSceneName = "DemoScene";
        private const string AutoDoneKey = "FracturedFrequencies.ChladniPlate.AutoCreated.DemoScene";

        static ChladniPlateMenu() {
            EditorApplication.delayCall += AutoCreateOnce;
        }

        /// <summary>One-time setup: if DemoScene is open and has no plate yet, add one on the ground.</summary>
        private static void AutoCreateOnce() {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(AutoDoneKey, false)) return; // done before: respect a deleted plate

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != AutoSceneName) return;
            if (Object.FindAnyObjectByType<ChladniPlate>(FindObjectsInactive.Include) != null) {
                EditorPrefs.SetBool(AutoDoneKey, true);
                return;
            }
            if (GameObject.Find("Ground") == null) return;

            CreateOnGround();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorPrefs.SetBool(AutoDoneKey, true);
            Debug.Log("Chladni plate added on top of 'Ground' in DemoScene. Save the scene to keep it.");
        }

        [MenuItem("Tools/Fractured Frequencies/Create Chladni Plate")]
        private static void CreateFromMenu() => CreateOnGround();

        /// <summary>Creates the plate and fits it to the top face of "Ground" (if there is one).</summary>
        public static GameObject CreateOnGround() {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 x 10 m, UV 0..1
            plate.name = "ChladniPlate";
            Object.DestroyImmediate(plate.GetComponent<Collider>()); // purely visual, walk on the real floor
            plate.transform.position = new Vector3(0f, 0.01f, 0f);   // just above the floor, avoids z-fighting

            var ground = GameObject.Find("Ground");
            if (ground != null && ground.TryGetComponent(out Renderer groundRenderer)) {
                Bounds b = groundRenderer.bounds;
                plate.transform.position = new Vector3(b.center.x, b.max.y + 0.01f, b.center.z);
                plate.transform.localScale = new Vector3(b.size.x / 10f, 1f, b.size.z / 10f);
                if (ground.transform.parent != null) plate.transform.SetParent(ground.transform.parent, true);
                plate.transform.SetSiblingIndex(ground.transform.GetSiblingIndex() + 1);
            }

            var renderer = plate.GetComponent<MeshRenderer>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) renderer.sharedMaterial = material;
            else Debug.LogWarning($"Chladni plate: material not found at {MaterialPath}");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            plate.AddComponent<ChladniPlate>();
            Undo.RegisterCreatedObjectUndo(plate, "Create Chladni Plate");
            Selection.activeGameObject = plate;
            return plate;
        }
    }
}
