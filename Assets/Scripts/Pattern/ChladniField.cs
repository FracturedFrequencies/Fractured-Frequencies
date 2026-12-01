using System;
using System.Collections.Generic;
using UnityEngine;

namespace FracturedFrequencies.Pattern {
    /// <summary>
    /// A plate that can hold one key (ChladniPattern = chord + colour) and shows its Chladni figure.
    /// - Take(): the key leaves the field, the field fades back to a neutral, faint state.
    /// - Insert(key): an empty field takes the key and shows the same figure as the field it came from.
    /// Put it on a Plane / Quad that uses the ChladniPlate material.
    /// Do NOT add ChladniPlate to the same object (both would drive the same material values).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class ChladniField : MonoBehaviour {
        /// <summary>All active fields, used by KeyInteractor to find the nearest one.</summary>
        public static readonly List<ChladniField> All = new List<ChladniField>();

        [Header("Key")]
        [Tooltip("Off = the field starts empty and waits for a key.")]
        [SerializeField] private bool startsWithKey = true;
        [SerializeField] private ChladniPattern startKey = new ChladniPattern("C major", new Color(0.4f, 0.8f, 1f), 60, 64, 67);

        [Header("Rules")]
        [SerializeField] private bool canTake = true;
        [SerializeField] private bool canInsert = true;

        [Header("Look")]
        [Tooltip("Line colour of an empty field. Low alpha = only faint sand is left.")]
        [SerializeField] private Color emptyColor = new Color(0.7f, 0.7f, 0.7f, 0.15f);
        [SerializeField, Range(0f, 1f)] private float emptyAgitation = 0.7f;
        [SerializeField, Range(0f, 1f)] private float glowStrength = 0.35f;
        [SerializeField, Min(0.05f)] private float transitionSeconds = 1.5f;

        public event Action<ChladniField, ChladniPattern> KeyTaken;
        public event Action<ChladniField, ChladniPattern> KeyInserted;

        public ChladniPattern Current { get; private set; }
        public bool HasKey => Current != null && !Current.IsEmpty;
        public bool CanTake => canTake && HasKey;
        public bool CanInsert => canInsert && !HasKey;

        private static readonly int IdN = Shader.PropertyToID("_N");
        private static readonly int IdM = Shader.PropertyToID("_M");
        private static readonly int IdA = Shader.PropertyToID("_A");
        private static readonly int IdB = Shader.PropertyToID("_B");
        private static readonly int IdAgitation = Shader.PropertyToID("_Agitation");
        private static readonly int IdLineColor = Shader.PropertyToID("_LineColor");
        private static readonly int IdGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int IdGlowStrength = Shader.PropertyToID("_GlowStrength");

        private Renderer rend;
        private MaterialPropertyBlock block;

        // What is on screen now, and the blend from -> to.
        private ChladniShapes.Figure shownFigure, fromFigure, toFigure;
        private Color shownColor, fromColor, toColor;
        private float shownAgitation, fromAgitation, toAgitation;
        private float blend = 1f;

        private void OnEnable() {
            if (!All.Contains(this)) All.Add(this);
            rend = GetComponent<Renderer>();
            if (Application.isPlaying && GetComponent<ChladniPlate>() != null)
                Debug.LogWarning("ChladniField and ChladniPlate are on the same object; remove ChladniPlate.", this);
            ResetToStart();
        }

        private void OnDisable() {
            All.Remove(this);
        }

        private void OnValidate() {
            // Preview the start state in the editor.
            if (!Application.isPlaying && isActiveAndEnabled) ResetToStart();
        }

        private void Update() {
            if (!Application.isPlaying || blend >= 1f) return;
            blend = Mathf.Min(1f, blend + Time.deltaTime / transitionSeconds);
            Apply();
        }

        /// <summary>Removes the key from the field and returns it (null if there is nothing to take).</summary>
        public ChladniPattern Take() {
            if (!CanTake) return null;
            ChladniPattern key = Current;
            Current = null;
            BlendToState();
            KeyTaken?.Invoke(this, key);
            return key;
        }

        /// <summary>Puts a key into an empty field. Returns false if the field does not accept it.</summary>
        public bool Insert(ChladniPattern key) {
            if (!CanInsert || key == null || key.IsEmpty) return false;
            Current = key.Clone();
            BlendToState();
            KeyInserted?.Invoke(this, Current);
            return true;
        }

        /// <summary>Distance on the ground from a point to the edge of the plate (0 when standing on it).</summary>
        public float FlatDistanceTo(Vector3 point) {
            if (rend == null) rend = GetComponent<Renderer>();
            Bounds b = rend.bounds;
            float dx = Mathf.Max(0f, Mathf.Abs(point.x - b.center.x) - b.extents.x);
            float dz = Mathf.Max(0f, Mathf.Abs(point.z - b.center.z) - b.extents.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void ResetToStart() {
            Current = startsWithKey && startKey != null && !startKey.IsEmpty ? startKey.Clone() : null;
            SetTargets(HasKey ? ChladniShapes.FromChord(Current) : ChladniShapes.Neutral);
            fromFigure = toFigure;
            fromColor = toColor;
            fromAgitation = toAgitation;
            blend = 1f;
            Apply();
        }

        private void BlendToState() {
            // An emptied field keeps its last figure and just fades / loosens in place.
            SetTargets(HasKey ? ChladniShapes.FromChord(Current) : shownFigure);
            fromFigure = shownFigure;
            fromColor = shownColor;
            fromAgitation = shownAgitation;
            blend = 0f;
            if (!Application.isPlaying) { blend = 1f; Apply(); }
        }

        private void SetTargets(ChladniShapes.Figure figure) {
            toFigure = figure;
            toColor = HasKey ? new Color(Current.tint.r, Current.tint.g, Current.tint.b, 1f) : emptyColor;
            toAgitation = HasKey ? 0f : emptyAgitation;
        }

        private void Apply() {
            float t = blend * blend * blend * (blend * (blend * 6f - 15f) + 10f); // smootherstep
            shownFigure = ChladniShapes.Figure.Lerp(fromFigure, toFigure, t);
            shownColor = Color.Lerp(fromColor, toColor, t);
            shownAgitation = Mathf.Max(Mathf.Lerp(fromAgitation, toAgitation, t), Mathf.Sin(Mathf.PI * blend));

            if (rend == null) rend = GetComponent<Renderer>();
            if (block == null) block = new MaterialPropertyBlock();
            rend.GetPropertyBlock(block);
            block.SetFloat(IdN, shownFigure.n);
            block.SetFloat(IdM, shownFigure.m);
            block.SetFloat(IdA, shownFigure.a);
            block.SetFloat(IdB, shownFigure.b);
            block.SetFloat(IdAgitation, shownAgitation);
            block.SetColor(IdLineColor, shownColor);
            block.SetColor(IdGlowColor, new Color(shownColor.r, shownColor.g, shownColor.b, 1f));
            block.SetFloat(IdGlowStrength, glowStrength * shownColor.a);
            rend.SetPropertyBlock(block);
        }
    }
}
