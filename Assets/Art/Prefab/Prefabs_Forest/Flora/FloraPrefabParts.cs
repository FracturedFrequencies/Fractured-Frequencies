using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter))]
public sealed class FloraPrefabParts : MonoBehaviour
{
    public enum Motion { Orb, Seed, Cloud }

    [Serializable]
    public struct Part
    {
        public MeshRenderer renderer;
        public Motion motion;
        [Range(0f, 1f)] public float bendWeight;
        public Vector3 localDrift;

        public Part(MeshRenderer renderer, Motion motion, float bendWeight, Vector3 localDrift)
        {
            this.renderer = renderer;
            this.motion = motion;
            this.bendWeight = bendWeight;
            this.localDrift = localDrift;
        }
    }

    [SerializeField] private Part[] movingParts = Array.Empty<Part>();
    [SerializeField, HideInInspector] private int[] anchoredVertices = Array.Empty<int>();

    public ReadOnlySpan<Part> MovingParts => movingParts;
    public ReadOnlySpan<int> AnchoredVertices => anchoredVertices;

#if UNITY_EDITOR
    public void SetParts(Part[] parts, int[] anchors)
    {
        movingParts = parts;
        anchoredVertices = anchors;
    }
#endif
}
