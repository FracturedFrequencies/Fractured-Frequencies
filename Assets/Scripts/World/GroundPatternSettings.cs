using UnityEngine;

[System.Serializable]
public struct GroundPatternSettings
{
    [Min(0.01f)] public float size;
    [Min(0)] public int n;
    [Min(0)] public int m;
    public float a;
    public float b;
    [Range(0f, 1f)] public float density;
    public bool invertedDensity;
}
