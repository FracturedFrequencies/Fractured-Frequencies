using UnityEngine;
using UnityEngine.UI;

namespace FracturedFrequencies.Inventory.UI {
    /// <summary>
    /// Shared look for all game UI: soft, airy, light-on-dark (inspired by Sky: Children of the Light).
    /// No boxes: glowing circles, thin light type with wide letter spacing, warm white light.
    /// Change colours / fonts here to restyle every UI at once.
    /// </summary>
    public static class UITheme {
        public static readonly Color Warm = new Color(1f, 0.98f, 0.94f);      // warm white light
        public static readonly Color Candle = new Color(1f, 0.84f, 0.55f);     // candle gold, for "attention"
        public static readonly Color Night = new Color(0.04f, 0.05f, 0.12f);   // night sky, for shade behind light
        public static readonly Color Dusk = new Color(0.24f, 0.22f, 0.32f);    // DemoScene Player.mat, text on light glyphs
        public static readonly Color Glow = new Color(1f, 0.56f, 0.81f);       // ChladniPlate glow

        public static Color A(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        /// <summary>
        /// Overall size of every game UI (1 = original size). All canvases are built by NewCanvas,
        /// so changing this one value scales the HUD, inventory, pause menu and fader together.
        /// </summary>
        public const float UIScale = 1.35f;

        private static Font lightFont, regularFont;

        /// <summary>Thin font from the OS (Segoe UI Light on Windows), falls back to Unity's built-in font.</summary>
        public static Font LightFont => lightFont != null ? lightFont
            : lightFont = OsFont("Segoe UI Light", "Segoe UI Semilight", "Helvetica Neue Light", "Avenir Next", "Segoe UI", "Arial");

        public static Font RegularFont => regularFont != null ? regularFont
            : regularFont = OsFont("Segoe UI", "Helvetica Neue", "Avenir Next", "Arial");

        private static Font OsFont(params string[] names) {
            Font font = null;
            try { font = Font.CreateDynamicFontFromOSFont(names, 32); } catch { /* not available on this platform */ }
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Wide letter spacing for titles: "PAUSED" -> "P A U S E D".</summary>
        public static string Spaced(string text) {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new System.Text.StringBuilder(text.Length * 2);
            for (int i = 0; i < text.Length; i++) {
                if (text[i] == ' ') { sb.Append("   "); continue; }      // words: wide gap
                if (i > 0 && text[i - 1] != ' ') sb.Append(' ');       // letters: one space
                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ builders

        public static Canvas NewCanvas(string name, Transform parent, int sortingOrder, bool raycasts) {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (raycasts) go.AddComponent<GraphicRaycaster>();
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f) / UIScale; // smaller reference = bigger UI
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform NewRect(string name, Transform parent) {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static Image NewImage(string name, Transform parent, Sprite sprite, Color color) {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>How bright the glow on the key icons is (0 = off, 2.5 = default, 4+ = very bright).</summary>
        public const float IconGlowIntensity = 2.5f;

        private static Material additiveMaterial;

        /// <summary>Additive UI material: whatever is drawn with it brightens the screen behind it (fake bloom).</summary>
        public static Material AdditiveMaterial {
            get {
                if (additiveMaterial == null) {
                    Shader shader = Shader.Find("FracturedFrequencies/UIAdditive");
                    if (shader != null) {
                        additiveMaterial = new Material(shader) { name = "UI Additive", hideFlags = HideFlags.DontSave };
                        additiveMaterial.SetFloat("_Intensity", IconGlowIntensity);
                    }
                }
                return additiveMaterial;
            }
        }

        /// <summary>Additive glow layer for a key icon (see ChladniIcon.GetBloom).</summary>
        public static RawImage NewBloom(string name, Transform parent) {
            RawImage bloom = NewRaw(name, parent, null, Color.white);
            bloom.material = AdditiveMaterial;
            return bloom;
        }

        public static RawImage NewRaw(string name, Transform parent, Texture texture, Color color) {
            var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            raw.texture = texture;
            raw.color = color;
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>Text with a soft dark shadow so light type stays readable over the bright painterly scene.</summary>
        public static Text NewText(string name, Transform parent, string value, int size, Color color, TextAnchor anchor, bool light = true) {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = light ? LightFont : RegularFont;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -1.5f);
            return text;
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size) {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>Centred on the parent's centre, offset by position.</summary>
        public static void Center(RectTransform rect, Vector2 position, Vector2 size) {
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
        }

        public static void Stretch(RectTransform rect) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Gentle 0..1 breathing wave, the "living light" motion used everywhere.</summary>
        public static float Breath(float speed = 1.6f, float phase = 0f) {
            return 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed + phase);
        }
    }
}
