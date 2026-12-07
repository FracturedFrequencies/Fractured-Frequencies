using System.Collections.Generic;
using FracturedFrequencies.Pattern;
using UnityEngine;

namespace FracturedFrequencies.Inventory.UI {
    /// <summary>
    /// Small picture of a key's Chladni figure for the UI, drawn on the CPU with the same formula
    /// as the ChladniPlate shader, in the key's colour. Cached per chord + colour.
    /// </summary>
    public static class ChladniIcon {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(ChladniPattern key, int size = 128) {
            if (key == null || key.IsEmpty) return null;
            string id = key.NotesKey + "#" + ColorUtility.ToHtmlStringRGB(key.tint) + "@" + size;
            if (Cache.TryGetValue(id, out var cached) && cached != null) return cached;

            var fig = ChladniShapes.FromChord(key);
            var tint = new Color(key.tint.r, key.tint.g, key.tint.b, 1f);
            var core = Color.Lerp(tint, Color.white, 0.65f);
            const float lineWidth = 0.015f, glowWidth = 0.05f, glowStrength = 0.8f;
            float aa = 1.5f / size;

            var px = new Color[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float nu = fig.n * Mathf.PI * u, mu = fig.m * Mathf.PI * u;
                    float nv = fig.n * Mathf.PI * v, mv = fig.m * Mathf.PI * v;
                    float f = fig.a * Mathf.Sin(nu) * Mathf.Sin(mv) + fig.b * Mathf.Sin(mu) * Mathf.Sin(nv);
                    float dfu = Mathf.PI * (fig.a * fig.n * Mathf.Cos(nu) * Mathf.Sin(mv) + fig.b * fig.m * Mathf.Cos(mu) * Mathf.Sin(nv));
                    float dfv = Mathf.PI * (fig.a * fig.m * Mathf.Sin(nu) * Mathf.Cos(mv) + fig.b * fig.n * Mathf.Sin(mu) * Mathf.Cos(nv));
                    float dist = Mathf.Abs(f) / Mathf.Max(new Vector2(dfu, dfv).magnitude, 1e-3f);

                    // Round icon: fade out towards a circle (also hides the plate border, which is a nodal line).
                    float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                    float fade = 1f - Smoothstep(0.72f, 0.98f, r);
                    float line = (1f - Smoothstep(lineWidth - aa, lineWidth + aa, dist)) * fade;
                    float glow = Mathf.Exp(-(dist / glowWidth) * (dist / glowWidth)) * glowStrength * fade;
                    float alpha = Mathf.Max(line, glow);

                    Color rgb = Color.Lerp(tint, core, alpha > 0f ? line / alpha : 0f);
                    rgb.a = alpha;
                    px[y * size + x] = rgb;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "Chladni Icon " + key.name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            Cache[id] = tex;
            return tex;
        }

        private static readonly Dictionary<string, Texture2D> BloomCache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Wide, soft halo around the figure's lines, drawn additively over the icon so the pattern
        /// looks like it is glowing brightly (the UI is drawn after post-processing, so there is no real bloom).
        /// </summary>
        public static Texture2D GetBloom(ChladniPattern key, int size = 96) {
            if (key == null || key.IsEmpty) return null;
            string id = key.NotesKey + "#" + ColorUtility.ToHtmlStringRGB(key.tint) + "@" + size;
            if (BloomCache.TryGetValue(id, out var cached) && cached != null) return cached;

            var fig = ChladniShapes.FromChord(key);
            var tint = Color.Lerp(new Color(key.tint.r, key.tint.g, key.tint.b, 1f), Color.white, 0.35f);
            const float haloWidth = 0.075f, coreWidth = 0.02f;

            var px = new Color[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float nu = fig.n * Mathf.PI * u, mu = fig.m * Mathf.PI * u;
                    float nv = fig.n * Mathf.PI * v, mv = fig.m * Mathf.PI * v;
                    float f = fig.a * Mathf.Sin(nu) * Mathf.Sin(mv) + fig.b * Mathf.Sin(mu) * Mathf.Sin(nv);
                    float dfu = Mathf.PI * (fig.a * fig.n * Mathf.Cos(nu) * Mathf.Sin(mv) + fig.b * fig.m * Mathf.Cos(mu) * Mathf.Sin(nv));
                    float dfv = Mathf.PI * (fig.a * fig.m * Mathf.Sin(nu) * Mathf.Cos(mv) + fig.b * fig.n * Mathf.Sin(mu) * Mathf.Cos(nv));
                    float dist = Mathf.Abs(f) / Mathf.Max(new Vector2(dfu, dfv).magnitude, 1e-3f);

                    float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                    float fade = 1f - Smoothstep(0.7f, 1f, r);
                    float halo = Mathf.Exp(-(dist / haloWidth) * (dist / haloWidth)) * 0.6f;
                    float hot = Mathf.Exp(-(dist / coreWidth) * (dist / coreWidth));
                    float a = Mathf.Clamp01(halo + hot) * fade;

                    Color rgb = Color.Lerp(tint, Color.white, hot * 0.6f);
                    rgb.a = a;
                    px[y * size + x] = rgb;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "Chladni Bloom " + key.name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            BloomCache[id] = tex;
            return tex;
        }

        private static float Smoothstep(float a, float b, float x) {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
