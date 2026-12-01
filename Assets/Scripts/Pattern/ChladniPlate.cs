using System;
using System.Collections.Generic;
using UnityEngine;

namespace FracturedFrequencies.Pattern {
    /// <summary>
    /// Shows a Chladni figure on a flat plate with the ChladniPlate shader (no particles).
    /// Cycles through a list of shapes and blends N, M, A, B smoothly between them.
    /// Put it on a Plane (10 x 10 m, same as a room floor) that uses the ChladniPlate material.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class ChladniPlate : MonoBehaviour {
        [Serializable]
        public struct Shape {
            public string name;
            [Tooltip("Mode number along X (whole numbers give clean, symmetric figures).")]
            public float n;
            [Tooltip("Mode number along Z.")]
            public float m;
            [Tooltip("Weight of the first term. Only the ratio A : B changes the figure.")]
            public float a;
            [Tooltip("Weight of the second term.")]
            public float b;

            public Shape(string name, float n, float m, float a, float b) {
                this.name = name;
                this.n = n;
                this.m = m;
                this.a = a;
                this.b = b;
            }
        }

        [SerializeField] private List<Shape> shapes = DefaultShapes();

        [Header("Playback")]
        [SerializeField] private bool autoPlay = true;
        [SerializeField] private bool loop = true;
        [SerializeField, Min(0)] private int startIndex = 0;
        [SerializeField, Min(0.1f)] private float holdSeconds = 4f;
        [SerializeField, Min(0.1f)] private float transitionSeconds = 3.5f;

        /// <summary>Raised when a transition has finished and the plate shows shape [index].</summary>
        public event Action<int> ShapeReached;

        public int CurrentIndex => target;
        public bool IsTransitioning => moving;
        public Shape CurrentValues => current;
        public IReadOnlyList<Shape> Shapes => shapes;

        private static readonly int IdN = Shader.PropertyToID("_N");
        private static readonly int IdM = Shader.PropertyToID("_M");
        private static readonly int IdA = Shader.PropertyToID("_A");
        private static readonly int IdB = Shader.PropertyToID("_B");
        private static readonly int IdAgitation = Shader.PropertyToID("_Agitation");

        private Renderer rend;
        private MaterialPropertyBlock block;
        private Shape current, from;
        private int target;
        private float timer;
        private bool moving;

        private void OnEnable() {
            if (shapes == null || shapes.Count == 0) shapes = DefaultShapes();
            Snap(startIndex);
        }

        private void OnValidate() {
            // Preview the start shape in the editor while tweaking values.
            if (!Application.isPlaying && isActiveAndEnabled && shapes != null && shapes.Count > 0)
                Snap(startIndex);
        }

        private void Update() {
            if (!Application.isPlaying || shapes.Count == 0) return;

            if (moving) {
                timer += Time.deltaTime / transitionSeconds;
                float t = Mathf.Clamp01(timer);
                current = Lerp(from, shapes[target], Smootherstep(t));
                float agitation = Mathf.Sin(Mathf.PI * t); // sand is loosest in the middle of a change

                if (timer >= 1f) {
                    current = shapes[target];
                    moving = false;
                    timer = 0f;
                    agitation = 0f;
                    Apply(agitation);
                    ShapeReached?.Invoke(target);
                    return;
                }
                Apply(agitation);
            } else if (autoPlay && shapes.Count > 1) {
                timer += Time.deltaTime;
                if (timer >= holdSeconds) Next();
            }
        }

        /// <summary>Blend to the next shape in the list.</summary>
        public void Next() {
            if (!loop && target >= shapes.Count - 1) return;
            GoTo((target + 1) % shapes.Count);
        }

        /// <summary>Blend to the previous shape in the list.</summary>
        public void Previous() {
            if (!loop && target <= 0) return;
            GoTo((target - 1 + shapes.Count) % shapes.Count);
        }

        /// <summary>Blend smoothly to shape [index]. Also works in the middle of another transition.</summary>
        public void GoTo(int index) {
            if (shapes.Count == 0) return;
            from = current;
            target = Mathf.Clamp(index, 0, shapes.Count - 1);
            timer = 0f;
            moving = true;
        }

        /// <summary>Show shape [index] immediately, without a transition.</summary>
        public void Snap(int index) {
            if (shapes == null || shapes.Count == 0) return;
            target = Mathf.Clamp(index, 0, shapes.Count - 1);
            current = shapes[target];
            timer = 0f;
            moving = false;
            Apply(0f);
        }

        private void Apply(float agitation) {
            if (rend == null) rend = GetComponent<Renderer>();
            if (block == null) block = new MaterialPropertyBlock();
            rend.GetPropertyBlock(block);
            block.SetFloat(IdN, current.n);
            block.SetFloat(IdM, current.m);
            block.SetFloat(IdA, current.a);
            block.SetFloat(IdB, current.b);
            block.SetFloat(IdAgitation, agitation);
            rend.SetPropertyBlock(block);
        }

        private static Shape Lerp(Shape x, Shape y, float t) {
            return new Shape(y.name,
                Mathf.Lerp(x.n, y.n, t), Mathf.Lerp(x.m, y.m, t),
                Mathf.Lerp(x.a, y.a, t), Mathf.Lerp(x.b, y.b, t));
        }

        private static float Smootherstep(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        /// <summary>Ten hand-picked figures, ordered from simple to complex so each step is a small change.</summary>
        private static List<Shape> DefaultShapes() {
            return new List<Shape> {
                new Shape("Four Petals", 1, 5, 1, 1),
                new Shape("Twin Rings", 2, 5, 1, -1),
                new Shape("Cross Arches", 3, 5, 1, -1),
                new Shape("Hex Rings", 3, 7, 1, 1),
                new Shape("Centre Cross Flower", 5, 7, 0.6f, 1),
                new Shape("Diagonal Chain", 4, 7, 1, -1),
                new Shape("Diamond Lattice", 5, 8, 1, -1),
                new Shape("Dot Grid", 4, 9, 1, 1),
                new Shape("Starburst", 6, 9, 1, -1),
                new Shape("Ripples", 7, 9, 1, 1),
            };
        }
    }
}
