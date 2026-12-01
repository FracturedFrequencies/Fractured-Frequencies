using System.Collections.Generic;
using UnityEngine;

namespace FracturedFrequencies.Pattern {
    /// <summary>
    /// Turns a chord into Chladni figure parameters (N, M, A, B for the ChladniPlate shader).
    /// The figure depends only on the chord, so the same key always shows the same figure on every field.
    /// </summary>
    public static class ChladniShapes {
        public struct Figure {
            public float n, m, a, b;

            public Figure(float n, float m, float a, float b) {
                this.n = n;
                this.m = m;
                this.a = a;
                this.b = b;
            }

            public static Figure Lerp(Figure x, Figure y, float t) {
                return new Figure(Mathf.Lerp(x.n, y.n, t), Mathf.Lerp(x.m, y.m, t),
                                  Mathf.Lerp(x.a, y.a, t), Mathf.Lerp(x.b, y.b, t));
            }
        }

        /// <summary>Shown by a field that starts empty.</summary>
        public static readonly Figure Neutral = new Figure(1f, 2f, 1f, -1f);

        /// <summary>
        /// Chord shape (intervals above the root) picks N and M, the root note picks A and B.
        /// Example: C major (0, 4, 7) -> N = 4, M = 7. Chords with 4+ notes (combined keys) use the highest
        /// interval for M and a different A / B, so they never look like one of their ingredients.
        /// </summary>
        public static Figure FromChord(ChladniPattern key) {
            if (key == null || key.IsEmpty) return Neutral;

            int rootNote = key.notes[0];
            int root = Mod12(rootNote);

            var intervals = new List<int>();
            foreach (int note in key.notes) {
                int interval = Mod12(note - rootNote);
                if (!intervals.Contains(interval)) intervals.Add(interval);
            }
            intervals.Sort(); // intervals[0] is always 0 (the root)

            int n = intervals.Count > 1 ? intervals[1] : 1 + root % 5;
            int m = intervals.Count > 2 ? intervals[intervals.Count - 1] : n + 2;
            n = Mathf.Clamp(n, 1, 11);
            m = Mathf.Clamp(m, 1, 11);
            if (m == n) m++; // N == M can cancel to an empty plate

            float a = Mathf.Lerp(0.5f, 1f, root / 11f);
            float b = root % 2 == 0 ? 1f : -1f;
            if (intervals.Count > 3) {
                a = Mathf.Lerp(0.5f, 1f, ((root + 5 * intervals.Count) % 12) / 11f);
                b = -b;
            }
            return new Figure(n, m, a, b);
        }

        private static int Mod12(int x) => ((x % 12) + 12) % 12;
    }
}
