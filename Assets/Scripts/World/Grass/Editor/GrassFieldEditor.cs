using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Inspector, bake step and setup menu for GrassField.
/// Baking raycasts down onto every renderer that uses a ground material and keeps the
/// points that are not covered by paths, rocks, water, houses, etc.
/// </summary>
[CustomEditor(typeof(GrassField))]
public class GrassFieldEditor : Editor
{
    const string GrassShaderName = "FracturedFrequencies/Grass";
    const string TrampleShaderName = "Hidden/FracturedFrequencies/GrassTrample";
    const string MaterialFolder = "Assets/Art/Materials";
    const string MaterialPath = MaterialFolder + "/Grass.mat";
    const string DefaultGroundMaterialName = "Meadow";

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var field = (GrassField)target;
        EditorGUILayout.Space();
        string info = field.bakedData == null
            ? "No grass baked yet. Press 'Bake Grass'."
            : string.Format("{0:N0} grass clumps in {1} chunks.", field.InstanceCount, field.ChunkCount);
        EditorGUILayout.HelpBox(info + "\nRe-bake after changing placement settings or moving ground objects.", MessageType.Info);

        if (GUILayout.Button("Apply Soft Meadow Preset (Sky-like) + Bake", GUILayout.Height(24)))
        {
            ApplySoftMeadowPreset(field);
            Bake(field);
        }

