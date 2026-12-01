using System.Collections.Generic;
using UnityEngine;

namespace FracturedFrequencies.Pattern {
    /// <summary>
    /// Combines several keys into a new one: the chord is all their notes together, the colour is their blend,
    /// the name joins their short names ("C major" + "A minor" -> "C+Am").
    /// The result shows a new Chladni figure because ChladniShapes looks at every note of the chord.
    /// </summary>
    public static class KeyCombiner {
        /// <summary>Returns the combined key, or null if fewer than 2 keys or the result is not a new chord.</summary>
        public static ChladniPattern Combine(IReadOnlyList<ChladniPattern> parts) {
            if (parts == null || parts.Count < 2) return null;

            var notes = new SortedSet<int>();
            var names = new List<string>();
            Color sum = Color.black;
            foreach (ChladniPattern part in parts) {
                if (part == null || part.IsEmpty) return null;
                foreach (int note in part.notes) notes.Add(note);
                names.Add(Short(part.name));
                sum += new Color(part.tint.r, part.tint.g, part.tint.b, 1f);
            }

            var result = new ChladniPattern(string.Join("+", names), Vivid(sum / parts.Count), new List<int>(notes).ToArray());

            // Only a chord that differs from every ingredient is a new key (e.g. C major + C major is not).
            foreach (ChladniPattern part in parts)
                if (result.Matches(part)) return null;
            return result;
        }

        /// <summary>"C major" -> "C", "A minor" -> "Am", anything else stays as it is.</summary>
        public static string Short(string name) {
            if (string.IsNullOrEmpty(name)) return "?";
            if (name.EndsWith(" major")) return name.Substring(0, name.Length - 6);
            if (name.EndsWith(" minor")) return name.Substring(0, name.Length - 6) + "m";
            return name;
        }

        private static readonly string[] NoteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>Note names of a key in rising order, e.g. "G · C · E · A".</summary>
        public static string NotesText(ChladniPattern key, string separator = "  ·  ") {
            if (key == null || key.IsEmpty) return "";
            var sorted = new List<int>(key.notes);
            sorted.Sort();
            var seen = new HashSet<int>();
            var parts = new List<string>();
            foreach (int note in sorted) {
                int pc = ((note % 12) + 12) % 12;
                if (seen.Add(pc)) parts.Add(NoteNames[pc]);
            }
            return string.Join(separator, parts);
        }

        // Averaging colours makes them grey; push saturation and brightness back up.
        private static Color Vivid(Color c) {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.25f + 0.05f), Mathf.Max(v, 0.9f));
        }
    }
}
