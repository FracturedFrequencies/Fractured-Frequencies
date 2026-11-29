using System.Collections.Generic;
using UnityEngine;

public class GroundPattern : MonoBehaviour
{
    private Vector3 center;
    private Quaternion rotation;
    private float size;
    private int n;
    private int m;
    private float a;
    private float b;
    private float density;
    private bool invertedDensity;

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

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();

        foreach (Renderer renderer in renderers)
        {
            if (patternMaterial != null)
            {
                renderer.sharedMaterial = patternMaterial;
            }

            renderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor("_BaseColor", patternColor);
            propertyBlock.SetFloat("_N", n);
            propertyBlock.SetFloat("_M", m);
            propertyBlock.SetFloat("_A", a);
            propertyBlock.SetFloat("_B", b);
            propertyBlock.SetFloat("_Density", this.density);
            propertyBlock.SetFloat("_InvertedDensity", invertedDensity ? 1f : 0f);
            renderer.SetPropertyBlock(propertyBlock);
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
            if (IsInsidePatternArea(entity.transform.position))
            {
                entitiesInside.Add(entity);
            }
        }

        return entitiesInside;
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