        if (GUILayout.Button("Centre Bake Area On Player"))
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning("Grass: no object tagged Player in the scene.", field);
            }
            else
            {
                Undo.RecordObject(field.transform, "Centre Grass Area");
                Undo.RecordObject(field, "Centre Grass Area");
                field.transform.position = player.transform.position;
                field.limitToArea = true;
                EditorUtility.SetDirty(field);
                SceneView.RepaintAll();
            }
        }

        if (GUILayout.Button("Bake Grass", GUILayout.Height(28)))
        {
            Bake(field);
        }
    }

    [MenuItem("Tools/Grass/Add Grass To Open Scene")]
    static void AddGrassToOpenScene()
    {
        GrassField field = Object.FindFirstObjectByType<GrassField>();
        if (field == null)
        {
            var go = new GameObject("Grass Field");
            Undo.RegisterCreatedObjectUndo(go, "Add Grass Field");
            field = go.AddComponent<GrassField>();
        }

        Undo.RecordObject(field, "Set Up Grass Field");
        if (field.groundMaterials == null || field.groundMaterials.Length == 0)
        {
            field.groundMaterials = FindMaterialsInScene(DefaultGroundMaterialName);
        }
        if (field.grassMaterial == null)
        {
            field.grassMaterial = GetOrCreateGrassMaterial(field.groundMaterials);
        }
        if (field.trampleShader == null)
        {
            field.trampleShader = Shader.Find(TrampleShaderName);
        }
        EditorUtility.SetDirty(field);
        Selection.activeObject = field.gameObject;

        if (field.groundMaterials.Length == 0)
        {
            Debug.LogWarning("Grass: no renderer with a material called '" + DefaultGroundMaterialName +
                             "' found. Assign the ground material(s) on the Grass Field and press 'Bake Grass'.", field);
            return;
        }
        Bake(field);
    }

    /// <summary>
    /// Short, dense, soft grass that takes its colour from the ground, with smooth wind waves
    /// and a light sheen rolling over the tips (inspired by Sky: Children of the Light).
    /// </summary>
    static void ApplySoftMeadowPreset(GrassField field)
    {
        Undo.RecordObject(field, "Apply Grass Preset");
        // Fewer, slightly taller blades with gaps between them so each blade reads on its own
        field.bladeHeight = 0.45f;
        field.bladeWidth = 0.08f;
        field.heightVariation = 0.35f;
        field.bladesPerClump = 5;
        field.clumpRadius = 0.18f;
        field.bladeTilt = 22f;
        field.density = 16f;
        field.maxInstances = Mathf.Max(field.maxInstances, 1000000);
        field.windStrength = 0.5f;
        field.windSpeed = 3f;
        field.gustScale = 0.05f;
        field.flutter = 0.1f;
        field.pushStrength = 1.2f;

        if (!field.limitToArea)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Undo.RecordObject(field.transform, "Apply Grass Preset");
                field.transform.position = player.transform.position;
            }
            field.limitToArea = true;
            field.areaSize = new Vector3(120f, 60f, 120f);
        }
        EditorUtility.SetDirty(field);

        Material mat = field.grassMaterial;
        if (mat == null) return;
        Undo.RecordObject(mat, "Apply Grass Preset");
        Color ground = new Color(0.47f, 0.49f, 0.35f);
        if (field.groundMaterials != null && field.groundMaterials.Length > 0 && field.groundMaterials[0] != null &&
            field.groundMaterials[0].HasProperty("_BaseColor"))
        {
            ground = field.groundMaterials[0].GetColor("_BaseColor");
        }
        Color root = ground * 0.75f;
        Color tip = Color.Lerp(ground * 1.3f, new Color(0.80f, 0.86f, 0.62f), 0.35f);
        root.a = tip.a = 1f;
        mat.SetColor("_BaseColor", root);
        mat.SetColor("_TipColor", tip);
        mat.SetColor("_TipColorDry", tip);
        mat.SetFloat("_DryPatchAmount", 0f);
        mat.SetFloat("_RootAO", 0.4f);         // darker roots = visible gaps between blades
        mat.SetFloat("_BladeVariation", 0.2f);
        mat.SetFloat("_EdgeDarkening", 0.4f);
        mat.SetFloat("_SheenStrength", 1.0f);
        mat.SetFloat("_Softness", 0.7f);
        mat.SetFloat("_Translucency", 0.35f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ setup helpers

    static Material[] FindMaterialsInScene(string materialName)
    {
        var result = new List<Material>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null && m.name == materialName && !result.Contains(m)) result.Add(m);
            }
        }
        return result.ToArray();
    }

    static Material GetOrCreateGrassMaterial(Material[] groundMaterials)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;

        Shader shader = Shader.Find(GrassShaderName);
        if (shader == null)
        {
            Debug.LogError("Grass: shader '" + GrassShaderName + "' not found.");
            return null;
        }

        material = new Material(shader) { name = "Grass" };
        // Derive the colours from the ground so the grass blends into the existing art.
        if (groundMaterials.Length > 0 && groundMaterials[0] != null && groundMaterials[0].HasProperty("_BaseColor"))
        {
            Color ground = groundMaterials[0].GetColor("_BaseColor");
            Color root = ground * 0.85f; // close to the ground colour so the grass blends in instead of looking like dark specks
            Color tip = Color.Lerp(ground * 1.3f, new Color(0.62f, 0.70f, 0.36f), 0.5f);
            Color dry = Color.Lerp(ground * 1.3f, new Color(0.80f, 0.71f, 0.42f), 0.6f);
            root.a = tip.a = dry.a = 1f;
            material.SetColor("_BaseColor", root);
            material.SetColor("_TipColor", tip);
            material.SetColor("_TipColorDry", dry);
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            AssetDatabase.CreateFolder("Assets/Art", "Materials");
        }
        AssetDatabase.CreateAsset(material, MaterialPath);
        AssetDatabase.SaveAssets();
        return material;
    }

    // ------------------------------------------------------------------ bake

    struct GroundInfo
    {
        public Mesh mesh;          // null = every submesh counts as ground
        public bool[] groundSubmesh;
    }

    public static void Bake(GrassField field)
    {
        var scene = field.gameObject.scene;
        if (string.IsNullOrEmpty(scene.path))
        {
            Debug.LogError("Grass: save the scene once before baking.", field);
            return;
        }

        var groundMaterials = new HashSet<Material>();
        if (field.groundMaterials != null)
        {
            foreach (Material m in field.groundMaterials) if (m != null) groundMaterials.Add(m);
        }
        if (groundMaterials.Count == 0)
        {
            Debug.LogError("Grass: assign at least one ground material before baking.", field);
            return;
        }

        var ground = new Dictionary<Collider, GroundInfo>();
        var tempColliders = new List<MeshCollider>();
        var bounds = new Bounds();
        bool hasBounds = false;
        bool previousBackfaces = Physics.queriesHitBackfaces;

        try
        {
            // 1. Give every visible mesh a collider (temporarily) so paths, water and bushes block grass,
            //    and remember which colliders / submeshes are ground.
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.gameObject.scene != scene || !r.enabled) continue;
                if (IsUnderPlayer(r.transform)) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Collider col = r.GetComponent<Collider>();
                if (col == null)
                {
                    MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.hideFlags = HideFlags.HideAndDontSave;
                    mc.sharedMesh = mf.sharedMesh;
                    tempColliders.Add(mc);
                    col = mc;
                }

                Material[] mats = r.sharedMaterials;
                var groundSubmesh = new bool[mats.Length];
                bool anyGround = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && groundMaterials.Contains(mats[i]))
                    {
                        groundSubmesh[i] = true;
                        anyGround = true;
                    }
                }
                if (!anyGround) continue;

                MeshCollider meshCol = col as MeshCollider;
                bool sameMesh = meshCol != null && meshCol.sharedMesh == mf.sharedMesh;
                ground[col] = new GroundInfo { mesh = sameMesh ? mf.sharedMesh : null, groundSubmesh = groundSubmesh };

                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }

            if (!hasBounds)
            {
                Debug.LogError("Grass: no renderer in the scene uses the ground material(s).", field);
                return;
            }

            if (field.limitToArea)
            {
                var area = new Bounds(field.transform.position, field.areaSize);
                Vector3 min = Vector3.Max(bounds.min, area.min);
                Vector3 max = Vector3.Min(bounds.max, area.max);
                if (min.x >= max.x || min.y >= max.y || min.z >= max.z)
                {
                    Debug.LogError("Grass: the bake area (yellow box) does not overlap any ground.", field);
                    return;
                }
                bounds.SetMinMax(min, max);
            }

            float area2D = bounds.size.x * bounds.size.z;
            Debug.Log(string.Format("Grass: baking an area of {0:N0} m² ({1:F0} x {2:F0} m).",
                area2D, bounds.size.x, bounds.size.z), field);

            Physics.SyncTransforms();
            Physics.queriesHitBackfaces = true;

            // 2. Jittered grid of downward rays.
            List<Vector4> points = SamplePoints(field, bounds, ground);
            if (points == null) return; // cancelled

            var rng = new System.Random(field.seed + 17);
            if (points.Count > field.maxInstances)
            {
                Shuffle(points, 0, points.Count, rng);
                points.RemoveRange(field.maxInstances, points.Count - field.maxInstances);
                Debug.LogWarning("Grass: capped at " + field.maxInstances + " clumps. Lower the density or raise Max Instances.", field);
            }

            // 3. Sort into chunks and write the data asset.
            string path = WriteData(field, scene.path, scene.name, points, bounds, rng);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            Undo.RecordObject(field, "Bake Grass");
            field.bakedData = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            EditorUtility.SetDirty(field);
            EditorSceneManager.MarkSceneDirty(scene);
            field.ReloadData();
            SceneView.RepaintAll();

            Debug.Log(string.Format("Grass: baked {0:N0} clumps into {1}", points.Count, path), field);
        }
        finally
        {
            Physics.queriesHitBackfaces = previousBackfaces;
            foreach (MeshCollider mc in tempColliders)
            {
                if (mc != null) Object.DestroyImmediate(mc);
            }
            Physics.SyncTransforms();
            EditorUtility.ClearProgressBar();
        }
    }

    static List<Vector4> SamplePoints(GrassField field, Bounds bounds, Dictionary<Collider, GroundInfo> ground)
    {
        float spacing = 1f / Mathf.Sqrt(field.density);
        int nx = Mathf.CeilToInt(bounds.size.x / spacing);
        int nz = Mathf.CeilToInt(bounds.size.z / spacing);
        float top = bounds.max.y + 5f;
        float rayLength = bounds.size.y + 10f;
        float clearance = field.obstacleClearance;

        var rng = new System.Random(field.seed);
        var hits = new RaycastHit[64];
        var upHits = new RaycastHit[64];
        var points = new List<Vector4>();

        for (int ix = 0; ix < nx; ix++)
        {
            if (ix % 8 == 0 && EditorUtility.DisplayCancelableProgressBar(
                    "Baking grass", string.Format("{0:N0} clumps placed", points.Count), ix / (float)nx))
            {
                Debug.Log("Grass: bake cancelled.");
                return null;
            }

            for (int iz = 0; iz < nz; iz++)
            {
                float x = bounds.min.x + (ix + (float)rng.NextDouble()) * spacing;
                float z = bounds.min.z + (iz + (float)rng.NextDouble()) * spacing;
                float rotation = (float)rng.NextDouble();
                float scaleRandom = (float)rng.NextDouble();

                int n = Physics.RaycastNonAlloc(new Vector3(x, top, z), Vector3.down, hits, rayLength,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                // Topmost front-facing hit on a ground submesh
                int groundIndex = -1;
                float best = float.MaxValue;
                for (int k = 0; k < n; k++)
                {
                    RaycastHit h = hits[k];
                    if (h.normal.y <= 0f || h.distance >= best) continue;
                    if (!IsGroundHit(h, ground)) continue;
                    best = h.distance;
                    groundIndex = k;
                }
                if (groundIndex < 0) continue;

                RaycastHit groundHit = hits[groundIndex];
                if (groundHit.normal.y < field.minUpNormal) continue;
                float groundY = groundHit.point.y;

                // Something lying on the ground (path, rock, plank, water surface)?
                bool blocked = false;
                for (int k = 0; k < n && !blocked; k++)
                {
                    if (k == groundIndex) continue;
                    RaycastHit h = hits[k];
                    if (h.normal.y <= 0f || IsUnderPlayer(h.collider.transform)) continue;
                    if (IsGroundHit(h, ground)) continue;
                    if (h.point.y > groundY - 0.05f && h.point.y < groundY + clearance) blocked = true;
                }
                if (blocked) continue;

                // Inside a solid object (rock, trunk, house) or under something low? Look straight up:
                // hitting a surface from behind means we are inside it.
                int m = Physics.RaycastNonAlloc(groundHit.point + Vector3.up * 0.01f, Vector3.up, upHits, rayLength,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                int nearestIndex = -1;
                for (int k = 0; k < m; k++)
                {
                    if (IsUnderPlayer(upHits[k].collider.transform)) continue;
                    if (upHits[k].distance < nearest) { nearest = upHits[k].distance; nearestIndex = k; }
                }
                if (nearestIndex >= 0)
                {
                    bool inside = Vector3.Dot(upHits[nearestIndex].normal, Vector3.up) > 0f;
                    if (inside || nearest < clearance) continue;
                }

                float scale = Mathf.Clamp(1f + (scaleRandom * 2f - 1f) * field.heightVariation, 0.2f, 2.5f);
                float packed = Mathf.Floor(scale * 1000f) + Mathf.Min(rotation, 0.999f);
                points.Add(new Vector4(groundHit.point.x, groundY, groundHit.point.z, packed));
            }
        }
        return points;
    }

    static bool IsGroundHit(RaycastHit hit, Dictionary<Collider, GroundInfo> ground)
    {
        GroundInfo info;
        if (!ground.TryGetValue(hit.collider, out info)) return false;
        if (info.mesh == null) return true;

        int index = hit.triangleIndex * 3;
        for (int s = 0; s < info.mesh.subMeshCount && s < info.groundSubmesh.Length; s++)
        {
            SubMeshDescriptor d = info.mesh.GetSubMesh(s);
            if (d.topology != MeshTopology.Triangles) continue;
            if (index >= d.indexStart && index < d.indexStart + d.indexCount) return info.groundSubmesh[s];
        }
        return false;
    }

    static bool IsUnderPlayer(Transform t)
    {
        while (t != null)
        {
            if (t.CompareTag("Player")) return true;
            t = t.parent;
        }
        return false;
    }

    static void Shuffle(List<Vector4> list, int start, int count, System.Random rng)
    {
        for (int i = count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            Vector4 tmp = list[start + i];
            list[start + i] = list[start + j];
            list[start + j] = tmp;
        }
    }

    static string WriteData(GrassField field, string scenePath, string sceneName, List<Vector4> points, Bounds bounds, System.Random rng)
    {
        // Group into chunks
        var chunkMap = new Dictionary<long, List<Vector4>>();
        foreach (Vector4 p in points)
        {
            long cx = (long)Mathf.Floor((p.x - bounds.min.x) / field.chunkSize);
            long cz = (long)Mathf.Floor((p.z - bounds.min.z) / field.chunkSize);
            long key = cx * 1000003L + cz;
            List<Vector4> list;
            if (!chunkMap.TryGetValue(key, out list))
            {
                list = new List<Vector4>();
                chunkMap.Add(key, list);
            }
            list.Add(p);
        }

        int chunkCount = chunkMap.Count;
        var data = new float[GrassField.HeaderFloats + chunkCount * GrassField.ChunkFloats + points.Count * 4];
        data[0] = GrassField.DataMagic;
        data[1] = GrassField.DataVersion;
        data[2] = chunkCount;
        data[3] = points.Count;

        float tallest = field.bladeHeight * 1.1f * (1f + field.heightVariation);
        float sideways = tallest + field.clumpRadius;
        int chunkIndex = 0;
        int instance = 0;
        int instanceBase = GrassField.HeaderFloats + chunkCount * GrassField.ChunkFloats;

        foreach (List<Vector4> list in chunkMap.Values)
        {
            // Shuffled so that drawing only the first N instances thins the chunk evenly (distance LOD).
            Shuffle(list, 0, list.Count, rng);

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            int start = instance;
            foreach (Vector4 p in list)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                int o = instanceBase + instance * 4;
                data[o] = p.x; data[o + 1] = p.y; data[o + 2] = p.z; data[o + 3] = p.w;
                instance++;
            }
            min -= new Vector3(sideways, 0.1f, sideways);
            max += new Vector3(sideways, tallest + 0.1f, sideways);

            int c = GrassField.HeaderFloats + chunkIndex * GrassField.ChunkFloats;
            data[c] = start;
            data[c + 1] = list.Count;
            data[c + 2] = min.x; data[c + 3] = min.y; data[c + 4] = min.z;
            data[c + 5] = max.x; data[c + 6] = max.y; data[c + 7] = max.z;
            chunkIndex++;
        }

        var bytes = new byte[data.Length * sizeof(float)];
        System.Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);

        string folder = Path.GetDirectoryName(scenePath).Replace('\\', '/');
        string path = folder + "/" + sceneName + " Grass.bytes";
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
