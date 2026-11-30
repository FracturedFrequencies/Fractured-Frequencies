using System.Collections.Generic;
using UnityEngine;

public class GroundPattern : MonoBehaviour
{
    private const float FootprintSampleSpacing = 0.1f;

    private Vector3 center;
    private Quaternion rotation;
    private float size;
    private int n;
    private int m;
    private float a;
    private float b;
    private float density;
    private bool invertedDensity;
    private Renderer[] patternRenderers;
    private MaterialPropertyBlock patternPropertyBlock;
    private readonly HashSet<Entity> entitiesWarnedAboutMissingColliders =
        new HashSet<Entity>();

    public Vector3 Center
    {
        get { return center; }
    }

    public void Initialize(
        Vector3 center,
        float size,
        float height,
        Quaternion rotation,
        Color patternColor,
        int n,
        int m,
        float a,
        float b,
        float density,
        bool invertedDensity,
        Material patternMaterial)
    {
        this.center = center;
        this.size = size;
        this.rotation = rotation;
        this.n = n;
        this.m = m;
        this.a = a;
        this.b = b;
        this.density = Mathf.Clamp01(density);
        this.invertedDensity = invertedDensity;

        transform.SetPositionAndRotation(
            center + Vector3.up * (height * 0.5f),
            rotation);
        transform.position += Vector3.up * GetHeightVariation(center);
        transform.localScale = new Vector3(size, height, size);

        patternRenderers = GetComponentsInChildren<Renderer>(true);
        patternPropertyBlock = new MaterialPropertyBlock();

        foreach (Renderer renderer in patternRenderers)
        {
            if (patternMaterial != null)
            {
                renderer.sharedMaterial = patternMaterial;
            }

            renderer.GetPropertyBlock(patternPropertyBlock);
            patternPropertyBlock.SetColor("_BaseColor", patternColor);
            patternPropertyBlock.SetFloat("_N", n);
            patternPropertyBlock.SetFloat("_M", m);
            patternPropertyBlock.SetFloat("_A", a);
            patternPropertyBlock.SetFloat("_B", b);
            patternPropertyBlock.SetFloat("_Density", this.density);
            patternPropertyBlock.SetFloat("_InvertedDensity", invertedDensity ? 1f : 0f);
            renderer.SetPropertyBlock(patternPropertyBlock);
        }
    }

    public void SetDensity(float density)
    {
        this.density = Mathf.Clamp01(density);

        if (patternRenderers == null || patternPropertyBlock == null)
        {
            return;
        }

        foreach (Renderer renderer in patternRenderers)
        {
            renderer.GetPropertyBlock(patternPropertyBlock);
            patternPropertyBlock.SetFloat("_Density", this.density);
            renderer.SetPropertyBlock(patternPropertyBlock);
        }
    }

    public void SetPlacement(Vector3 center, Quaternion rotation, float height)
    {
        this.center = center;
        this.rotation = rotation;
        transform.SetPositionAndRotation(
            center + Vector3.up * (height * 0.5f),
            rotation);
        transform.position += Vector3.up * GetHeightVariation(center);
    }

    public bool IsInsidePatternArea(Vector3 point)
    {
        Vector3 localPoint = Quaternion.Inverse(rotation) * (point - center);

        if (Mathf.Abs(localPoint.x) > size * 0.5f
            || Mathf.Abs(localPoint.z) > size * 0.5f)
        {
            return false;
        }

        Vector2 coordinates = new Vector2(
            Mathf.Clamp01(localPoint.x / size + 0.5f),
            Mathf.Clamp01(localPoint.z / size + 0.5f));
        float functionValue = a * Mathf.Cos(n * Mathf.PI * coordinates.x)
            * Mathf.Cos(m * Mathf.PI * coordinates.y)
            + b * Mathf.Cos(m * Mathf.PI * coordinates.x)
            * Mathf.Cos(n * Mathf.PI * coordinates.y);

        return IsInDensity(functionValue, density, invertedDensity);
    }

    public List<Entity> GetEntitiesInside()
    {
        Entity[] entities = FindObjectsByType<Entity>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        List<Entity> entitiesInside = new List<Entity>();

        foreach (Entity entity in entities)
        {
            if (IsEntityInsidePatternArea(entity))
            {
                entitiesInside.Add(entity);
            }
        }

        return entitiesInside;
    }

    private bool IsEntityInsidePatternArea(Entity entity)
    {
        Collider[] colliders = entity.GetComponentsInChildren<Collider>();
        bool hasBodyCollider = false;

        foreach (Collider collider in colliders)
        {
            if (collider == null || !collider.enabled || collider.isTrigger)
            {
                continue;
            }

            hasBodyCollider = true;
            if (IsColliderFootprintInsidePatternArea(collider))
            {
                return true;
            }
        }

        if (!hasBodyCollider && entitiesWarnedAboutMissingColliders.Add(entity))
        {
            Debug.LogWarning(
                "Ground pattern cannot test entity overlap because it has no enabled non-trigger collider.",
                entity);
        }

        return false;
    }

    private bool IsColliderFootprintInsidePatternArea(Collider collider)
    {
        Bounds bounds = collider.bounds;
        int xSteps = Mathf.Max(
            1,
            Mathf.CeilToInt(bounds.size.x / FootprintSampleSpacing));
        int zSteps = Mathf.Max(
            1,
            Mathf.CeilToInt(bounds.size.z / FootprintSampleSpacing));

        for (int xIndex = 0; xIndex <= xSteps; xIndex++)
        {
            float x = Mathf.Lerp(
                bounds.min.x,
                bounds.max.x,
                (float)xIndex / xSteps);

            for (int zIndex = 0; zIndex <= zSteps; zIndex++)
            {
                float z = Mathf.Lerp(
                    bounds.min.z,
                    bounds.max.z,
                    (float)zIndex / zSteps);
                Vector3 samplePoint = new Vector3(x, bounds.center.y, z);

                if (collider.ClosestPoint(samplePoint) != samplePoint)
                {
                    continue;
                }

                if (IsInsidePatternArea(samplePoint))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsInDensity(float value, float density, bool inverted)
    {
        if (density <= 0f)
        {
            return false;
        }

        if (density >= 1f)
        {
            return true;
        }

        float threshold = inverted ? density : 1f - density;
        return inverted
            ? value >= -threshold && value <= threshold
            : value <= -threshold || value >= threshold;
    }

    private static float GetHeightVariation(Vector3 worldPosition)
    {
        return Mathf.Sin(
            worldPosition.x * 12.9898f
            + worldPosition.z * 78.233f) * 0.001f;
    }
}
