using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Butterflies and small glowing bugs that live on a GrassField around the player.
/// Butterflies wander between grass points, sometimes land, and flutter away when the
/// player comes close. Bugs are particles emitted only above grass near the player.
/// Runs in play mode only.
/// </summary>
[RequireComponent(typeof(GrassField))]
public class GrassCritters : MonoBehaviour
{
    [Header("Butterflies")]
    public Shader butterflyShader;
    [Range(0, 80)] public int butterflyCount = 24;
    [Tooltip("Butterflies live within this distance of the player (m).")]
    [Min(2f)] public float butterflyRadius = 22f;
    [Tooltip("Wingspan in metres.")]
    [Min(0.05f)] public float butterflySize = 0.32f;
    [Min(0.1f)] public float butterflySpeed = 1.6f;
    [Tooltip("Butterflies fly away when the player gets this close (m).")]
    [Min(0f)] public float fleeDistance = 2.5f;
    public Color[] butterflyColors =
    {
        new Color(1f, 0.97f, 0.88f),
        new Color(1f, 0.86f, 0.35f),
        new Color(0.62f, 0.82f, 1f),
        new Color(1f, 0.62f, 0.78f),
        new Color(1f, 0.6f, 0.3f)
    };

    [Header("Flying bugs")]
    public Shader bugShader;
    [Min(0f)] public float bugsPerSecond = 30f;
    [Min(1f)] public float bugRadius = 18f;
    [Min(0.01f)] public float bugSize = 0.09f;
    public Color bugColor = new Color(1f, 0.92f, 0.62f, 1f);
    [Range(0f, 4f)] public float bugGlow = 1.6f;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int PhaseId = Shader.PropertyToID("_Phase");
    static readonly int FlapSpeedId = Shader.PropertyToID("_FlapSpeed");
    static readonly int FlapAmpId = Shader.PropertyToID("_FlapAmp");
    static readonly int FlapBaseId = Shader.PropertyToID("_FlapBase");
    static readonly int GlowId = Shader.PropertyToID("_Glow");

    class Butterfly
    {
        public Transform transform;
        public MeshRenderer renderer;
        public MaterialPropertyBlock props;
        public Vector3 velocity;
        public Vector3 target;
        public float groundY;
        public float bobPhase;
        public bool landing;
        public bool resting;
        public float restTimer;
    }

    readonly List<Butterfly> butterflies = new List<Butterfly>();
    GrassField field;
    Transform player;
    Mesh butterflyMesh;
    Material butterflyMaterial;
    Material bugMaterial;
    ParticleSystem bugs;
    float bugAccumulator;

    void Start()
    {
        field = GetComponent<GrassField>();
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;

        if (butterflyShader != null)
        {
            butterflyMaterial = new Material(butterflyShader) { name = "Butterfly (runtime)" };
            butterflyMesh = BuildButterflyMesh();
        }
        if (bugShader != null)
        {
            bugMaterial = new Material(bugShader) { name = "Bug Glow (runtime)" };
            bugMaterial.SetFloat(GlowId, bugGlow);
            CreateBugSystem();
        }
    }

    void OnDestroy()
    {
        foreach (Butterfly b in butterflies)
        {
            if (b.transform != null) Destroy(b.transform.gameObject);
        }
        butterflies.Clear();
        if (butterflyMesh != null) Destroy(butterflyMesh);
        if (butterflyMaterial != null) Destroy(butterflyMaterial);
        if (bugMaterial != null) Destroy(bugMaterial);
    }

    Vector3 Centre
    {
        get
        {
            if (player != null) return player.position;
            Camera cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 20f : transform.position;
        }
    }

    void Update()
    {
        if (field == null || !field.IsLoaded) return;
        float dt = Time.deltaTime;
        Vector3 centre = Centre;

        if (butterflyMaterial != null)
        {
            // Spawn gradually so they do not all appear in the same frame
            if (butterflies.Count < butterflyCount) TrySpawnButterfly(centre);
            while (butterflies.Count > butterflyCount)
            {
                Destroy(butterflies[butterflies.Count - 1].transform.gameObject);
                butterflies.RemoveAt(butterflies.Count - 1);
            }
            for (int i = 0; i < butterflies.Count; i++) UpdateButterfly(butterflies[i], centre, dt);
        }

        if (bugs != null) EmitBugs(centre, dt);
    }

    // ------------------------------------------------------------------ butterflies

