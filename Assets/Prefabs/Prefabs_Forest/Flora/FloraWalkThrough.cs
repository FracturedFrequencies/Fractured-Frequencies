using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(110)]
public sealed class FloraWalkThrough : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField, Min(0.1f)] private float springFrequency = 2.4f;
    [SerializeField, Range(0.1f, 0.99f)] private float dampingRatio = 0.67f;

    private readonly List<Plant> plants = new List<Plant>();
    private CharacterController controller;
    private Vector2 lastPlayerPosition;

    private void Awake()
    {
        controller = player != null ? player.GetComponent<CharacterController>() : null;
        if (controller == null)
        {
            Debug.LogError("FloraWalkThrough needs the scene's player CharacterController.", this);
            enabled = false;
            return;
        }

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!IsInteractivePlant(filter.name) ||
                    !filter.TryGetComponent(out MeshRenderer renderer))
                    continue;

                Mesh mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable)
                {
                    Debug.LogError($"Enable Read/Write on the Flora FBX to bend {filter.name}.", filter);
                    continue;
                }

                filter.TryGetComponent(out FloraPrefabParts prefabParts);
                plants.Add(new Plant(filter, renderer.bounds, prefabParts, controller.radius));
            }
        }

        if (plants.Count == 0)
            Debug.LogError("No interactive flora meshes were found in this test scene.", this);
    }

    private static bool IsInteractivePlant(string name)
    {
        return name.EndsWith("_Export", StringComparison.Ordinal) &&
            !name.StartsWith("Conifer_", StringComparison.Ordinal) &&
            !name.StartsWith("SpiralTree_", StringComparison.Ordinal) &&
            !name.StartsWith("SplitTree_", StringComparison.Ordinal);
    }

    private void OnEnable()
    {
        if (player != null)
            lastPlayerPosition = Horizontal(player.position);
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || controller == null || !controller.enabled)
            return;

        Vector2 position = Horizontal(player.position);
        Vector2 step = position - lastPlayerPosition;
        lastPlayerPosition = position;
        Bounds body = controller.bounds;
        foreach (Plant plant in plants)
            plant.Update(position, step, body, deltaTime, springFrequency, dampingRatio);
    }

    private void OnDisable()
    {
        foreach (Plant plant in plants)
            plant.Reset();
    }

    private static Vector2 Horizontal(Vector3 position)
    {
        return new Vector2(position.x, position.z);
    }

    // Closed-form response for an underdamped spring with a fixed target during this step.
    private static void SpringStep(ref Vector2 displacement, ref Vector2 speed, Vector2 target,
        float deltaTime, float frequency, float damping)
    {
        float omega = 2f * Mathf.PI * frequency;
        float decay = omega * damping;
        float oscillation = omega * Mathf.Sqrt(1f - damping * damping);
        float phase = oscillation * deltaTime;
        float envelope = Mathf.Exp(-decay * deltaTime);
        float cos = Mathf.Cos(phase);
        float sin = Mathf.Sin(phase);
        Vector2 error = displacement - target;
        Vector2 quadrature = (speed + decay * error) / oscillation;
        Vector2 wave = error * cos + quadrature * sin;
        speed = envelope * (oscillation * (-error * sin + quadrature * cos) - decay * wave);
        displacement = target + envelope * wave;
    }

    private sealed class Plant
    {
        private readonly MeshFilter filter;
        private readonly Mesh source;
        private readonly Vector3[] rest;
        private readonly Vector3[] bent;
        private readonly float[] weights;
        private readonly Bounds bounds;
        private readonly Vector2 contactRadius;
        private readonly Vector2 root;
        private readonly float strength;
        private readonly float maximumBend;
        private readonly MovingPart[] movingParts = Array.Empty<MovingPart>();
        private Mesh animated;
        private Vector2 offset;
        private Vector2 speed;
        private Vector2 direction;
        private float spread;

        public Plant(MeshFilter filter, Bounds bounds, FloraPrefabParts prefabParts, float playerRadius)
        {
            this.filter = filter;
            source = filter.sharedMesh;
            rest = source.vertices;
            bent = new Vector3[rest.Length];
            weights = new float[rest.Length];

            if (prefabParts != null)
            {
                ReadOnlySpan<FloraPrefabParts.Part> parts = prefabParts.MovingParts;
                var authoredParts = new List<MovingPart>(parts.Length);
                foreach (FloraPrefabParts.Part part in parts)
                {
                    if (part.renderer == null)
                        continue;
                    bounds.Encapsulate(part.renderer.bounds);
                    authoredParts.Add(new MovingPart(part, authoredParts.Count));
                }
                movingParts = authoredParts.ToArray();
            }
            this.bounds = bounds;

            root = Horizontal(filter.transform.position);
            float radiusX = Mathf.Max(bounds.max.x - root.x, root.x - bounds.min.x);
            float radiusZ = Mathf.Max(bounds.max.z - root.y, root.y - bounds.min.z);
            bool mushroom = filter.name.StartsWith("Mushroom_", StringComparison.Ordinal);
            bool orb = filter.name.StartsWith("OrbPlant_", StringComparison.Ordinal);
            bool seedFlower = filter.name == "SeedFlower_03_Export";
            bool cloudBush = filter.name.StartsWith("CloudBush_", StringComparison.Ordinal);
            float contactPadding = orb ? playerRadius + .48f : playerRadius;
            float radiusFactor = orb || seedFlower || cloudBush ? 1f : .64f;
            contactRadius = new Vector2(
                Mathf.Max(radiusX * radiusFactor, .34f) + contactPadding,
                Mathf.Max(radiusZ * radiusFactor, .34f) + contactPadding);

            float stiffness = cloudBush ? .74f : 1f;
            maximumBend = mushroom ? Mathf.Min(bounds.size.y * .135f, .34f) : Mathf.Min(bounds.size.y * .46f, 1.15f);
            strength = mushroom ? maximumBend * .9f :
                Mathf.Min(maximumBend, Mathf.Max(.28f, bounds.size.y * (orb ? .42f : .25f))) * stiffness;

            Color[] mask = source.colors;
            float bendStart = mushroom ? bounds.min.y + bounds.size.y * .16f : bounds.min.y;
            for (int i = 0; i < rest.Length; i++)
            {
                float height = Mathf.InverseLerp(bendStart, bounds.max.y,
                    filter.transform.TransformPoint(rest[i]).y);
                float flex = mask.Length == rest.Length ? Mathf.Clamp01(mask[i].r) : height;
                weights[i] = Mathf.SmoothStep(0f, 1f, height) * Mathf.Lerp(.4f, 1f, flex);
            }

            if (prefabParts != null)
                foreach (int vertex in prefabParts.AnchoredVertices)
                    if ((uint)vertex < (uint)weights.Length)
                        weights[vertex] = 0f;
        }

        public void Update(Vector2 playerPosition, Vector2 playerStep, Bounds body, float deltaTime,
            float frequency, float damping)
        {
            if (filter == null)
                return;

            Vector2 away = root - playerPosition;
            float distance = new Vector2(away.x / contactRadius.x, away.y / contactRadius.y).magnitude;
            bool near = distance < 1f && body.min.y <= bounds.max.y && body.max.y >= bounds.min.y;
            float influence = near ? 1f - Mathf.SmoothStep(0f, 1f, distance) : 0f;
            if (!near && animated == null)
                return;

            if (near && direction == Vector2.zero)
                direction = BrushDirection(away, playerStep);

            spread = Mathf.MoveTowards(spread, Mathf.Clamp01(influence * 2.2f),
                deltaTime * (near ? 3.4f : 1.05f));
            SpringStep(ref offset, ref speed, direction * (strength * influence), deltaTime, frequency, damping);
            LimitBend();
            Vector3 localOffset = filter.transform.InverseTransformVector(new Vector3(offset.x, 0f, offset.y));
            bool wobbling = false;
            foreach (MovingPart part in movingParts)
                wobbling |= part.Animate(localOffset, deltaTime, influence, spread);
            if (!near && !wobbling && spread == 0f && offset.sqrMagnitude < .000001f && speed.sqrMagnitude < .00004f)
            {
                Reset();
                return;
            }

            if (animated == null)
            {
                animated = UnityEngine.Object.Instantiate(source);
                animated.name = source.name + " (Bending)";
                animated.MarkDynamic();
                filter.sharedMesh = animated;
            }

            for (int i = 0; i < rest.Length; i++)
                bent[i] = rest[i] + localOffset * weights[i];
            animated.vertices = bent;
            animated.RecalculateBounds();
            animated.RecalculateNormals();
        }

        private void LimitBend()
        {
            if (offset.sqrMagnitude <= maximumBend * maximumBend)
                return;

            Vector2 bendDirection = offset.normalized;
            offset = bendDirection * maximumBend;
            float outwardSpeed = Vector2.Dot(speed, bendDirection);
            if (outwardSpeed > 0f)
                speed -= bendDirection * outwardSpeed;
        }

        private Vector2 BrushDirection(Vector2 away, Vector2 playerStep)
        {
            if (playerStep.sqrMagnitude <= .000001f)
                return away.sqrMagnitude > .000001f ? away.normalized : Vector2.right;

            Vector2 travel = playerStep.normalized;
            Vector2 sideways = new Vector2(travel.y, -travel.x);
            float lateralDistance = Vector2.Dot(away, sideways);
            if (Mathf.Abs(lateralDistance) > .42f || Vector2.Dot(away, travel) < -.05f)
                return away.normalized;

            // A centered pass still parts the foliage to one side of the player's path.
            float side = Mathf.Abs(lateralDistance) > .045f
                ? Mathf.Sign(lateralDistance)
                : Mathf.Sign(Mathf.Sin(root.x * 17.7f + root.y * 11.9f + 1f));
            return (sideways * side + away.normalized * .40f).normalized;
        }

        public void Reset()
        {
            if (animated != null)
            {
                if (filter != null)
                    filter.sharedMesh = source;
                UnityEngine.Object.Destroy(animated);
                animated = null;
            }
            offset = speed = direction = Vector2.zero;
            spread = 0f;
            foreach (MovingPart part in movingParts)
                part.Reset();
        }
    }

    private sealed class MovingPart
    {
        private readonly Transform visual;
        private readonly FloraPrefabParts.Part part;
        private readonly Vector3 restPosition;
        private readonly Quaternion restRotation;
        private readonly Vector3 restScale;
        private readonly Vector3 wobbleAxis;
        private readonly Vector3 wobbleLift;
        private readonly float wobbleFrequency;
        private Vector2 wobble;
        private Vector2 wobbleSpeed;

        public MovingPart(FloraPrefabParts.Part part, int index)
        {
            this.part = part;
            visual = part.renderer.transform;
            restPosition = visual.localPosition;
            restRotation = visual.localRotation;
            restScale = visual.localScale;
            float phase = index * 2.4f + .7f;
            wobbleAxis = new Vector3(Mathf.Cos(phase), .3f, Mathf.Sin(phase)).normalized;
            wobbleLift = visual.parent.InverseTransformVector(
                new Vector3(Mathf.Sin(phase) * .045f, .045f, Mathf.Cos(phase) * .045f));
            wobbleFrequency = 2.1f + .85f * Mathf.Abs(Mathf.Sin(phase));
        }

        public bool Animate(Vector3 localOffset, float deltaTime, float influence, float spread)
        {
            if (visual == null)
                return false;

            Vector3 position = restPosition + localOffset * part.bendWeight + part.localDrift * spread;
            if (part.motion == FloraPrefabParts.Motion.Seed)
            {
                visual.localPosition = position;
                return false;
            }

            var target = new Vector2(Mathf.Clamp01(influence * 1.65f), 0f);
            SpringStep(ref wobble, ref wobbleSpeed, target, deltaTime, wobbleFrequency, .29f);
            float amount = Mathf.Clamp(wobble.x, -.26f, 1.28f);
            bool cloud = part.motion == FloraPrefabParts.Motion.Cloud;
            Quaternion tilt = Quaternion.AngleAxis(amount * (cloud ? 21f : 16f), wobbleAxis);
            visual.SetLocalPositionAndRotation(position + wobbleLift * amount, tilt * restRotation);
            if (cloud)
            {
                float squash = amount * .065f;
                visual.localScale = Vector3.Scale(restScale, new Vector3(1f + squash * .5f, 1f - squash, 1f + squash * .5f));
            }
            return wobble.sqrMagnitude > .000009f || wobbleSpeed.sqrMagnitude > .0004f;
        }

        public void Reset()
        {
            wobble = wobbleSpeed = Vector2.zero;
            if (visual != null)
            {
                visual.SetLocalPositionAndRotation(restPosition, restRotation);
                visual.localScale = restScale;
            }
        }
    }
}
