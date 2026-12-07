using UnityEngine;

namespace FracturedFrequencies.Inventory.UI {
    /// <summary>
    /// Sprites for the UI, drawn once in code so no image assets are needed.
    /// All are white; tint them with Image.color.
    /// </summary>
    public static class UIShapes {
        private const int Size = 128;

        private static Sprite circle, ring, softGlow, vignette, fadeLine, roundedRect;
        private static Sprite diamond;

        /// <summary>Filled, anti-aliased circle.</summary>
        public static Sprite Circle => circle != null ? circle : circle = Disc(0f, "UI Circle");
        /// <summary>Thin circle outline.</summary>
        public static Sprite Ring => ring != null ? ring : ring = Disc(2.5f, "UI Ring");
        /// <summary>Soft round glow, bright in the middle and fading to nothing.</summary>
        public static Sprite SoftGlow => softGlow != null ? softGlow : softGlow = Radial("UI Soft Glow", r => {
            float a = 1f - Mathf.Clamp01(r);
            return a * a * a;
        });
        /// <summary>Clear in the middle, dark towards the edges. Stretch it over the screen.</summary>
        public static Sprite Vignette => vignette != null ? vignette : vignette = Radial("UI Vignette", r => {
            float t = Mathf.Clamp01((r - 0.25f) / 1.0f);
            return Mathf.Lerp(0.25f, 1f, t * t * (3f - 2f * t));
        });
        /// <summary>Horizontal line that fades out at both ends.</summary>
        public static Sprite FadeLine => fadeLine != null ? fadeLine : fadeLine = MakeFadeLine();
        /// <summary>Kept for compatibility: a 9-sliced rounded rectangle.</summary>
        public static Sprite RoundedRect => roundedRect != null ? roundedRect : roundedRect = MakeRoundedRect();
        /// <summary>Filled diamond for cooldown indicators.</summary>
        public static Sprite Diamond => diamond != null ? diamond : diamond = MakeDiamond();

        private static Sprite Disc(float thickness, string name) {
            var tex = NewTexture(name, Size, Size);
            var px = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude - (half - 1f); // < 0 inside
                    float a = thickness > 0f
                        ? Mathf.Clamp01(0.5f - (Mathf.Abs(d + thickness * 0.5f) - thickness * 0.5f))
                        : Mathf.Clamp01(0.5f - d);
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            return Finish(tex, px, Vector4.zero);
        }

        private static Sprite Radial(string name, System.Func<float, float> alphaAtRadius) {
            var tex = NewTexture(name, Size, Size);
            var px = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAtRadius(r)) * 255f));
                }
            }
            return Finish(tex, px, Vector4.zero);
        }

        private static Sprite MakeFadeLine() {
            const int w = 256, h = 4;
            var tex = NewTexture("UI Fade Line", w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) {
                for (int x = 0; x < w; x++) {
                    float a = Mathf.Sin(Mathf.PI * (x + 0.5f) / w);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            }
            return Finish(tex, px, Vector4.zero);
        }

        private static Sprite MakeRoundedRect() {
            const int s = 64, radius = 16;
            var tex = NewTexture("UI Rounded Rect", s, s);
            var px = new Color32[s * s];
            float half = s * 0.5f;
            for (int y = 0; y < s; y++) {
                for (int x = 0; x < s; x++) {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }
            return Finish(tex, px, new Vector4(radius, radius, radius, radius));
        }

        private static Sprite MakeDiamond() {
            var tex = NewTexture("UI Diamond", Size, Size);
            var px = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    float distance = Mathf.Abs(x + 0.5f - half)
                        + Mathf.Abs(y + 0.5f - half);
                    float alpha = Mathf.Clamp01(half + 0.5f - distance);
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            return Finish(tex, px, Vector4.zero);
        }

        private static Sprite Finish(Texture2D tex, Color32[] px, Vector4 border) {
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Texture2D NewTexture(string name, int w, int h) {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }
    }
}