    void TrySpawnButterfly(Vector3 centre)
    {
        Vector3 ground;
        if (!field.TryGetRandomPoint(centre, butterflyRadius, out ground)) return;

        var go = new GameObject("Butterfly", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = butterflyMesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = butterflyMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var b = new Butterfly
        {
            transform = go.transform,
            renderer = r,
            props = new MaterialPropertyBlock(),
            groundY = ground.y,
            bobPhase = Random.value * 10f
        };
        Color c = butterflyColors.Length > 0 ? butterflyColors[Random.Range(0, butterflyColors.Length)] : Color.white;
        b.props.SetColor(ColorId, c);
        b.props.SetFloat(PhaseId, Random.value * 6.28f);
        go.transform.position = ground + Vector3.up * Random.Range(0.5f, 1.4f);
        go.transform.localScale = Vector3.one * butterflySize * Random.Range(0.8f, 1.2f);
        PickWanderTarget(b);
        butterflies.Add(b);
    }

    void UpdateButterfly(Butterfly b, Vector3 centre, float dt)
    {
        Vector3 pos = b.transform.position;

        // Too far from the player: move it to a new spot near the player
        Vector2 fromCentre = new Vector2(pos.x - centre.x, pos.z - centre.z);
        if (fromCentre.sqrMagnitude > butterflyRadius * butterflyRadius * 2f)
        {
            Vector3 ground;
            if (field.TryGetRandomPoint(centre, butterflyRadius, out ground))
            {
                pos = ground + Vector3.up * Random.Range(0.6f, 1.4f);
                b.transform.position = pos;
                b.groundY = ground.y;
                b.resting = false;
                b.landing = false;
                PickWanderTarget(b);
            }
        }

        // Flee from the player
        bool fleeing = false;
        if (player != null)
        {
            Vector3 away = pos - player.position;
            away.y = 0f;
            if (away.sqrMagnitude < fleeDistance * fleeDistance)
            {
                fleeing = true;
                b.resting = false;
                b.landing = false;
                Vector3 dir = away.sqrMagnitude > 0.001f ? away.normalized : Random.insideUnitSphere;
                dir.y = 0f;
                b.target = pos + dir.normalized * 4f + Vector3.up * 1.2f;
            }
        }

        float flapSpeed, flapAmp, flapBase;
        if (b.resting)
        {
            // Sitting on the grass: slow, lazy wing movement
            b.restTimer -= dt;
            flapSpeed = 3f; flapAmp = 0.35f; flapBase = 0.9f;
            if (b.restTimer <= 0f)
            {
                b.resting = false;
                PickWanderTarget(b);
            }
        }
        else
        {
            Vector3 toTarget = b.target - pos;
            if (toTarget.sqrMagnitude < 0.16f && !fleeing)
            {
                if (b.landing)
                {
                    b.resting = true;
                    b.landing = false;
                    b.restTimer = Random.Range(2f, 6f);
                    b.velocity = Vector3.zero;
                }
                else if (Random.value < 0.25f)
                {
                    StartLanding(b);
                }
                else
                {
                    PickWanderTarget(b);
                }
            }

            float speed = butterflySpeed * (fleeing ? 2.2f : 1f) * (b.landing ? 0.6f : 1f);
            Vector3 desired = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized * speed : Vector3.zero;
            b.velocity = Vector3.Lerp(b.velocity, desired, 1f - Mathf.Exp(-2.5f * dt));

            // Erratic up-and-down flutter that butterflies are known for
            float t = Time.time + b.bobPhase;
            Vector3 flutter = new Vector3(Mathf.Sin(t * 2.3f), Mathf.Sin(t * 7.1f) * 1.6f, Mathf.Cos(t * 1.7f)) * 0.5f;
            if (b.landing) flutter *= 0.3f;

            pos += (b.velocity + flutter) * dt;
            pos.y = Mathf.Max(pos.y, b.groundY + 0.3f);
            b.transform.position = pos;

            Vector3 look = new Vector3(b.velocity.x, b.velocity.y * 0.3f, b.velocity.z);
            if (look.sqrMagnitude > 0.0004f)
            {
                Quaternion rot = Quaternion.LookRotation(look.normalized, Vector3.up);
                b.transform.rotation = Quaternion.Slerp(b.transform.rotation, rot, 1f - Mathf.Exp(-6f * dt));
            }

            flapSpeed = fleeing ? 26f : 16f;
            flapAmp = 1.0f;
            flapBase = 0.35f;
        }

        b.props.SetFloat(FlapSpeedId, flapSpeed);
        b.props.SetFloat(FlapAmpId, flapAmp);
        b.props.SetFloat(FlapBaseId, flapBase);
        b.renderer.SetPropertyBlock(b.props);
    }

    void PickWanderTarget(Butterfly b)
    {
        Vector3 ground;
        Vector3 pos = b.transform.position;
        if (field.TryGetRandomPoint(pos, 4f, out ground))
        {
            b.groundY = ground.y;
            b.target = ground + Vector3.up * Random.Range(0.5f, 1.6f);
        }
        else
        {
            Vector2 r = Random.insideUnitCircle * 3f;
            b.target = new Vector3(pos.x + r.x, b.groundY + Random.Range(0.5f, 1.6f), pos.z + r.y);
        }
    }

    void StartLanding(Butterfly b)
    {
        Vector3 ground;
        if (field.TryGetRandomPoint(b.transform.position, 2.5f, out ground))
        {
            b.groundY = ground.y;
            // Land on top of the grass, not on the soil
            b.target = ground + Vector3.up * (field.bladeHeight * 0.9f + 0.05f);
            b.landing = true;
        }
        else
        {
            PickWanderTarget(b);
        }
    }

    /// <summary>
    /// Two wings around a thin body, +Z is forward, wingspan 1. The shader flaps every vertex
    /// around the body axis by an angle that grows with its distance from the body.
    /// </summary>
    static Mesh BuildButterflyMesh()
    {
        // Right wing outline (x, z); the left wing is mirrored
        Vector2[] outline =
        {
            new Vector2(0.00f, 0.12f), new Vector2(0.20f, 0.40f), new Vector2(0.40f, 0.46f),
            new Vector2(0.50f, 0.22f), new Vector2(0.40f, 0.02f), new Vector2(0.36f, -0.20f),
            new Vector2(0.24f, -0.40f), new Vector2(0.08f, -0.30f), new Vector2(0.00f, -0.12f)
        };

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        for (int side = -1; side <= 1; side += 2)
        {
            int centre = vertices.Count;
            vertices.Add(Vector3.zero);
            uvs.Add(new Vector2(0f, 0.5f));
            foreach (Vector2 o in outline)
            {
                vertices.Add(new Vector3(o.x * side, 0f, o.y));
                uvs.Add(new Vector2(o.x / 0.5f, o.y + 0.5f));
            }
            for (int i = 0; i < outline.Length - 1; i++)
            {
                triangles.Add(centre);
                triangles.Add(centre + 1 + i);
                triangles.Add(centre + 2 + i);
            }
        }

        // Thin body
        int bodyStart = vertices.Count;
        float w = 0.025f;
        vertices.Add(new Vector3(-w, 0.01f, 0.2f)); vertices.Add(new Vector3(w, 0.01f, 0.2f));
        vertices.Add(new Vector3(-w, 0.01f, -0.25f)); vertices.Add(new Vector3(w, 0.01f, -0.25f));
        for (int i = 0; i < 4; i++) uvs.Add(new Vector2(0f, 0f));
        triangles.Add(bodyStart); triangles.Add(bodyStart + 1); triangles.Add(bodyStart + 2);
        triangles.Add(bodyStart + 1); triangles.Add(bodyStart + 3); triangles.Add(bodyStart + 2);

        var mesh = new Mesh { name = "Butterfly" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.2f);
        return mesh;
    }

    // ------------------------------------------------------------------ bugs

    void CreateBugSystem()
    {
        var go = new GameObject("Flying Bugs");
        go.transform.SetParent(transform, false);
        bugs = go.AddComponent<ParticleSystem>();
        bugs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = bugs.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(bugSize * 0.6f, bugSize * 1.3f);
        main.startColor = bugColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.gravityModifier = 0f;

        var emission = bugs.emission;
        emission.enabled = false; // emitted from script, only above grass

        var shape = bugs.shape;
        shape.enabled = false;

        var noise = bugs.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.4f;
        noise.octaveCount = 2;

        // Gentle twinkle over the lifetime
        var colorOverLifetime = bugs.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.4f, 0.35f),
                new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.5f, 0.75f), new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = bugMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        bugs.Play();
    }

    void EmitBugs(Vector3 centre, float dt)
    {
        bugAccumulator += bugsPerSecond * dt;
        int safety = 0;
        while (bugAccumulator >= 1f && safety++ < 20)
        {
            bugAccumulator -= 1f;
            Vector3 ground;
            if (!field.TryGetRandomPoint(centre, bugRadius, out ground)) continue;
            var emit = new ParticleSystem.EmitParams
            {
                position = ground + Vector3.up * Random.Range(0.25f, 1.3f),
                applyShapeToPosition = false
            };
            bugs.Emit(emit, 1);
        }
        if (bugAccumulator > 20f) bugAccumulator = 0f;
    }
}
