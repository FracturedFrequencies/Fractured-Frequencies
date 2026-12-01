using System;
using UnityEngine;

namespace FracturedFrequencies.Pattern {
    /// <summary>
    /// A portable resonance ("key"): the notes of a chord plus its colour.
    /// It is plain data, so it can be taken from one ChladniField, carried by the player
    /// (ResonanceCarrier) and inserted into another field, which then shows the same figure.
    /// </summary>
    [Serializable]
    public class ChladniPattern {
        public string name = "C major";
        [Tooltip("MIDI note numbers (60 = C4, 69 = A4 = 440 Hz). The first note is the root.")]
        public int[] notes = { 60, 64, 67 };
        public Color tint = Color.white;

        public ChladniPattern() { }

        public ChladniPattern(string name, Color tint, params int[] notes) {
            this.name = name;
            this.tint = tint;
            this.notes = notes;
        }

        public bool IsEmpty => notes == null || notes.Length == 0;

        public ChladniPattern Clone() {
            return new ChladniPattern(name, tint, notes == null ? new int[0] : (int[])notes.Clone());
        }

        /// <summary>Same chord = same set of pitch classes (octave and order do not matter).</summary>
        public bool Matches(ChladniPattern other) {
            if (other == null || IsEmpty || other.IsEmpty) return false;
            return PitchClassMask() == other.PitchClassMask();
        }

        private int PitchClassMask() {
            int mask = 0;
            foreach (int n in notes) mask |= 1 << (((n % 12) + 12) % 12);
            return mask;
        }

        /// <summary>Key for caching sounds.</summary>
        public string NotesKey => IsEmpty ? "" : string.Join(",", notes);

        public override string ToString() => name;
    }
}
